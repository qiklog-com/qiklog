using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.FluentUI.AspNetCore.Components;
using QikLog.Infrastructure.Auth;
using QikLog.Infrastructure.Data;
using QikLog.Infrastructure.DataProtection;
using QikLog.Web;
using QikLog.Web.Components;
using QikLog.Web.Demo;
using QikLog.Web.Services;

var builder = WebApplication.CreateBuilder(args);

if (builder.Environment.IsDevelopment())
{
    // Unencrypted key XML is expected in local/docker dev (no cert). Stale antiforgery cookies log once.
    builder.Logging.AddFilter("Microsoft.AspNetCore.DataProtection.KeyManagement.XmlKeyManager", LogLevel.Error);
    builder.Logging.AddFilter("Microsoft.AspNetCore.Antiforgery", LogLevel.Warning);
}

// Shared Postgres (same database as the API, which applies migrations on startup).
var postgresConnectionString = builder.Configuration.GetConnectionString("Postgres");
var hasPostgres = !string.IsNullOrWhiteSpace(postgresConnectionString);
if (hasPostgres)
{
    builder.Services.AddDbContext<QikLogDbContext>(options =>
        options.UseNpgsql(postgresConnectionString));
}

// Auth cookies, antiforgery and Blazor circuits need one key ring shared by every instance
// and revision. Container disk is wiped on restart, so keys live in Postgres when we have it;
// local dev without a database keeps them on disk.
var dataProtectionKeysPath = builder.Configuration["DataProtection:KeysPath"]
    ?? Path.Combine(builder.Environment.ContentRootPath, "dataprotection-keys");
builder.Services.AddQikLogDataProtection(persistToDatabase: hasPostgres, dataProtectionKeysPath);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddAntiforgery(options =>
{
    // CSP frame-ancestors (UseEmbedFrameAncestors) replaces XFO.
    options.SuppressXFrameOptionsHeader = true;
    // Cross-origin iframe (www → app) needs SameSite=None for the circuit cookie.
    // Secure+None is production-only; local HTTP iframes keep the default Lax cookie.
    if (!builder.Environment.IsDevelopment())
    {
        options.Cookie.SameSite = SameSiteMode.None;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    }
});

builder.Services.AddFluentUIComponents();
builder.Services.AddHttpContextAccessor();
builder.Services.AddQikLogWebAuth(builder.Configuration, builder.Environment);

// Used by tail page to construct the SignalR hub URL.
// Override via appsettings or env var QIKLOG_API_BASE_URL in deployments.
builder.Services.Configure<QikLogOptions>(builder.Configuration.GetSection("QikLog"));

var apiBaseUrl = builder.Configuration["QikLog:ApiBaseUrl"] ?? "http://localhost:5080";
builder.Services.AddTransient<AccessTokenOrApiKeyHandler>();
builder.Services.AddHttpClient<QikLogApiClient>(client =>
{
    client.BaseAddress = new Uri(apiBaseUrl.TrimEnd('/') + "/");
}).AddHttpMessageHandler<AccessTokenOrApiKeyHandler>();
builder.Services.AddHttpClient<IDemoIngest, DemoIngestClient>(client =>
{
    client.BaseAddress = new Uri(apiBaseUrl.TrimEnd('/') + "/");
});
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<DemoIpWindow>();
builder.Services.AddScoped<DemoSession>();
builder.Services.AddScoped<DemoRateGate>();
builder.Services.AddSingleton<IDemoPacer, DemoPacer>();

var app = builder.Build();

DemoCredentials.LogFallbackIfNeeded(
    app.Services.GetRequiredService<IOptions<QikLogOptions>>().Value,
    app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("QikLog.Web.Demo"));

// Behind TLS-terminating proxies (Railway, most PaaS) the container receives plain
// HTTP; without honoring X-Forwarded-Proto the OIDC redirect_uri is built as
// http:// and Zitadel refuses the callback. Must run before auth middleware.
// KnownNetworks/KnownProxies cleared because the platform proxy IP is not static.
var forwardedHeadersOptions = new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedFor
};
forwardedHeadersOptions.KnownNetworks.Clear();
forwardedHeadersOptions.KnownProxies.Clear();
app.UseForwardedHeaders(forwardedHeadersOptions);

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseStaticFiles();

// CSP frame-ancestors: /embed/* may be framed by the configured origins (Embed:FrameAncestors),
// every other page only by QikLog itself. Replaces X-Frame-Options (suppressed above).
var embedFrameAncestors = EmbedFrameAncestors.Clean(
    app.Configuration.GetSection(EmbedOptions.SectionName).Get<EmbedOptions>()?.FrameAncestors);
app.UseEmbedFrameAncestors(embedFrameAncestors);

// Always on: [Authorize] pages need the authorization middleware even when OIDC is off
// (then the default policy allows everyone; see AddQikLogWebAuth).
app.UseAuthentication();
app.UseAuthorization();

var webAuth = app.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<QikLogAuthOptions>>().Value;

app.UseAntiforgery();

if (webAuth.Enabled && !string.IsNullOrWhiteSpace(webAuth.Authority))
{
    app.MapGet("/challenge", () => Results.Challenge(
        new AuthenticationProperties { RedirectUri = "/" },
        [OpenIdConnectDefaults.AuthenticationScheme]));

    // Self-serve sign-up: straight to Zitadel's registration screen, scoped to the sign-up
    // org so the new user lands there (and gets a personal tenant), not in Jamey's org.
    app.MapGet("/signup", (
        Microsoft.Extensions.Options.IOptionsMonitor<OpenIdConnectOptions> oidc) =>
    {
        if (string.IsNullOrWhiteSpace(webAuth.SignupOrgId))
            return Results.Redirect("/login");

        return Results.Challenge(
            SignupChallenge.Build(oidc.Get(OpenIdConnectDefaults.AuthenticationScheme).Scope, webAuth.SignupOrgId),
            [OpenIdConnectDefaults.AuthenticationScheme]);
    });

    app.MapGet("/logout", async (HttpContext httpContext) =>
    {
        await httpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        await httpContext.SignOutAsync(OpenIdConnectDefaults.AuthenticationScheme,
            new AuthenticationProperties { RedirectUri = "/" });
    });
}

// Readiness probe (Container Apps). Anonymous: probes never sign in. Web can start before
// the migrate job / API has created data_protection_keys, so readiness waits for that table.
app.MapGet("/healthz", async (IServiceProvider services, CancellationToken cancellationToken) =>
{
    await using var scope = services.CreateAsyncScope();
    var keyStore = hasPostgres ? scope.ServiceProvider.GetRequiredService<QikLogDbContext>() : null;
    var result = await DataProtectionKeyStoreProbe.CheckAsync(keyStore, cancellationToken);
    var body = new { status = result.IsReady ? "ok" : "degraded", dataProtectionKeys = result.Status };
    return result.IsReady ? Results.Ok(body) : Results.Json(body, statusCode: StatusCodes.Status503ServiceUnavailable);
})
.AllowAnonymous();

// Host sites iframe /embed/tail/{source} and /embed/l/{id}. The render mode's own
// frame-ancestors header is turned off; UseEmbedFrameAncestors sets it per path instead.
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode(options =>
    {
        options.ContentSecurityFrameAncestorsPolicy = null;
    });

app.Run();

// Exposed for WebApplicationFactory in QikLog.Web.Tests.
public partial class Program;

public sealed class QikLogOptions
{
    public string ApiBaseUrl { get; set; } = "http://localhost:5080";

    /// <summary>Optional API key for SignalR hub + history when API auth enforcement is enabled.</summary>
    public string? HubApiKey { get; set; }

    /// <summary>
    /// Origin shown in log link URLs on the link page, e.g. <c>https://qiklog.com</c>.
    /// When blank the page shows the API origin, which accepts the same paths.
    /// </summary>
    public string? LinkBaseUrl { get; set; }

    /// <summary>Try-it-now credential. Not used by the signed-in dashboard.</summary>
    public DemoOptions Demo { get; set; } = new();
}

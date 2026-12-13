using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using QikLog.Infrastructure.Auth;
using QikLog.Infrastructure.Data;
using QikLog.Infrastructure.Tenants;

namespace QikLog.Web;

internal static class WebAuthExtensions
{
    public static IServiceCollection AddQikLogWebAuth(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        services.Configure<QikLogAuthOptions>(configuration.GetSection(QikLogAuthOptions.SectionName));
        var auth = configuration.GetSection(QikLogAuthOptions.SectionName).Get<QikLogAuthOptions>() ?? new();

        // AuthorizeView in layouts/pages always needs cascading auth state, even when OIDC is off.
        services.AddCascadingAuthenticationState();

        if (!auth.Enabled || string.IsNullOrWhiteSpace(auth.Authority))
        {
            // Local demo: nothing to sign in to, so [Authorize] pages stay open.
            services.AddAuthorization(options =>
                options.DefaultPolicy = new AuthorizationPolicyBuilder()
                    .RequireAssertion(_ => true)
                    .Build());

            // Anonymous-only: satisfies AuthenticationStateProvider for AuthorizeView NotAuthorized paths.
            services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
                .AddCookie();
            return services;
        }

        // Program.cs registers the Postgres context (also used for Data Protection keys).
        // Dev without a database gets an in-memory one so tenant provisioning still works.
        var connectionString = configuration.GetConnectionString("Postgres");
        if (string.IsNullOrWhiteSpace(connectionString) && environment.IsDevelopment())
        {
            services.AddDbContext<QikLogDbContext>(options =>
                options.UseInMemoryDatabase("QikLogWebAuth"));
        }

        services.AddAuthorization();
        services.AddScoped<ITenantContext, TenantContext>();
        services.AddScoped<TenantProvisioner>();

        services.AddAuthentication(options =>
            {
                options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
            })
            .AddCookie(options =>
            {
                options.Cookie.Name = "qiklog.auth";
                options.Cookie.HttpOnly = true;
                options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.SlidingExpiration = true;
            })
            .AddOpenIdConnect(options =>
            {
                options.Authority = auth.Authority.TrimEnd('/');
                options.ClientId = auth.ClientId;
                options.ClientSecret = auth.ClientSecret;
                options.ResponseType = OpenIdConnectResponseType.Code;
                options.UsePkce = true;
                options.SaveTokens = true;
                options.GetClaimsFromUserInfoEndpoint = true;
                // Keep Zitadel claim URIs (org id) instead of remapping to long ClaimTypes.* URIs.
                options.MapInboundClaims = false;
                options.Scope.Clear();
                options.Scope.Add("openid");
                options.Scope.Add("profile");
                options.Scope.Add("email");
                options.Scope.Add("offline_access");
                options.Scope.Add(auth.ProjectAudienceScope);
                // Puts urn:zitadel:iam:user:resourceowner:id on the JWT access token
                // so the API can resolve the same org the web provisioned against.
                options.Scope.Add(TenantClaims.ResourceOwnerScope);

                options.TokenValidationParameters.NameClaimType = "name";
                options.TokenValidationParameters.RoleClaimType = "roles";

                options.Events.OnTokenValidated = async context =>
                {
                    var orgId = TenantClaims.TryGetOrgId(context.Principal, auth);
                    var name = TenantClaims.GetDisplayName(context.Principal);

                    // No org means no tenant boundary. Refuse rather than create an unowned
                    // tenant row (see TenantProvisioner).
                    if (string.IsNullOrWhiteSpace(orgId))
                    {
                        context.Fail("Sign-in did not include a Zitadel organization id.");
                        return;
                    }

                    if (auth.IsSharedDefaultOrg(orgId))
                    {
                        context.Fail("Sign-ups must create their own organization; the shared default organization is not allowed.");
                        return;
                    }

                    await using var scope = context.HttpContext.RequestServices.CreateAsyncScope();
                    var provisioner = scope.ServiceProvider.GetRequiredService<TenantProvisioner>();
                    var userId = TenantClaims.TryGetUserId(context.Principal);
                    if (auth.IsSignupOrg(orgId) && userId is null)
                    {
                        context.Fail("Sign-in did not include a user id.");
                        return;
                    }

                    var tenantId = await provisioner.EnsureTenantAsync(
                        orgId,
                        userId,
                        name,
                        context.HttpContext.RequestAborted);

                    var identity = (ClaimsIdentity)context.Principal!.Identity!;
                    if (identity.FindFirst("tenant_id") is null)
                        identity.AddClaim(new Claim("tenant_id", tenantId.ToString()));
                };
            });

        return services;
    }
}

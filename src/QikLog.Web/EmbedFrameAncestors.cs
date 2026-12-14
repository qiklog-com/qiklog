namespace QikLog.Web;

/// <summary>
/// Which sites may put QikLog pages in an iframe. Bound from the <c>Embed</c> section,
/// e.g. <c>Embed:FrameAncestors:0</c> or the env var <c>Embed__FrameAncestors__0</c>.
/// </summary>
public sealed class EmbedOptions
{
    public const string SectionName = "Embed";

    /// <summary>
    /// Origins allowed to frame <c>/embed/*</c>, like <c>https://qiklog.com</c> or
    /// <c>http://localhost:4200</c>. Empty means <see cref="EmbedFrameAncestors.Defaults"/>.
    /// </summary>
    public List<string> FrameAncestors { get; set; } = [];
}

/// <summary>
/// Builds the CSP <c>frame-ancestors</c> policy. Only <c>/embed/*</c> pages may be framed by
/// the configured origins; every other page (dashboard, sign-in) stays <c>'self'</c> so it
/// cannot be clickjacked from a host site.
/// </summary>
public static class EmbedFrameAncestors
{
    public const string SelfOnly = "frame-ancestors 'self'";

    /// <summary>Used when nothing is configured: the marketing site and its dev server.</summary>
    public static readonly IReadOnlyList<string> Defaults =
    [
        "https://www.qiklog.com",
        "https://qiklog.com",
        "http://localhost:4321",
        "http://127.0.0.1:4321",
    ];

    /// <summary>
    /// The configured origins, cleaned: http(s) origins only (scheme, host, optional port),
    /// no paths, no duplicates. Anything else is dropped so a typo cannot break or widen the header.
    /// </summary>
    public static IReadOnlyList<string> Clean(IEnumerable<string>? origins)
    {
        var cleaned = new List<string>();
        foreach (var raw in origins ?? [])
        {
            if (Origin(raw) is { } origin && !cleaned.Contains(origin, StringComparer.OrdinalIgnoreCase))
                cleaned.Add(origin);
        }

        return cleaned.Count == 0 ? Defaults : cleaned;
    }

    /// <summary>The policy for a request path.</summary>
    public static string PolicyFor(PathString path, IReadOnlyList<string> origins) =>
        path.StartsWithSegments("/embed", StringComparison.OrdinalIgnoreCase)
            ? $"{SelfOnly} {string.Join(' ', origins)}"
            : SelfOnly;

    private static string? Origin(string? raw)
    {
        var value = raw?.Trim().TrimEnd('/');
        if (string.IsNullOrEmpty(value)
            || !Uri.TryCreate(value, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https")
            || uri.AbsolutePath != "/"
            || !string.IsNullOrEmpty(uri.Query)
            || !string.IsNullOrEmpty(uri.Fragment)
            || !string.IsNullOrEmpty(uri.UserInfo))
            return null;

        return uri.IsDefaultPort
            ? $"{uri.Scheme}://{uri.IdnHost}"
            : $"{uri.Scheme}://{uri.IdnHost}:{uri.Port}";
    }

    /// <summary>Sets the policy on every response. Registered before the Blazor endpoints.</summary>
    public static IApplicationBuilder UseEmbedFrameAncestors(this IApplicationBuilder app, IReadOnlyList<string> origins) =>
        app.Use((context, next) =>
        {
            var policy = PolicyFor(context.Request.Path, origins);
            context.Response.OnStarting(() =>
            {
                context.Response.Headers.ContentSecurityPolicy = policy;
                return Task.CompletedTask;
            });
            return next(context);
        });
}

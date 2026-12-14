using QikLog.Core.Links;

namespace QikLog.Cli.Tail;

/// <summary>A log link to follow: its id and the API that serves it.</summary>
internal sealed record LinkTarget(string Id, string Api)
{
    public const string DefaultApi = "https://api.qiklog.com";

    /// <summary>
    /// Takes what people have on their clipboard: the whole address (with or without
    /// <c>/raw</c>) or just the id. A qiklog.com address reads from the API host; any
    /// other host is taken to be a self-hosted API. Same rules as the embed's link.ts.
    /// </summary>
    public static LinkTarget? Parse(string? link, string? apiOverride = null)
    {
        var value = link?.Trim() ?? "";
        var api = string.IsNullOrWhiteSpace(apiOverride) ? null : apiOverride.Trim().TrimEnd('/');
        if (LogLinkId.IsValid(value))
            return new LinkTarget(value, api ?? DefaultApi);

        if (!Uri.TryCreate(value, UriKind.Absolute, out var url) || url.Scheme is not ("https" or "http"))
            return null;

        var parts = url.AbsolutePath.Trim('/').Split('/');
        var at = Array.IndexOf(parts, "l");
        if (at < 0 || at + 1 >= parts.Length)
            return null;
        var id = parts[at + 1];
        var tail = parts.Skip(at + 2).ToArray();
        if (!LogLinkId.IsValid(id) || tail.Length > 1 || (tail.Length == 1 && tail[0] is not ("raw" or "lines")))
            return null;

        var ours = url.Host == "qiklog.com" || url.Host.EndsWith(".qiklog.com", StringComparison.Ordinal);
        return new LinkTarget(id, api ?? (ours ? DefaultApi : url.GetLeftPart(UriPartial.Authority)));
    }

    /// <summary>The address people paste, for the header and for opening the web tail.</summary>
    public string WebUrl => Api == DefaultApi ? $"https://qiklog.com/l/{Id}" : $"{Api}/l/{Id}";
}

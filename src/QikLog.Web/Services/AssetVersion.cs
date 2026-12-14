using System.Security.Cryptography;
using Microsoft.Extensions.FileProviders;

namespace QikLog.Web.Services;

/// <summary>Adds a version to a stylesheet's URL, so browsers fetch it again only when it changed.</summary>
public static class AssetVersion
{
    /// <summary>
    /// <paramref name="path"/> with <c>?v=</c> and a hash of the file's content, or unchanged
    /// when the file is missing.
    /// </summary>
    public static string Url(IFileProvider files, string path)
    {
        var file = files.GetFileInfo(path);
        if (!file.Exists)
            return path;

        using var stream = file.CreateReadStream();
        var hash = Convert.ToHexStringLower(SHA256.HashData(stream));
        return $"{path}?v={hash[..12]}";
    }
}

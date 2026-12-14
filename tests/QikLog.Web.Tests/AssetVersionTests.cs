using Microsoft.Extensions.FileProviders;
using QikLog.Web.Services;
using Shouldly;
using Xunit;

namespace QikLog.Web.Tests;

public sealed class AssetVersionTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("qiklog-assets").FullName;

    [Fact]
    public void Given_a_stylesheet_When_its_content_changes_Then_its_url_changes_and_otherwise_stays()
    {
        // Given
        using var files = new PhysicalFileProvider(_root);
        var path = Path.Combine(_root, "app.css");
        File.WriteAllText(path, "a { color: red; }");
        var first = AssetVersion.Url(files, "app.css");

        // When / Then: the same content keeps its URL
        first.ShouldMatch("^app\\.css\\?v=[0-9a-f]{12}$");
        AssetVersion.Url(files, "app.css").ShouldBe(first);

        // When / Then: new content gets a new one
        File.WriteAllText(path, "a { color: blue; }");
        AssetVersion.Url(files, "app.css").ShouldNotBe(first);
    }

    [Fact]
    public void Given_a_missing_file_When_versioning_Then_the_path_is_unchanged()
    {
        // Given
        using var files = new PhysicalFileProvider(_root);

        // When / Then
        AssetVersion.Url(files, "gone.css").ShouldBe("gone.css");
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);
}

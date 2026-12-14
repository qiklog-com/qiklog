using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Shouldly;
using Xunit;

namespace QikLog.Web.Tests;

/// <summary>
/// Host sites put /embed/* pages in an iframe. CSP frame-ancestors decides which sites may;
/// the list comes from Embed:FrameAncestors and never reaches the dashboard pages.
/// </summary>
public sealed class EmbedFrameAncestorsTests
{
    private static readonly string[] ShippedOrigins =
    [
        "https://www.qiklog.com",
        "https://qiklog.com",
        "http://localhost:4321",
        "http://127.0.0.1:4321",
        "http://localhost:4200",
        "https://agents-for-good.jameymcelveen.com",
        "https://agents-for-good.jamey.co",
    ];

    [Fact]
    public async Task Given_shipped_settings_When_a_link_embed_is_requested_Then_csp_allows_every_configured_origin()
    {
        // Given: appsettings.json as shipped
        await using var factory = new WebFactory();
        using var client = factory.CreateHttpsClient();

        // When
        using var response = await client.GetAsync("/embed/l/k7mq2x9d4fab");

        // Then: one header, 'self' plus each origin
        var policy = response.Headers.GetValues("Content-Security-Policy").ShouldHaveSingleItem();
        policy.ShouldBe("frame-ancestors 'self' " + string.Join(' ', ShippedOrigins));
    }

    [Fact]
    public async Task Given_shipped_settings_When_a_source_embed_is_requested_Then_csp_allows_the_same_origins()
    {
        await using var factory = new WebFactory();
        using var client = factory.CreateHttpsClient();

        using var response = await client.GetAsync("/embed/tail/demo?theme=dark");

        var policy = response.Headers.GetValues("Content-Security-Policy").ShouldHaveSingleItem();
        policy.ShouldStartWith("frame-ancestors 'self' https://www.qiklog.com");
        policy.ShouldContain("https://agents-for-good.jamey.co");
    }

    [Fact]
    public async Task Given_shipped_settings_When_a_dashboard_page_is_requested_Then_only_qiklog_may_frame_it()
    {
        await using var factory = new WebFactory();
        using var client = factory.CreateHttpsClient();

        using var response = await client.GetAsync("/");

        response.Headers.GetValues("Content-Security-Policy").ShouldHaveSingleItem().ShouldBe("frame-ancestors 'self'");
        response.Headers.Contains("X-Frame-Options").ShouldBeFalse();
    }

    [Fact]
    public async Task Given_origins_overridden_by_environment_When_an_embed_is_requested_Then_csp_uses_them()
    {
        // Given: Railway-style override of the whole list
        await using var factory = new WebFactory(builder =>
        {
            builder.UseSetting("Embed:FrameAncestors:0", "https://host.example");
            for (var i = 1; i < ShippedOrigins.Length; i++)
                builder.UseSetting($"Embed:FrameAncestors:{i}", "");
        });
        using var client = factory.CreateHttpsClient();

        using var response = await client.GetAsync("/embed/l/k7mq2x9d4fab");

        response.Headers.GetValues("Content-Security-Policy").ShouldHaveSingleItem()
            .ShouldBe("frame-ancestors 'self' https://host.example");
    }

    [Fact]
    public void Given_messy_origins_When_cleaned_Then_paths_junk_and_duplicates_are_dropped()
    {
        var cleaned = EmbedFrameAncestors.Clean(
        [
            " https://Agents-For-Good.jamey.co/ ",
            "https://agents-for-good.jamey.co",
            "http://localhost:4200",
            "https://evil.example/page",
            "https://a.example; script-src *",
            "javascript:alert(1)",
            "*",
            "",
        ]);

        cleaned.ShouldBe(["https://agents-for-good.jamey.co", "http://localhost:4200"]);
    }

    [Fact]
    public void Given_nothing_configured_When_cleaned_Then_the_marketing_defaults_are_used()
    {
        EmbedFrameAncestors.Clean(null).ShouldBe(EmbedFrameAncestors.Defaults);
        EmbedFrameAncestors.Clean(["not a url"]).ShouldBe(EmbedFrameAncestors.Defaults);
    }

    [Theory]
    [InlineData("/embed/l/abc", true)]
    [InlineData("/EMBED/tail/demo", true)]
    [InlineData("/embedded", false)]
    [InlineData("/l/abc", false)]
    [InlineData("/", false)]
    public void Given_a_path_When_building_the_policy_Then_only_embed_pages_list_the_origins(string path, bool listsOrigins)
    {
        var policy = EmbedFrameAncestors.PolicyFor(new PathString(path), ["https://host.example"]);

        policy.Contains("https://host.example").ShouldBe(listsOrigins);
        policy.ShouldStartWith("frame-ancestors 'self'");
    }

    private sealed class WebFactory(Action<IWebHostBuilder>? configure = null) : WebApplicationFactory<Program>
    {
        private readonly string _keysPath = Path.Combine(Path.GetTempPath(), $"qiklog-web-csp-{Guid.NewGuid():N}");

        /// <summary>HTTPS like production: outside Development the antiforgery cookie is Secure-only.</summary>
        public HttpClient CreateHttpsClient() =>
            CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:Postgres", string.Empty);
            builder.UseSetting("DataProtection:KeysPath", _keysPath);
            builder.UseSetting("QikLog:Auth:Enabled", "false");
            builder.UseSetting("QikLog:ApiBaseUrl", "http://127.0.0.1:1");
            configure?.Invoke(builder);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing && Directory.Exists(_keysPath))
                Directory.Delete(_keysPath, recursive: true);
        }
    }
}

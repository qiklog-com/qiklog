using Shouldly;
using Xunit;

namespace QikLog.Core.Tests;

public sealed class LandingPageContractTests
{
    [Fact]
    public void Given_the_marketing_host_When_configured_Then_log_link_paths_are_proxied_to_the_api()
    {
        // Given: qiklog.com is a static site, and a log link lives at qiklog.com/l/{id}
        var vercel = ReadRepoFile("www/vercel.json");

        // Then: creating, sending and reading all reach the API through the same address
        vercel.ShouldContain("\"source\": \"/l\"");
        vercel.ShouldContain("\"destination\": \"https://api.qiklog.com/l\"");
        vercel.ShouldContain("\"source\": \"/l/:path*\"");
        vercel.ShouldContain("\"destination\": \"https://api.qiklog.com/l/:path*\"");
    }

    [Fact]
    public void Readme_shows_field_clinical_lockup_and_status_badges()
    {
        var readme = ReadRepoFile("README.md");
        readme.ShouldContain("docs/assets/qiklog-lockup.svg");
        readme.ShouldContain("actions/workflows/ci.yml/badge.svg");
        readme.ShouldContain("badge/.NET-9");
        readme.ShouldContain("badge/status-beta");
        readme.ShouldContain("www.qiklog.com");
        readme.ShouldContain("app.qiklog.com");
        readme.ShouldNotContain("src/QikLog.Web/wwwroot/brand/lockup.svg");
        readme.ShouldNotContain("—");

        var lockup = ReadRepoFile("docs/assets/qiklog-lockup.svg");
        lockup.ShouldContain("prefers-color-scheme: dark");
        lockup.ShouldContain("Bricolage Grotesque");
        lockup.ShouldContain("class=\"ink\"");
        lockup.ShouldContain("class=\"rust\"");
        lockup.ShouldContain("class=\"mark\"");
        lockup.ShouldNotContain("system-ui");
        lockup.ShouldNotContain("<text");
        lockup.ShouldNotContain("—");
    }

    [Fact]
    public void Embed_route_sets_frame_ancestors_for_www()
    {
        // Given / When
        var program = ReadRepoFile("src/QikLog.Web/Program.cs");

        // Then: frame-ancestors comes from Embed:FrameAncestors, which lists www; XFO suppressed
        var settings = ReadRepoFile("src/QikLog.Web/appsettings.json");
        program.ShouldContain("UseEmbedFrameAncestors");
        program.ShouldContain("EmbedOptions.SectionName");
        settings.ShouldContain("\"FrameAncestors\"");
        settings.ShouldContain("https://www.qiklog.com");
        program.ShouldContain("SuppressXFrameOptionsHeader");
        program.ShouldContain("SameSiteMode.None");
        program.ShouldNotContain("—");
    }

    [Fact]
    public void Given_embed_iframe_When_tail_panel_renders_Then_frame_document_does_not_scroll()
    {
        // Given: the marketing site iframes /embed/tail/{source} at a fixed height
        var embedPage = ReadRepoFile("src/QikLog.Web/Components/Pages/EmbedTail.razor");
        var brandCss = ReadRepoFile("src/QikLog.Web/wwwroot/brand/brand.css");

        // When: the embed sizes its log viewport and root
        var rootRule = brandCss[brandCss.IndexOf(".ql-embed-root {", StringComparison.Ordinal)..];
        rootRule = rootRule[..rootRule.IndexOf('}')];

        // Then: the viewport is sized from the frame height, not a fixed rem value,
        // and the root is clipped to the frame so the iframe document never scrolls
        // (taller header row when ?correlation= adds the one-request bar)
        embedPage.ShouldContain("\"calc(100vh - 4rem)\"");
        embedPage.ShouldNotContain("ViewportHeight=\"22rem\"");
        rootRule.ShouldContain("height: 100vh;");
        rootRule.ShouldContain("overflow: hidden;");
        rootRule.ShouldNotContain("min-height");
    }

    [Fact]
    public void Home_page_shows_curl_and_demo_tail()
    {
        var home = ReadRepoFile("src/QikLog.Web/Components/Pages/Home.razor");

        home.ShouldContain("Try it now");
        home.ShouldContain("This tail is just yours. It disappears when you leave.");
        home.ShouldContain("Create a free account to get your own key");
        home.ShouldContain("href=\"/signup\"");
        home.ShouldContain("UseDemoCredential");
        home.ShouldNotContain("HubApiKey");
        home.ShouldNotContain("Treat anything you send as public");
        home.ShouldNotContain("/tail/demo");
        home.ShouldNotContain("curl -X POST http://localhost:5080");
        home.ShouldNotContain("—");

        var samples = ReadRepoFile("src/QikLog.Web/Demo/DemoCodeSamples.cs");
        samples.ShouldContain("$QIKLOG_API_KEY");
        samples.ShouldContain("YOUR_API_KEY");
        samples.ShouldContain("__MSG__");
        samples.ShouldNotContain("HubApiKey");

        var tail = ReadRepoFile("src/QikLog.Web/Components/Pages/Tail.razor");
        tail.ShouldContain("<LiveTailPanel");
        tail.ShouldContain("/tail/{Source}");
    }

    [Fact]
    public void Brand_css_ships_field_clinical_tokens()
    {
        var css = ReadRepoFile("src/QikLog.Web/wwwroot/brand/brand.css");
        css.ShouldContain("#FCFAF5");
        css.ShouldContain("#2E2A26");
        css.ShouldContain("#B94700");
        css.ShouldContain("#D9D3CA");
        css.ShouldContain("--ql-accent-rust");
    }

    [Fact]
    public void Mark_svg_is_stroke_only_prompt_frame()
    {
        var mark = ReadRepoFile("docs/assets/qiklog-mark.svg");
        mark.ShouldContain("stroke=\"#B94700\"");
        mark.ShouldContain("stroke-width=\"8\"");
        mark.ShouldContain("M43 41 L55 53");
        mark.ShouldNotContain("fill=\"#B94700\"");
    }

    [Fact]
    public void Head_wires_brand_icons_and_og_image()
    {
        var head = ReadRepoFile("www/src/layouts/BaseLayout.astro");
        head.ShouldContain("favicon.ico");
        head.ShouldContain("favicon.svg");
        head.ShouldContain("apple-touch-icon.png");
        head.ShouldContain("site.webmanifest");
        head.ShouldContain("og-image.png");
        head.ShouldContain("og:image:width");
        head.ShouldContain("1200");
        head.ShouldContain("630");

        var app = ReadRepoFile("src/QikLog.Web/Components/App.razor");
        app.ShouldContain("favicon.ico");
        app.ShouldContain("apple-touch-icon.png");
        app.ShouldContain("manifest.webmanifest");
    }

    [Fact]
    public void Brand_kit_rasters_match_spec_sizes()
    {
        AssertPngSize("www/public/apple-touch-icon.png", 180, 180);
        AssertPngSize("www/public/icon-192.png", 192, 192);
        AssertPngSize("www/public/icon-512.png", 512, 512);
        AssertPngSize("www/public/og-image.png", 1200, 630);
        AssertPngSize("src/QikLog.Web/wwwroot/apple-touch-icon.png", 180, 180);
        AssertPngSize("src/QikLog.Web/wwwroot/icon-192.png", 192, 192);
        AssertPngSize("src/QikLog.Web/wwwroot/icon-512.png", 512, 512);
        AssertPngSize("src/QikLog.Web/wwwroot/og-image.png", 1200, 630);

        var ico = ReadRepoBytes("www/public/favicon.ico");
        ico.Length.ShouldBeGreaterThan(100);
        ico[0].ShouldBe((byte)0);
        ico[1].ShouldBe((byte)0);
        ico[2].ShouldBe((byte)1);
        ico[3].ShouldBe((byte)0);
        ico[4].ShouldBe((byte)3);
    }

    [Fact]
    public void Given_ingest_docs_When_read_Then_hosted_curl_and_auth_headers_are_documented()
    {
        var ingest = ReadRepoFile("www/src/content/docs/ingest-api.md");
        var keys = ReadRepoFile("www/src/content/docs/api-keys.md");
        var start = ReadRepoFile("www/src/content/docs/getting-started.md");

        ingest.ShouldContain("https://api.qiklog.com/v1/logs");
        ingest.ShouldContain("Authorization: Bearer $QIKLOG_API_KEY");
        ingest.ShouldContain("X-QikLog-API-Key");
        ingest.ShouldContain("X-Api-Key");
        ingest.ShouldContain("202 Accepted");
        ingest.ShouldContain("401 Unauthorized");
        ingest.ShouldContain("""{"source":"demo","level":"info","message":"hello from curl"}""");
        ingest.ShouldNotContain("—");

        keys.ShouldContain("X-QikLog-API-Key");
        keys.ShouldContain("https://api.qiklog.com/v1/logs");
        keys.ShouldContain("Authorization: Bearer");

        start.ShouldContain("https://api.qiklog.com/v1/logs");
        start.ShouldContain("Authorization: Bearer $QIKLOG_API_KEY");
    }

    [Fact]
    public void Given_home_When_read_Then_the_pitch_and_the_real_free_link_path_are_there()
    {
        // The home page follows the Lovable design handoff (Dec 2026): headline, a live demo feed,
        // and one primary action, "Get a link, free", which goes to the real link flow on /start/.
        var index = ReadRepoFile("www/src/pages/index.astro");
        var layout = ReadRepoFile("www/src/layouts/BaseLayout.astro");

        index.ShouldContain("console.log for your server.");
        index.ShouldContain("Get a link. Send it a line. Watch it land.");
        index.ShouldContain("QikLog: console.log for your server");
        layout.ShouldContain("QikLog: console.log for your server");
        layout.ShouldContain("Get a link. Send it a line. Watch it land.");
        index.ShouldContain("<SiteNav");
        index.ShouldContain("<SiteFooter");
        index.ShouldContain("href=\"/start/\"");
        index.ShouldContain("Get a link, free");
        index.ShouldContain("See it live");
        index.ShouldContain("No account required. 24 hours. 500 lines.");
        index.ShouldContain("<HeroFeed");
        index.ShouldContain("<TryItDemo");
        index.ShouldContain("Free up to 10,000 lines a month");
        index.ShouldContain("Pro is $9/mo");

        // No invented proof: the quote strip stays out until there are real quotes.
        index.ShouldNotContain("stars");
        foreach (var file in new[] { index, layout })
        {
            file.ShouldNotContain("checkout.stripe.com");
            file.ShouldNotContain("\u2014");
            file.ShouldNotContain("\u2013");
        }
    }

    [Fact]
    public void Given_try_it_demo_When_read_Then_it_stays_local_and_renders_text_only()
    {
        // Given: the "Send a line. Watch it land." demo on the home page
        var demo = ReadRepoFile("www/src/components/qiklog/try-it.tsx");

        // Then: it sends nothing over the network and never renders the visitor's text as HTML
        demo.ShouldNotContain("fetch(");
        demo.ShouldNotContain("dangerouslySetInnerHTML");
        demo.ShouldNotContain("localStorage");
        demo.ShouldContain("Write a message first.");
        demo.ShouldContain("Your first demo line landed");
        demo.ShouldContain("Your demo line landed");
        demo.ShouldContain("Reset demo");
        demo.ShouldContain("prefers-reduced-motion");
    }

    [Fact]
    public void Given_start_page_When_read_Then_it_makes_a_real_log_link()
    {
        // Given: /start/ is where "Get a link, free" lands
        var page = ReadRepoFile("www/src/pages/start.astro");
        var start = ReadRepoFile("www/src/components/site/start-link.tsx");

        // Then: it calls the API directly, sends a real test line and shows the live tail
        page.ShouldContain("<StartLink");
        start.ShouldContain("fetch(`${api}/l`, { method: \"POST\" })");
        start.ShouldContain("fetch(link.url, { method: \"POST\", body: \"it broke\" })");
        start.ShouldContain("/embed/l/");
        start.ShouldContain("Send a test line");
        start.ShouldContain("Too many new links from this address. Try again next hour.");
        start.ShouldContain("qiklog-log");
        start.ShouldContain("for logs that stay private and do not expire.");
        start.ShouldContain("/raw?last=50");
        // GitHub sign-in does not exist, so the page must not pretend it worked.
        start.ShouldContain("GitHub sign-in is not available yet.");
        start.ShouldNotContain("API_KEY");
    }

    [Fact]
    public void Pricing_keeps_the_live_plans_and_labels_what_is_not_live()
    {
        var pricing = ReadRepoFile("www/src/pages/pricing.astro");
        var card = ReadRepoFile("www/src/components/site/pricing.tsx");
        var site = ReadRepoFile("www/src/lib/site.ts");

        pricing.ShouldContain("<Pricing");
        site.ShouldContain("/billing");
        site.ShouldContain("/signup");
        card.ShouldContain("10,000 log lines a month");
        card.ShouldContain("$9");
        card.ShouldContain("500,000 log lines a month");
        card.ShouldContain("Upgrade to Pro");
        card.ShouldContain("Create a free account");
        card.ShouldContain("Price TBD");
        card.ShouldContain("Planned · not live");
        card.ShouldContain("$0.01 USDC / session");
        card.ShouldNotContain("Checkout is not live");
        card.ShouldNotContain("checkout.stripe.com");
        card.ShouldNotContain("—");

        ReadRepoFile("www/src/components/SiteFooter.astro").ShouldContain("Pricing");
        site.ShouldContain("href: '/pricing/'");
    }

    [Fact]
    public void Site_nav_has_the_primary_action_sign_in_and_a_theme_switch()
    {
        var nav = ReadRepoFile("www/src/components/SiteNav.astro");
        var site = ReadRepoFile("www/src/lib/site.ts");
        var layout = ReadRepoFile("www/src/layouts/BaseLayout.astro");

        nav.ShouldContain("Get a link, free");
        nav.ShouldContain("href=\"/start/\"");
        nav.ShouldContain("Sign in");
        site.ShouldContain("/login");
        nav.ShouldContain("data-theme-toggle");
        nav.ShouldContain("Escape");
        nav.ShouldContain("aria-expanded");
        layout.ShouldContain("qiklog-theme");
    }

    [Fact]
    public void Marketing_css_ships_the_live_green_design_tokens()
    {
        var css = ReadRepoFile("www/src/styles/site.css");
        css.ShouldContain("#3dff8b");
        css.ShouldContain("--live-readable");
        css.ShouldContain("#126d39");
        css.ShouldContain("html.light");
        css.ShouldContain("prefers-reduced-motion");
        css.ShouldContain("@fontsource-variable/geist");
    }

    private static void AssertPngSize(string relativePath, int width, int height)
    {
        var bytes = ReadRepoBytes(relativePath);
        bytes[0].ShouldBe((byte)0x89);
        var actualWidth = (bytes[16] << 24) | (bytes[17] << 16) | (bytes[18] << 8) | bytes[19];
        var actualHeight = (bytes[20] << 24) | (bytes[21] << 16) | (bytes[22] << 8) | bytes[23];
        actualWidth.ShouldBe(width, relativePath);
        actualHeight.ShouldBe(height, relativePath);
    }

    private static DirectoryInfo RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "QikLog.sln")))
            dir = dir.Parent;

        dir.ShouldNotBeNull("could not find repo root from test output directory");
        return dir!;
    }

    private static string ReadRepoFile(string relativePath)
    {
        var path = Path.Combine(RepoRoot().FullName, relativePath);
        File.Exists(path).ShouldBeTrue($"missing {relativePath}");
        return File.ReadAllText(path);
    }

    private static byte[] ReadRepoBytes(string relativePath)
    {
        var path = Path.Combine(RepoRoot().FullName, relativePath);
        File.Exists(path).ShouldBeTrue($"missing {relativePath}");
        return File.ReadAllBytes(path);
    }
}

using WebsiteKnowledgeCollector.Api.Extraction;
using WebsiteKnowledgeCollector.Api.Infrastructure;

namespace WebsiteKnowledgeCollector.Tests.Extraction;

public sealed class PageEvidenceExtractorTests
{
    private readonly UrlPolicyService _urlPolicyService = new();
    private readonly TextCleanupService _textCleanupService = new();
    private readonly PageSummaryService _pageSummaryService = new();

    [Fact]
    public void Extract_ReturnsExpectedPageEvidence()
    {
        const string html = """
            <html lang="en">
              <head>
                <title>Example &amp; Platform</title>
                <meta name="description" content="Evidence-first crawler &amp; extractor" />
                <link rel="canonical" href="https://example.com/" />
                <script type="application/ld+json">{"@type":"WebSite"}</script>
              </head>
              <body>
                <nav><a href="/pricing">Pricing</a></nav>
                <main>
                  <div class="cookie-banner">Accept cookies</div>
                  <section class="cta-banner">
                    <h2>Start Free Trial</h2>
                    <p>Book a demo now.</p>
                  </section>
                  <h1>Build Better &amp; Better Knowledge</h1>
                  <section>
                    <h2>Signals &amp; Sources</h2>
                    <p>Collect high quality website evidence.</p>
                    <h3>Trusted &amp; Sources</h3>
                    <p>Keep only meaningful content.</p>
                    <h4>Deeper Layer</h4>
                    <p>Structured page understanding without AI analysis.</p>
                    <a href="/about">About</a>
                    <a href="/&">Broken</a>
                    <a href="https://external.com/page">External</a>
                  </section>
                </main>
                <footer>Repeated footer</footer>
              </body>
            </html>
            """;

        var extractor = new PageEvidenceExtractor(_textCleanupService, _urlPolicyService, _pageSummaryService);

        var result = extractor.Extract(new Uri("https://example.com"), html, new Uri("https://example.com"));

        Assert.Equal("Example & Platform", result.Page.Title);
        Assert.Equal("Evidence-first crawler & extractor", result.Page.Description);
        Assert.Equal("Build Better & Better Knowledge", result.Page.H1);
        Assert.Equal(["Signals & Sources", "Trusted & Sources", "Deeper Layer"], result.Page.Headings);
        Assert.Equal("https://example.com/", result.CanonicalUrl);
        Assert.Contains("Collect high quality website evidence.", result.Page.Summary);
        Assert.DoesNotContain("Accept cookies", result.Page.Summary);
        Assert.DoesNotContain("Start Free Trial", result.Page.Summary);
        Assert.Equal(["https://example.com/pricing", "https://example.com/about"], result.DiscoveredInternalLinks);
        Assert.Equal("en", result.Language);
        Assert.True(result.Page.Summary.Length <= 300);
        Assert.False(string.IsNullOrWhiteSpace(result.ContentHash));
    }

    [Fact]
    public void Extract_FallsBackToCleanedMainContentHeadings()
    {
        const string html = """
            <html lang="en">
              <body>
                <header><h2>Header Navigation</h2></header>
                <main>
                  <h1>Main Topic</h1>
                  <section>
                    <h2>Actual Section</h2>
                    <p>Important body content.</p>
                    <h3>Deep Detail</h3>
                    <p>Useful supporting context.</p>
                  </section>
                </main>
                <footer><h2>Footer Links</h2></footer>
              </body>
            </html>
            """;

        var extractor = new PageEvidenceExtractor(_textCleanupService, _urlPolicyService, _pageSummaryService);

        var result = extractor.Extract(new Uri("https://example.com/docs"), html, new Uri("https://example.com"));

        Assert.Equal("Main Topic", result.Page.H1);
        Assert.Equal(["Actual Section", "Deep Detail"], result.Page.Headings);
    }

    [Fact]
    public void Extract_DiscoversLinksFromAnchorsButtonsAndRouterLinks()
    {
        const string html = """
            <html>
              <body>
                <nav>
                  <a href="/pricing">Pricing</a>
                  <button data-href="/contact">Contact</button>
                  <button onclick="window.location='/demo'">Demo</button>
                  <div routerLink="/docs">Docs</div>
                  <a href="https://external.com/page">External</a>
                </nav>
                <main>
                  <h1>Home</h1>
                </main>
              </body>
            </html>
            """;

        var extractor = new PageEvidenceExtractor(_textCleanupService, _urlPolicyService, _pageSummaryService);

        var result = extractor.Extract(new Uri("https://example.com"), html, new Uri("https://example.com"));

        Assert.Equal(
            [
                "https://example.com/contact",
                "https://example.com/demo",
                "https://example.com/docs",
                "https://example.com/pricing"
            ],
            result.DiscoveredInternalLinks.OrderBy(static value => value).ToArray());
    }
}

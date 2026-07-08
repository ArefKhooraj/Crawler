using Microsoft.Extensions.Logging.Abstractions;
using WebsiteKnowledgeCollector.Api.Infrastructure;
using WebsiteKnowledgeCollector.Api.Interfaces;
using WebsiteKnowledgeCollector.Api.Models;
using WebsiteKnowledgeCollector.Api.Services;

namespace WebsiteKnowledgeCollector.Tests.Services;

public sealed class WebsiteEvidenceCollectorTests
{
    [Fact]
    public async Task CollectAsync_AcceptsBareDomainAndNormalizesToHttps()
    {
        var collector = CreateCollector(new StubPageFetchService(failRoot: false));

        var result = await collector.CollectAsync(new CrawlRequest { Domain = "example.com" }, CancellationToken.None);

        Assert.Equal("https://example.com", result.Domain);
        Assert.Equal("https://example.com", result.Pages[0].Url);
        Assert.Contains("https://example.com/about", result.DiscoveredUrls);
    }

    [Fact]
    public async Task CollectAsync_ThrowsWhenRootPageCannotBeFetched()
    {
        var collector = CreateCollector(new StubPageFetchService(failRoot: true));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            collector.CollectAsync(new CrawlRequest { Domain = "https://example.com" }, CancellationToken.None));
    }

    [Fact]
    public async Task CollectAsync_ReturnsPartialResultsAndBuildsCorpus()
    {
        var collector = CreateCollector(new StubPageFetchService(failRoot: false));

        var result = await collector.CollectAsync(new CrawlRequest { Domain = "https://example.com" }, CancellationToken.None);

        Assert.Equal("https://example.com", result.Domain);
        Assert.Single(result.Pages);
        Assert.Equal("Home", result.Pages[0].Title);
        Assert.Equal("Primary description", result.Pages[0].Description);
        Assert.Equal("Evidence. Home. Signals. Visible body content with a meaningful unique use case.", result.Pages[0].Summary);
        Assert.Equal(["https://example.com", "https://example.com/about"], result.DiscoveredUrls);
        Assert.Equal(["https://example.com"], result.CrawledUrls);
        Assert.Contains(result.ExcludedUrls, item => item.Url == "https://example.com/about" && item.Reason == "fetch-failed");
        Assert.Equal(2, result.CrawlStatistics.TotalDiscovered);
        Assert.Equal(1, result.CrawlStatistics.TotalCrawled);
        Assert.Equal(1, result.CrawlStatistics.TotalExcluded);
    }

    [Fact]
    public async Task CollectAsync_DiscoversPagesFromSitemapWithoutGuessing()
    {
        var collector = CreateCollector(new SitemapEnabledFetchService());

        var result = await collector.CollectAsync(new CrawlRequest { Domain = "https://example.com" }, CancellationToken.None);

        Assert.Contains(result.Pages, page => page.Url == "https://example.com");
        Assert.Contains(result.Pages, page => page.Url == "https://example.com/pricing");
        Assert.Contains(result.Pages, page => page.Url == "https://example.com/docs");
        Assert.DoesNotContain(result.Pages, page => page.Url == "https://example.com/about");
    }

    [Fact]
    public async Task CollectAsync_FollowsDiscoveredInternalLinksIntoAdditionalPages()
    {
        var collector = CreateCollector(new StubUrlPolicyService(), new HtmlDiscoveredLinksFetchService(), new HtmlDiscoveredLinksPageEvidenceExtractor());

        var result = await collector.CollectAsync(new CrawlRequest { Domain = "https://example.com" }, CancellationToken.None);

        Assert.Contains(result.Pages, page => page.Url == "https://example.com");
        Assert.Contains(result.Pages, page => page.Url == "https://example.com/pricing");
        Assert.Contains(result.Pages, page => page.Url == "https://example.com/api");
    }

    [Fact]
    public async Task CollectAsync_LimitsFollowedLinksPerPage()
    {
        var collector = CreateCollector(new StubUrlPolicyService(), new HtmlDiscoveredLinksFetchService(), new ManyLinksExtractor());

        var result = await collector.CollectAsync(new CrawlRequest { Domain = "https://example.com" }, CancellationToken.None);

        Assert.Contains(result.Pages, page => page.Url == "https://example.com/link-1");
        Assert.Contains(result.Pages, page => page.Url == "https://example.com/link-19");
        Assert.DoesNotContain(result.Pages, page => page.Url == "https://example.com/link-20");
        Assert.Contains(result.ExcludedUrls, item => item.Url == "https://example.com/link-21" && item.Reason == "crawl-limit");
        Assert.Contains(result.ExcludedUrls, item => item.Url == "https://example.com/link-30" && item.Reason == "crawl-limit");
    }

    [Fact]
    public async Task CollectAsync_DeduplicatesExcludedUrlsByUrlAndReason()
    {
        var collector = CreateCollector(new StubUrlPolicyService(), new HtmlDiscoveredLinksFetchService(), new RepeatedSkippedLinksExtractor());

        var result = await collector.CollectAsync(new CrawlRequest { Domain = "https://example.com" }, CancellationToken.None);

        Assert.Equal(1, result.ExcludedUrls.Count(item => item.Url == "https://example.com/link-26" && item.Reason == "crawl-limit"));
        Assert.Equal(1, result.ExcludedUrls.Count(item => item.Url == "https://example.com/link-27" && item.Reason == "crawl-limit"));
    }

    [Fact]
    public async Task CollectAsync_PrioritizesHighValuePagesBeforeGenericOnes()
    {
        var collector = CreateCollector(new StubUrlPolicyService(), new HtmlDiscoveredLinksFetchService(), new PrioritizedLinksExtractor());

        var result = await collector.CollectAsync(new CrawlRequest { Domain = "https://example.com" }, CancellationToken.None);

        Assert.Contains(result.Pages, page => page.Url == "https://example.com/pricing");
        Assert.Contains(result.Pages, page => page.Url == "https://example.com/about");
        Assert.Contains(result.Pages, page => page.Url == "https://example.com/contact");
        Assert.Contains(result.Pages, page => page.Url == "https://example.com/api");
        Assert.Contains(result.Pages, page => page.Url == "https://example.com/docs");
        Assert.DoesNotContain(result.Pages, page => page.Url == "https://example.com/post-16");
        Assert.Contains(result.ExcludedUrls, item => item.Url == "https://example.com/post-16" && item.Reason == "crawl-limit");
    }

    [Fact]
    public async Task CollectAsync_DeduplicatesNormalizedPagesAndBlocks()
    {
        var collector = CreateCollector(new UrlPolicyService(), new DuplicatePageFetchService());

        var result = await collector.CollectAsync(new CrawlRequest { Domain = "https://example.com" }, CancellationToken.None);

        Assert.Single(result.Pages);
        Assert.Equal("https://example.com", result.Pages[0].Url);
        Assert.Contains(result.ExcludedUrls, item => item.Reason == "invalid-url");
    }

    [Fact]
    public async Task CollectAsync_PreservesDistinctLandingPagesWithDifferentTitles()
    {
        var collector = CreateCollector(new StubUrlPolicyService(), new HtmlDiscoveredLinksFetchService(), new DistinctLandingPageExtractor());

        var result = await collector.CollectAsync(new CrawlRequest { Domain = "https://example.com" }, CancellationToken.None);

        Assert.Contains(result.Pages, page => page.Url == "https://example.com/amazon");
        Assert.Contains(result.Pages, page => page.Url == "https://example.com/youtube");
        Assert.Equal(3, result.Pages.Count);
        Assert.Equal(3, result.CrawledUrls.Count);
        Assert.DoesNotContain(result.ExcludedUrls, item => item.Reason == "duplicate-content");
    }

    [Fact]
    public async Task CollectAsync_ExcludesIdenticalContentWhenTitleAndH1Match()
    {
        var collector = CreateCollector(new StubUrlPolicyService(), new HtmlDiscoveredLinksFetchService(), new DuplicateContentExtractor());

        var result = await collector.CollectAsync(new CrawlRequest { Domain = "https://example.com" }, CancellationToken.None);

        Assert.Equal(2, result.Pages.Count);
        Assert.Contains(result.ExcludedUrls, item => item.Url == "https://example.com/api" && item.Reason == "duplicate-content");
    }

    [Fact]
    public async Task CollectAsync_UsesRenderedDomWhenRawHtmlLooksClientRendered()
    {
        var collector = CreateCollector(
            new StubUrlPolicyService(),
            new ClientRenderedFetchService(),
            new RenderAwareExtractor(),
            new StubJavaScriptRenderService(
                """
                <html>
                  <body>
                    <a href="/pricing">Pricing</a>
                    <button onclick="window.location='/api'">API</button>
                  </body>
                </html>
                """));

        var result = await collector.CollectAsync(new CrawlRequest { Domain = "https://example.com" }, CancellationToken.None);

        Assert.Contains(result.Pages, page => page.Url == "https://example.com/pricing");
        Assert.Contains(result.Pages, page => page.Url == "https://example.com/api");
        Assert.Contains(result.DiscoveredUrls, url => url == "https://example.com/pricing");
        Assert.Contains(result.DiscoveredUrls, url => url == "https://example.com/api");
    }

    [Fact]
    public async Task CollectAsync_FallsBackToRenderedDomWhenRootFetchTimesOut()
    {
        var collector = CreateCollector(
            new StubUrlPolicyService(),
            new TimeoutRootFetchService(),
            new RenderAwareExtractor(),
            new StubJavaScriptRenderService(
                """
                <html>
                  <body>
                    <a href="/pricing">Pricing</a>
                  </body>
                </html>
                """));

        var result = await collector.CollectAsync(new CrawlRequest { Domain = "https://example.com" }, CancellationToken.None);

        Assert.Contains(result.Pages, page => page.Url == "https://example.com");
        Assert.Contains(result.Pages, page => page.Url == "https://example.com/pricing");
        Assert.DoesNotContain(result.ExcludedUrls, item => item.Reason == "fetch-failed" && item.Url == "https://example.com");
    }

    [Fact]
    public async Task CollectAsync_AllowsRootRedirectToSubdomainOfSameSite()
    {
        var collector = CreateCollector(new UrlPolicyService(), new RootRedirectsToWwwFetchService());

        var result = await collector.CollectAsync(new CrawlRequest { Domain = "https://example.com" }, CancellationToken.None);

        Assert.Single(result.Pages);
        Assert.Equal("https://www.example.com", result.Pages[0].Url);
        Assert.Equal("https://example.com", result.Domain);
    }

    private static WebsiteEvidenceCollector CreateCollector(IPageFetchService fetchService)
        => CreateCollector(new StubUrlPolicyService(), fetchService, new StubPageEvidenceExtractor(), new StubJavaScriptRenderService(null));

    private static WebsiteEvidenceCollector CreateCollector(IUrlPolicyService urlPolicyService, IPageFetchService fetchService)
        => CreateCollector(urlPolicyService, fetchService, new StubPageEvidenceExtractor(), new StubJavaScriptRenderService(null));

    private static WebsiteEvidenceCollector CreateCollector(
        IUrlPolicyService urlPolicyService,
        IPageFetchService fetchService,
        IPageEvidenceExtractor pageEvidenceExtractor)
        => CreateCollector(urlPolicyService, fetchService, pageEvidenceExtractor, new StubJavaScriptRenderService(null));

    private static WebsiteEvidenceCollector CreateCollector(
        IUrlPolicyService urlPolicyService,
        IPageFetchService fetchService,
        IPageEvidenceExtractor pageEvidenceExtractor,
        IJavaScriptRenderService javaScriptRenderService)
    {
        return new WebsiteEvidenceCollector(
            urlPolicyService,
            fetchService,
            javaScriptRenderService,
            pageEvidenceExtractor,
            NullLogger<WebsiteEvidenceCollector>.Instance);
    }

    private sealed class StubUrlPolicyService : IUrlPolicyService
    {
        public Uri Normalize(Uri uri) => new(uri.GetLeftPart(UriPartial.Path).TrimEnd('/'));

        public bool ShouldCrawl(Uri rootUri, Uri candidateUri) => candidateUri.Host.Equals(rootUri.Host, StringComparison.OrdinalIgnoreCase);

        public bool TryCreateAbsolute(Uri currentPage, string href, out Uri? absoluteUri)
        {
            absoluteUri = new Uri(currentPage, href);
            return true;
        }
    }

    private sealed class StubPageFetchService(bool failRoot) : IPageFetchService
    {
        public Task<PageFetchResult> FetchAsync(Uri uri, CancellationToken cancellationToken)
        {
            if (failRoot)
            {
                return Task.FromResult(PageFetchResult.Failure(uri, "root failed"));
            }

            if (uri.AbsoluteUri.EndsWith("/about", StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(PageFetchResult.Failure(uri, "about failed"));
            }

            return Task.FromResult(PageFetchResult.Success(uri, "<html></html>", false));
        }

        public Task<bool> ResourceExistsAsync(Uri uri, CancellationToken cancellationToken)
            => Task.FromResult(true);

        public Task<string?> FetchTextAsync(Uri uri, CancellationToken cancellationToken)
            => Task.FromResult<string?>(null);
    }

    private sealed class DuplicatePageFetchService : IPageFetchService
    {
        public Task<PageFetchResult> FetchAsync(Uri uri, CancellationToken cancellationToken)
        {
            if (uri.AbsoluteUri.EndsWith("/about", StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(PageFetchResult.Success(new Uri("https://example.com/&"), "<html></html>", false));
            }

            return Task.FromResult(PageFetchResult.Success(new Uri("https://example.com/"), "<html></html>", false));
        }

        public Task<bool> ResourceExistsAsync(Uri uri, CancellationToken cancellationToken)
            => Task.FromResult(true);

        public Task<string?> FetchTextAsync(Uri uri, CancellationToken cancellationToken)
            => Task.FromResult<string?>(null);
    }

    private sealed class StubPageEvidenceExtractor : IPageEvidenceExtractor
    {
        public PageExtractionResult Extract(Uri sourceUri, string html, Uri rootUri)
        {
            var discoveredLinks = sourceUri.AbsoluteUri.TrimEnd('/').Equals("https://example.com", StringComparison.OrdinalIgnoreCase)
                ? new[] { "https://example.com/about" }
                : Array.Empty<string>();

            return new PageExtractionResult(
                new PageEvidence
                {
                    Url = sourceUri.GetLeftPart(UriPartial.Path).TrimEnd('/'),
                    Title = "Home",
                    Description = "Primary description",
                    H1 = "Evidence",
                    Headings = ["Signals"],
                    Summary = "Evidence. Home. Signals. Visible body content with a meaningful unique use case."
                },
                sourceUri.AbsoluteUri,
                "en",
                sourceUri.AbsoluteUri,
                discoveredLinks);
        }
    }

    private sealed class HtmlDiscoveredLinksPageEvidenceExtractor : IPageEvidenceExtractor
    {
        public PageExtractionResult Extract(Uri sourceUri, string html, Uri rootUri)
        {
            var normalized = sourceUri.GetLeftPart(UriPartial.Path).TrimEnd('/');
            var discoveredLinks = normalized.Equals("https://example.com", StringComparison.OrdinalIgnoreCase)
                ? new[] { "https://example.com/pricing", "https://example.com/api" }
                : Array.Empty<string>();

            return new PageExtractionResult(
                new PageEvidence
                {
                    Url = normalized,
                    Title = normalized.Split('/').LastOrDefault() is { Length: > 0 } slug ? slug : "home",
                    Description = "desc",
                    H1 = "Heading",
                    Headings = ["Section"],
                    Summary = "Heading. Section. content"
                },
                normalized,
                "en",
                normalized,
                discoveredLinks);
        }
    }

    private sealed class DistinctLandingPageExtractor : IPageEvidenceExtractor
    {
        public PageExtractionResult Extract(Uri sourceUri, string html, Uri rootUri)
        {
            var normalized = sourceUri.GetLeftPart(UriPartial.Path).TrimEnd('/');
            var discoveredLinks = normalized.Equals("https://example.com", StringComparison.OrdinalIgnoreCase)
                ? new[] { "https://example.com/amazon", "https://example.com/youtube" }
                : Array.Empty<string>();

            var slug = normalized.Split('/').LastOrDefault() is { Length: > 0 } last ? last : "home";
            var title = slug.Equals("home", StringComparison.OrdinalIgnoreCase) ? "Home" : $"{slug} landing";
            var h1 = slug.Equals("home", StringComparison.OrdinalIgnoreCase) ? "Home" : $"{slug} use case";

            return new PageExtractionResult(
                new PageEvidence
                {
                    Url = normalized,
                    Title = title,
                    Description = "desc",
                    H1 = h1,
                    Headings = ["Shared section"],
                    Summary = $"{title}. {h1}. Shared layout with unique target page."
                },
                normalized,
                "en",
                "shared-hash",
                discoveredLinks);
        }
    }

    private sealed class DuplicateContentExtractor : IPageEvidenceExtractor
    {
        public PageExtractionResult Extract(Uri sourceUri, string html, Uri rootUri)
        {
            var normalized = sourceUri.GetLeftPart(UriPartial.Path).TrimEnd('/');
            var discoveredLinks = normalized.Equals("https://example.com", StringComparison.OrdinalIgnoreCase)
                ? new[] { "https://example.com/pricing", "https://example.com/api" }
                : Array.Empty<string>();

            return new PageExtractionResult(
                new PageEvidence
                {
                    Url = normalized,
                    Title = normalized.EndsWith("/api", StringComparison.OrdinalIgnoreCase) ? "Pricing" : normalized.EndsWith("/pricing", StringComparison.OrdinalIgnoreCase) ? "Pricing" : "Home",
                    Description = "desc",
                    H1 = normalized.EndsWith("/api", StringComparison.OrdinalIgnoreCase) ? "Pricing" : normalized.EndsWith("/pricing", StringComparison.OrdinalIgnoreCase) ? "Pricing" : "Home",
                    Headings = ["Section"],
                    Summary = "Shared summary"
                },
                normalized,
                "en",
                normalized.Equals("https://example.com", StringComparison.OrdinalIgnoreCase) ? "home-hash" : "shared-hash",
                discoveredLinks);
        }
    }

    private sealed class SitemapEnabledFetchService : IPageFetchService
    {
        private static readonly HashSet<string> AvailablePages = new(StringComparer.OrdinalIgnoreCase)
        {
            "https://example.com/",
            "https://example.com/pricing",
            "https://example.com/docs"
        };

        public Task<PageFetchResult> FetchAsync(Uri uri, CancellationToken cancellationToken)
        {
            var key = uri.AbsoluteUri.TrimEnd('/');
            if (AvailablePages.Contains(uri.AbsoluteUri) || AvailablePages.Contains(key))
            {
                return Task.FromResult(PageFetchResult.Success(uri, "<html></html>", false));
            }

            return Task.FromResult(PageFetchResult.Failure(uri, "not found"));
        }

        public Task<bool> ResourceExistsAsync(Uri uri, CancellationToken cancellationToken)
            => Task.FromResult(true);

        public Task<string?> FetchTextAsync(Uri uri, CancellationToken cancellationToken)
        {
            if (uri.AbsoluteUri.Equals("https://example.com/sitemap.xml", StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult<string?>("""
                    <urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">
                      <url><loc>https://example.com/pricing</loc></url>
                      <url><loc>https://example.com/docs</loc></url>
                    </urlset>
                    """);
            }

            return Task.FromResult<string?>(null);
        }
    }

    private sealed class HtmlDiscoveredLinksFetchService : IPageFetchService
    {
        public Task<PageFetchResult> FetchAsync(Uri uri, CancellationToken cancellationToken)
        {
            return Task.FromResult(PageFetchResult.Success(uri, "<html></html>", false));
        }

        public Task<bool> ResourceExistsAsync(Uri uri, CancellationToken cancellationToken)
            => Task.FromResult(false);

        public Task<string?> FetchTextAsync(Uri uri, CancellationToken cancellationToken)
            => Task.FromResult<string?>(null);
    }

    private sealed class ClientRenderedFetchService : IPageFetchService
    {
        public Task<PageFetchResult> FetchAsync(Uri uri, CancellationToken cancellationToken)
        {
            return Task.FromResult(PageFetchResult.Success(
                uri,
                """
                <html>
                  <body>
                    <div id="app"></div>
                    <script>window.__NEXT_DATA__ = {};</script>
                  </body>
                </html>
                """,
                false));
        }

        public Task<bool> ResourceExistsAsync(Uri uri, CancellationToken cancellationToken)
            => Task.FromResult(false);

        public Task<string?> FetchTextAsync(Uri uri, CancellationToken cancellationToken)
            => Task.FromResult<string?>(null);
    }

    private sealed class StubJavaScriptRenderService(string? html) : IJavaScriptRenderService
    {
        public Task<string?> RenderAsync(Uri uri, CancellationToken cancellationToken)
            => Task.FromResult(html);

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class RenderAwareExtractor : IPageEvidenceExtractor
    {
        public PageExtractionResult Extract(Uri sourceUri, string html, Uri rootUri)
        {
            var normalized = sourceUri.GetLeftPart(UriPartial.Path).TrimEnd('/');
            var discoveredLinks = html.Contains("/pricing", StringComparison.OrdinalIgnoreCase)
                ? new[] { "https://example.com/pricing", "https://example.com/api" }
                : Array.Empty<string>();

            return new PageExtractionResult(
                new PageEvidence
                {
                    Url = normalized,
                    Title = normalized.Split('/').LastOrDefault() is { Length: > 0 } slug ? slug : "home",
                    Description = "desc",
                    H1 = "Heading",
                    Headings = ["Section"],
                    Summary = "Heading. Section. content"
                },
                normalized,
                "en",
                normalized,
                discoveredLinks);
        }
    }

    private sealed class RootRedirectsToWwwFetchService : IPageFetchService
    {
        public Task<PageFetchResult> FetchAsync(Uri uri, CancellationToken cancellationToken)
            => Task.FromResult(PageFetchResult.Success(new Uri("https://www.example.com/"), "<html></html>", false));

        public Task<bool> ResourceExistsAsync(Uri uri, CancellationToken cancellationToken)
            => Task.FromResult(false);

        public Task<string?> FetchTextAsync(Uri uri, CancellationToken cancellationToken)
            => Task.FromResult<string?>(null);
    }

    private sealed class TimeoutRootFetchService : IPageFetchService
    {
        public Task<PageFetchResult> FetchAsync(Uri uri, CancellationToken cancellationToken)
        {
            if (uri.AbsoluteUri.TrimEnd('/').Equals("https://example.com", StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(PageFetchResult.Failure(
                    uri,
                    "The request was canceled due to the configured HttpClient.Timeout of 30 seconds elapsing."));
            }

            return Task.FromResult(PageFetchResult.Success(uri, "<html></html>", false));
        }

        public Task<bool> ResourceExistsAsync(Uri uri, CancellationToken cancellationToken)
            => Task.FromResult(false);

        public Task<string?> FetchTextAsync(Uri uri, CancellationToken cancellationToken)
            => Task.FromResult<string?>(null);
    }

    private sealed class ManyLinksExtractor : IPageEvidenceExtractor
    {
        public PageExtractionResult Extract(Uri sourceUri, string html, Uri rootUri)
        {
            var normalized = sourceUri.GetLeftPart(UriPartial.Path).TrimEnd('/');
            var discoveredLinks = normalized.Equals("https://example.com", StringComparison.OrdinalIgnoreCase)
                ? Enumerable.Range(1, 30).Select(index => $"https://example.com/link-{index}").ToArray()
                : Array.Empty<string>();

            return new PageExtractionResult(
                new PageEvidence
                {
                    Url = normalized,
                    Title = normalized.Split('/').LastOrDefault() is { Length: > 0 } slug ? slug : "home",
                    Description = "desc",
                    H1 = "Heading",
                    Headings = ["Section"],
                    Summary = "Heading. Section. content"
                },
                normalized,
                "en",
                normalized,
                discoveredLinks);
        }
    }

    private sealed class RepeatedSkippedLinksExtractor : IPageEvidenceExtractor
    {
        public PageExtractionResult Extract(Uri sourceUri, string html, Uri rootUri)
        {
            var normalized = sourceUri.GetLeftPart(UriPartial.Path).TrimEnd('/');
            var discoveredLinks = normalized.Equals("https://example.com", StringComparison.OrdinalIgnoreCase)
                ? Enumerable.Range(1, 30).Select(index => $"https://example.com/link-{index}").ToArray()
                : normalized.Equals("https://example.com/link-1", StringComparison.OrdinalIgnoreCase)
                    ? Enumerable.Range(26, 2).Select(index => $"https://example.com/link-{index}").ToArray()
                : Array.Empty<string>();

            return new PageExtractionResult(
                new PageEvidence
                {
                    Url = normalized,
                    Title = normalized.Split('/').LastOrDefault() is { Length: > 0 } slug ? slug : "home",
                    Description = "desc",
                    H1 = "Heading",
                    Headings = ["Section"],
                    Summary = "Heading. Section. content"
                },
                normalized,
                "en",
                normalized,
                discoveredLinks);
        }
    }

    private sealed class PrioritizedLinksExtractor : IPageEvidenceExtractor
    {
        public PageExtractionResult Extract(Uri sourceUri, string html, Uri rootUri)
        {
            var normalized = sourceUri.GetLeftPart(UriPartial.Path).TrimEnd('/');
            var discoveredLinks = normalized.Equals("https://example.com", StringComparison.OrdinalIgnoreCase)
                ? new[]
                {
                    "https://example.com/post-1",
                    "https://example.com/post-2",
                    "https://example.com/pricing",
                    "https://example.com/about",
                    "https://example.com/contact",
                    "https://example.com/post-3",
                    "https://example.com/post-4",
                    "https://example.com/api",
                    "https://example.com/docs",
                    "https://example.com/post-5",
                    "https://example.com/post-6",
                    "https://example.com/post-7",
                    "https://example.com/post-8",
                    "https://example.com/post-9",
                    "https://example.com/post-10",
                    "https://example.com/post-11",
                    "https://example.com/post-12",
                    "https://example.com/post-13",
                    "https://example.com/post-14",
                    "https://example.com/post-15",
                    "https://example.com/post-16"
                }
                : Array.Empty<string>();

            return new PageExtractionResult(
                new PageEvidence
                {
                    Url = normalized,
                    Title = normalized.Split('/').LastOrDefault() is { Length: > 0 } slug ? slug : "home",
                    Description = "desc",
                    H1 = "Heading",
                    Headings = ["Section"],
                    Summary = "Heading. Section. content"
                },
                normalized,
                "en",
                normalized,
                discoveredLinks);
        }
    }
}

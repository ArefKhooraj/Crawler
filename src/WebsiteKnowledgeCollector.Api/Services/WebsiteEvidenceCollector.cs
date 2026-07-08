using System.Xml.Linq;
using WebsiteKnowledgeCollector.Api.Interfaces;
using WebsiteKnowledgeCollector.Api.Models;

namespace WebsiteKnowledgeCollector.Api.Services;

public sealed class WebsiteEvidenceCollector(
    IUrlPolicyService urlPolicyService,
    IPageFetchService pageFetchService,
    IJavaScriptRenderService javaScriptRenderService,
    IPageEvidenceExtractor pageEvidenceExtractor,
    ILogger<WebsiteEvidenceCollector> logger) : IWebsiteEvidenceCollector
{
    private const int MaxPages = 20;
    private const int MaxDepth = 2;
    private const int MaxFollowedLinksPerPage = 40;
    private const int MaxQueuedUrls = 250;
    private static readonly TimeSpan MaxCrawlDuration = TimeSpan.FromSeconds(240);
    private static readonly string[] HighValuePathKeywords =
    [
        "pricing", "price", "plan", "plans", "about", "contact", "feature", "features",
        "service", "services", "solution", "solutions", "product", "products",
        "platform", "api", "docs", "documentation", "blog", "case-study", "customer", "customers"
    ];

    public async Task<CrawlResponse> CollectAsync(CrawlRequest request, CancellationToken cancellationToken)
    {
        if (!TryParseInputUri(request.Domain, out var inputUri))
        {
            throw new ArgumentException("A valid absolute HTTP or HTTPS domain is required.", nameof(request.Domain));
        }

        var rootUri = urlPolicyService.Normalize(inputUri);
        using var crawlBudget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        crawlBudget.CancelAfter(MaxCrawlDuration);

        var queue = new PriorityQueue<(Uri Uri, int Depth), (int Score, long Sequence)>();
        var enqueueSequence = 0L;
        var enqueued = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var processedUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var processedCanonicals = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var processedContentFingerprints = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pages = new List<PageEvidence>();
        var discoveredUrls = new List<string>();
        var crawledUrls = new List<string>();
        var excludedUrls = new List<ExcludedUrlInfo>();
        var excludedUrlKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var siteTitle = string.Empty;
        var siteDescription = string.Empty;
        var siteLanguage = string.Empty;

        Enqueue(rootUri, 0);
        foreach (var sitemapUri in await DiscoverSitemapUrisAsync(rootUri, crawlBudget.Token))
        {
            Enqueue(sitemapUri, 1);
        }

        while (queue.Count > 0 && pages.Count < MaxPages && !crawlBudget.IsCancellationRequested)
        {
            var (currentUri, depth) = queue.Dequeue();
            if (depth > MaxDepth)
            {
                continue;
            }

            logger.LogInformation("Crawling discovered page {Url} at depth {Depth}", currentUri, depth);
            var fetchResult = await pageFetchService.FetchAsync(currentUri, crawlBudget.Token);
            if (!fetchResult.IsSuccess)
            {
                var renderedFallback = await TryRenderFallbackAsync(currentUri, crawlBudget.Token);
                if (renderedFallback is not null)
                {
                    fetchResult = renderedFallback;
                }
                else
                {
                    if (depth == 0)
                    {
                        throw new InvalidOperationException($"Unable to crawl root page: {fetchResult.ErrorMessage}");
                    }

                    AddExcluded(currentUri.AbsoluteUri, "fetch-failed");
                    continue;
                }
            }

            var finalUri = urlPolicyService.Normalize(fetchResult.FinalUri);
            if (!urlPolicyService.ShouldCrawl(rootUri, finalUri))
            {
                if (depth == 0)
                {
                    throw new InvalidOperationException("Root page redirected outside the allowed domain.");
                }

                AddExcluded(finalUri.AbsoluteUri, "invalid-url");
                continue;
            }

            var extraction = pageEvidenceExtractor.Extract(finalUri, fetchResult.Html, rootUri);
            if (ShouldRenderForLinkDiscovery(fetchResult.Html, extraction.DiscoveredInternalLinks.Count))
            {
                logger.LogInformation("Rendering page for additional link discovery: {Url}", finalUri);
                var renderedHtml = await javaScriptRenderService.RenderAsync(finalUri, crawlBudget.Token);
                if (!string.IsNullOrWhiteSpace(renderedHtml))
                {
                    var renderedExtraction = pageEvidenceExtractor.Extract(finalUri, renderedHtml, rootUri);
                    extraction = MergeExtractions(extraction, renderedExtraction);
                }
            }

            EnqueueCanonicalIfDiscovered(extraction.CanonicalUrl, depth + 1);

            foreach (var discoveredLink in extraction.DiscoveredInternalLinks.Take(MaxFollowedLinksPerPage))
            {
                if (!Uri.TryCreate(discoveredLink, UriKind.Absolute, out var absoluteUri))
                {
                    continue;
                }

                Enqueue(absoluteUri, depth + 1);
            }

            foreach (var skippedLink in extraction.DiscoveredInternalLinks.Skip(MaxFollowedLinksPerPage))
            {
                AddExcluded(skippedLink, "crawl-limit");
            }

            if (!processedUrls.Add(extraction.Page.Url))
            {
                AddExcluded(extraction.Page.Url, "duplicate-url");
                continue;
            }

            if (!string.IsNullOrWhiteSpace(extraction.CanonicalUrl) &&
                !processedCanonicals.Add(extraction.CanonicalUrl))
            {
                AddExcluded(extraction.Page.Url, "canonical-duplicate");
                continue;
            }

            var contentFingerprint = BuildContentFingerprint(extraction);
            if (!string.IsNullOrWhiteSpace(contentFingerprint) &&
                !processedContentFingerprints.Add(contentFingerprint))
            {
                AddExcluded(extraction.Page.Url, "duplicate-content");
                continue;
            }

            if (pages.Count == 0)
            {
                siteTitle = extraction.Page.Title;
                siteDescription = extraction.Page.Description;
                siteLanguage = extraction.Language;
            }

            pages.Add(extraction.Page);
            crawledUrls.Add(extraction.Page.Url);
        }

        while (queue.Count > 0)
        {
            var (remainingUri, _) = queue.Dequeue();
            AddExcluded(ToUrlString(remainingUri), "crawl-limit");
        }

        if (pages.Count == 0)
        {
            throw new InvalidOperationException("No crawlable pages were discovered from the requested domain.");
        }

        return new CrawlResponse
        {
            Domain = ToDomainString(rootUri),
            SiteMetadata = new SiteMetadata
            {
                Title = siteTitle,
                Description = siteDescription,
                Language = siteLanguage
            },
            Pages = pages,
            DiscoveredUrls = discoveredUrls,
            CrawledUrls = crawledUrls,
            ExcludedUrls = excludedUrls,
            CrawlStatistics = new CrawlStatistics
            {
                TotalDiscovered = discoveredUrls.Count,
                TotalCrawled = crawledUrls.Count,
                TotalExcluded = excludedUrls.Count
            }
        };

        void Enqueue(Uri uri, int depth)
        {
            var normalized = urlPolicyService.Normalize(uri);
            if (!urlPolicyService.ShouldCrawl(rootUri, normalized))
            {
                AddExcluded(normalized.AbsoluteUri, "invalid-url");
                return;
            }

            if (enqueued.Add(normalized.AbsoluteUri))
            {
                if (enqueued.Count > MaxQueuedUrls)
                {
                    enqueued.Remove(normalized.AbsoluteUri);
                    AddExcluded(ToUrlString(normalized), "crawl-limit");
                    return;
                }

                discoveredUrls.Add(ToUrlString(normalized));
                queue.Enqueue((normalized, depth), (ScoreUrl(rootUri, normalized, depth), enqueueSequence++));
            }
        }

        void EnqueueCanonicalIfDiscovered(string canonicalUrl, int depth)
        {
            if (!Uri.TryCreate(canonicalUrl, UriKind.Absolute, out var absoluteUri))
            {
                return;
            }

            Enqueue(absoluteUri, depth);
        }

        void AddExcluded(string url, string reason)
        {
            var key = $"{reason}|{url}";
            if (!excludedUrlKeys.Add(key))
            {
                return;
            }

            excludedUrls.Add(new ExcludedUrlInfo
            {
                Url = url,
                Reason = reason
            });
        }
    }

    private async Task<PageFetchResult?> TryRenderFallbackAsync(Uri uri, CancellationToken cancellationToken)
    {
        logger.LogInformation("Attempting Playwright fallback for {Url}", uri);
        var renderedHtml = await javaScriptRenderService.RenderAsync(uri, cancellationToken);
        if (string.IsNullOrWhiteSpace(renderedHtml))
        {
            return null;
        }

        return PageFetchResult.Success(uri, renderedHtml, usedJavaScriptRendering: true);
    }

    private async Task<IReadOnlyList<Uri>> DiscoverSitemapUrisAsync(Uri rootUri, CancellationToken cancellationToken)
    {
        var sitemapUrl = new Uri(rootUri, "/sitemap.xml");
        var sitemapText = await pageFetchService.FetchTextAsync(sitemapUrl, cancellationToken);
        if (string.IsNullOrWhiteSpace(sitemapText))
        {
            return [];
        }

        try
        {
            var document = XDocument.Parse(sitemapText);
            return document
                .Descendants()
                .Where(element => element.Name.LocalName == "loc")
                .Select(element => element.Value.Trim())
                .Where(value => Uri.TryCreate(value, UriKind.Absolute, out _))
                .Select(value => new Uri(value))
                .Select(urlPolicyService.Normalize)
                .Where(uri => urlPolicyService.ShouldCrawl(rootUri, uri))
                .DistinctBy(uri => uri.AbsoluteUri, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch
        {
            return [];
        }
    }

    private static string ToDomainString(Uri uri)
        => uri.GetLeftPart(UriPartial.Authority);

    private static bool TryParseInputUri(string? domain, out Uri inputUri)
    {
        inputUri = default!;
        if (string.IsNullOrWhiteSpace(domain))
        {
            return false;
        }

        var candidate = domain.Trim();
        if (Uri.TryCreate(candidate, UriKind.Absolute, out var absoluteUri) &&
            (absoluteUri.Scheme == Uri.UriSchemeHttp || absoluteUri.Scheme == Uri.UriSchemeHttps))
        {
            inputUri = absoluteUri;
            return true;
        }

        if (candidate.Contains("://", StringComparison.Ordinal))
        {
            return false;
        }

        if (!Uri.TryCreate($"https://{candidate}", UriKind.Absolute, out var httpsUri))
        {
            return false;
        }

        if (httpsUri.Scheme != Uri.UriSchemeHttp && httpsUri.Scheme != Uri.UriSchemeHttps)
        {
            return false;
        }

        inputUri = httpsUri;
        return true;
    }

    private static int ScoreUrl(Uri rootUri, Uri candidateUri, int depth)
    {
        var path = candidateUri.AbsolutePath.Trim('/').ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(path))
        {
            return 0;
        }

        var score = depth * 100;
        for (var index = 0; index < HighValuePathKeywords.Length; index++)
        {
            if (path.Contains(HighValuePathKeywords[index], StringComparison.OrdinalIgnoreCase))
            {
                return score + index;
            }
        }

        var segmentCount = path.Split('/', StringSplitOptions.RemoveEmptyEntries).Length;
        score += 500 + Math.Min(segmentCount, 10) * 10;
        score += Math.Min(path.Length, 100);
        return score;
    }

    private static bool ShouldRenderForLinkDiscovery(string html, int discoveredInternalLinkCount)
    {
        if (discoveredInternalLinkCount >= 2)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(html))
        {
            return true;
        }

        return html.Contains("__NEXT_DATA__", StringComparison.OrdinalIgnoreCase) ||
               html.Contains("data-reactroot", StringComparison.OrdinalIgnoreCase) ||
               html.Contains("window.__NUXT__", StringComparison.OrdinalIgnoreCase) ||
               html.Contains("id=\"app\"", StringComparison.OrdinalIgnoreCase) ||
               html.Contains("ng-version", StringComparison.OrdinalIgnoreCase) ||
               html.Contains("_framework/blazor", StringComparison.OrdinalIgnoreCase) ||
               html.Contains("blazor.web.js", StringComparison.OrdinalIgnoreCase);
    }

    private static PageExtractionResult MergeExtractions(PageExtractionResult raw, PageExtractionResult rendered)
    {
        var mergedLinks = raw.DiscoveredInternalLinks
            .Concat(rendered.DiscoveredInternalLinks)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new PageExtractionResult(
            new PageEvidence
            {
                Url = Choose(rendered.Page.Url, raw.Page.Url),
                Title = Choose(rendered.Page.Title, raw.Page.Title),
                Description = Choose(rendered.Page.Description, raw.Page.Description),
                H1 = Choose(rendered.Page.H1, raw.Page.H1),
                Headings = rendered.Page.Headings.Count > 0 ? rendered.Page.Headings : raw.Page.Headings,
                Summary = Choose(rendered.Page.Summary, raw.Page.Summary)
            },
            Choose(rendered.CanonicalUrl, raw.CanonicalUrl),
            Choose(rendered.Language, raw.Language),
            Choose(rendered.ContentHash, raw.ContentHash),
            mergedLinks);
    }

    private static string Choose(string preferred, string fallback)
        => string.IsNullOrWhiteSpace(preferred) ? fallback : preferred;

    private static string BuildContentFingerprint(PageExtractionResult extraction)
    {
        if (string.IsNullOrWhiteSpace(extraction.ContentHash))
        {
            return string.Empty;
        }

        return $"{extraction.ContentHash}|{Normalize(extraction.Page.Title)}|{Normalize(extraction.Page.H1)}";
    }

    private static string Normalize(string value)
        => string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant();

    private static string ToUrlString(Uri uri)
    {
        var normalized = uri.GetLeftPart(UriPartial.Path).TrimEnd('/');
        return string.IsNullOrWhiteSpace(normalized) ? uri.GetLeftPart(UriPartial.Authority) : normalized;
    }
}

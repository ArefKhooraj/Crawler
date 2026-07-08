namespace WebsiteKnowledgeCollector.Api.Models;

public sealed class CrawlResponse
{
    public string Domain { get; init; } = string.Empty;

    public SiteMetadata SiteMetadata { get; init; } = new();

    public IReadOnlyList<PageEvidence> Pages { get; init; } = [];

    public IReadOnlyList<string> DiscoveredUrls { get; init; } = [];

    public IReadOnlyList<string> CrawledUrls { get; init; } = [];

    public IReadOnlyList<ExcludedUrlInfo> ExcludedUrls { get; init; } = [];

    public CrawlStatistics CrawlStatistics { get; init; } = new();
}

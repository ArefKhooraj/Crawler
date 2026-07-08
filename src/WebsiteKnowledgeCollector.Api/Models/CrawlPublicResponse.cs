namespace WebsiteKnowledgeCollector.Api.Models;

public sealed class CrawlPublicResponse
{
    public string Domain { get; init; } = string.Empty;

    public SiteMetadata SiteMetadata { get; init; } = new();

    public IReadOnlyList<PageEvidence> Pages { get; init; } = [];
}

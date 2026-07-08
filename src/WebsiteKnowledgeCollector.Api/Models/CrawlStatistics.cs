namespace WebsiteKnowledgeCollector.Api.Models;

public sealed class CrawlStatistics
{
    public int TotalDiscovered { get; init; }

    public int TotalCrawled { get; init; }

    public int TotalExcluded { get; init; }
}

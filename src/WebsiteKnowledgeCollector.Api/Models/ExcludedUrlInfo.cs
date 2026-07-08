namespace WebsiteKnowledgeCollector.Api.Models;

public sealed class ExcludedUrlInfo
{
    public string Url { get; init; } = string.Empty;

    public string Reason { get; init; } = string.Empty;
}

namespace WebsiteKnowledgeCollector.Api.Models;

public sealed class SiteMetadata
{
    public string Title { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;

    public string Language { get; init; } = string.Empty;
}

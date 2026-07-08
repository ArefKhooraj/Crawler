namespace WebsiteKnowledgeCollector.Api.Models;

public sealed class PageEvidence
{
    public string Url { get; init; } = string.Empty;

    public string Title { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;

    public string H1 { get; init; } = string.Empty;

    public IReadOnlyList<string> Headings { get; init; } = [];

    public string Summary { get; init; } = string.Empty;
}

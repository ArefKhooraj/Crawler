namespace WebsiteKnowledgeCollector.Api.Models;

public sealed class PageExtractionResult(
    PageEvidence page,
    string canonicalUrl,
    string language,
    string contentHash,
    IReadOnlyList<string> discoveredInternalLinks)
{
    public PageEvidence Page { get; } = page;

    public string CanonicalUrl { get; } = canonicalUrl;

    public string Language { get; } = language;

    public string ContentHash { get; } = contentHash;

    public IReadOnlyList<string> DiscoveredInternalLinks { get; } = discoveredInternalLinks;
}

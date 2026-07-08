namespace WebsiteKnowledgeCollector.Api.Interfaces;

public interface IUrlPolicyService
{
    Uri Normalize(Uri uri);

    bool ShouldCrawl(Uri rootUri, Uri candidateUri);

    bool TryCreateAbsolute(Uri currentPage, string href, out Uri? absoluteUri);
}

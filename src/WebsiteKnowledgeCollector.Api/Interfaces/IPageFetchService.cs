using WebsiteKnowledgeCollector.Api.Models;

namespace WebsiteKnowledgeCollector.Api.Interfaces;

public interface IPageFetchService
{
    Task<PageFetchResult> FetchAsync(Uri uri, CancellationToken cancellationToken);

    Task<bool> ResourceExistsAsync(Uri uri, CancellationToken cancellationToken);

    Task<string?> FetchTextAsync(Uri uri, CancellationToken cancellationToken);
}

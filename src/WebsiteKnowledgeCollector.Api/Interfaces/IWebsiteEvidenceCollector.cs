using WebsiteKnowledgeCollector.Api.Models;

namespace WebsiteKnowledgeCollector.Api.Interfaces;

public interface IWebsiteEvidenceCollector
{
    Task<CrawlResponse> CollectAsync(CrawlRequest request, CancellationToken cancellationToken);
}

using WebsiteKnowledgeCollector.Api.Models;

namespace WebsiteKnowledgeCollector.Api.Interfaces;

public interface IPageEvidenceExtractor
{
    PageExtractionResult Extract(Uri sourceUri, string html, Uri rootUri);
}

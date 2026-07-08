namespace WebsiteKnowledgeCollector.Api.Interfaces;

public interface IPageSummaryService
{
    string CreateSummary(string title, string h1, IReadOnlyList<string> headings, string mainContent);
}

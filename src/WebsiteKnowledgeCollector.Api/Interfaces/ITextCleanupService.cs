using HtmlAgilityPack;

namespace WebsiteKnowledgeCollector.Api.Interfaces;

public interface ITextCleanupService
{
    HtmlDocument CreateDocument(string html);

    HtmlDocument CreateCleanDocument(string html, bool removeNavigationAndFooter);

    string NormalizeText(string? text);
}

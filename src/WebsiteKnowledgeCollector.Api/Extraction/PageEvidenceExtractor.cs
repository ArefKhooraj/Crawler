using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using HtmlAgilityPack;
using WebsiteKnowledgeCollector.Api.Interfaces;
using WebsiteKnowledgeCollector.Api.Models;

namespace WebsiteKnowledgeCollector.Api.Extraction;

public sealed partial class PageEvidenceExtractor(
    ITextCleanupService textCleanupService,
    IUrlPolicyService urlPolicyService,
    IPageSummaryService pageSummaryService) : IPageEvidenceExtractor
{
    private const int MaxContentLength = 2500;

    public PageExtractionResult Extract(Uri sourceUri, string html, Uri rootUri)
    {
        var originalDocument = textCleanupService.CreateDocument(html);
        var cleanedDocument = textCleanupService.CreateCleanDocument(html, removeNavigationAndFooter: true);

        var canonicalUrl = NormalizeUrlAttribute(GetAttribute(originalDocument, "//link[@rel='canonical']", "href"));
        var language = textCleanupService.NormalizeText(originalDocument.DocumentNode.SelectSingleNode("//html")?.GetAttributeValue("lang", string.Empty) ?? string.Empty);
        var internalLinks = ExtractDiscoveredInternalLinks(sourceUri, rootUri, originalDocument);
        var headings = GetTexts(cleanedDocument, "//main//h2|//main//h3|//main//h4");
        if (headings.Count == 0)
        {
            headings = GetTexts(cleanedDocument, "//article//h2|//article//h3|//article//h4");
        }
        if (headings.Count == 0)
        {
            headings = GetTexts(cleanedDocument, "//body//h2|//body//h3|//body//h4");
        }

        var title = GetSingleText(originalDocument, "//title");
        var description = GetMetaContent(originalDocument, "//meta[@name='description']");
        var h1 = GetSingleText(cleanedDocument, "//main//h1|//article//h1|//body//h1");
        var mainContent = BuildMainContent(cleanedDocument);
        var page = new PageEvidence
        {
            Url = ToUrlString(urlPolicyService.Normalize(sourceUri)),
            Title = title,
            Description = description,
            H1 = h1,
            Headings = headings,
            Summary = pageSummaryService.CreateSummary(title, h1, headings, mainContent)
        };

        return new PageExtractionResult(page, canonicalUrl, language, ComputeContentHash(title, h1, mainContent), internalLinks);
    }

    private IReadOnlyList<string> ExtractDiscoveredInternalLinks(Uri sourceUri, Uri rootUri, HtmlDocument document)
    {
        var hrefCandidates = EnumerateNodes(document.DocumentNode.SelectNodes("//a[@href]"))
            .Select(link => link.GetAttributeValue("href", string.Empty))
            .Concat(EnumerateNodes(document.DocumentNode.SelectNodes("//*[@routerLink or @routerlink]"))
                .Select(node =>
                {
                    var value = node.GetAttributeValue("routerLink", string.Empty);
                    return string.IsNullOrWhiteSpace(value) ? node.GetAttributeValue("routerlink", string.Empty) : value;
                }))
            .Concat(EnumerateNodes(document.DocumentNode.SelectNodes("//*[@data-href or @data-url or @formaction]"))
                .SelectMany(node => new[]
                {
                    node.GetAttributeValue("data-href", string.Empty),
                    node.GetAttributeValue("data-url", string.Empty),
                    node.GetAttributeValue("formaction", string.Empty)
                }))
            .Concat(EnumerateNodes(document.DocumentNode.SelectNodes("//*[@onclick]"))
                .SelectMany(node => ExtractUrlsFromOnClick(node.GetAttributeValue("onclick", string.Empty))));

        return hrefCandidates
            .Where(href => !string.IsNullOrWhiteSpace(href))
            .Where(href => urlPolicyService.TryCreateAbsolute(sourceUri, href, out _))
            .Select(href =>
            {
                urlPolicyService.TryCreateAbsolute(sourceUri, href, out var absoluteUri);
                return absoluteUri!;
            })
            .Select(urlPolicyService.Normalize)
            .Where(normalized => urlPolicyService.ShouldCrawl(rootUri, normalized))
            .Select(ToUrlString)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private string BuildMainContent(HtmlDocument cleanedDocument)
    {
        var root = cleanedDocument.DocumentNode.SelectSingleNode("//main") ??
                   cleanedDocument.DocumentNode.SelectSingleNode("//article") ??
                   cleanedDocument.DocumentNode.SelectSingleNode("//body");
        if (root is null)
        {
            return string.Empty;
        }

        var snippets = root.DescendantsAndSelf()
            .Where(node => node.Name is "h1" or "h2" or "h3" or "h4" or "p" or "li" or "blockquote" or "pre" or "code")
            .Select(node => textCleanupService.NormalizeText(node.InnerText))
            .Where(text => !string.IsNullOrWhiteSpace(text))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var content = string.Join(' ', snippets);
        return content.Length <= MaxContentLength ? content : content[..MaxContentLength];
    }

    private static string GetSingleText(HtmlDocument document, string xpath)
        => Normalize(HtmlEntity.DeEntitize(document.DocumentNode.SelectSingleNode(xpath)?.InnerText ?? string.Empty));

    private static List<string> GetTexts(HtmlDocument document, string xpath)
        => EnumerateNodes(document.DocumentNode.SelectNodes(xpath))
            .Select(node => Normalize(HtmlEntity.DeEntitize(node.InnerText)))
            .Where(text => !string.IsNullOrWhiteSpace(text))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static string GetMetaContent(HtmlDocument document, string xpath)
        => Normalize(HtmlEntity.DeEntitize(document.DocumentNode.SelectSingleNode(xpath)?.GetAttributeValue("content", string.Empty) ?? string.Empty));

    private static string GetAttribute(HtmlDocument document, string xpath, string attributeName)
        => document.DocumentNode.SelectSingleNode(xpath)?.GetAttributeValue(attributeName, string.Empty) ?? string.Empty;

    private static IEnumerable<HtmlNode> EnumerateNodes(HtmlNodeCollection? nodes)
        => nodes?.AsEnumerable() ?? Enumerable.Empty<HtmlNode>();

    private static string Normalize(string text)
        => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static string NormalizeUrlAttribute(string value)
        => Normalize(HtmlEntity.DeEntitize(value));

    private static IEnumerable<string> ExtractUrlsFromOnClick(string onClick)
    {
        if (string.IsNullOrWhiteSpace(onClick))
        {
            return [];
        }

        return OnClickUrlRegex()
            .Matches(onClick)
            .Select(match => match.Groups["url"].Value)
            .Where(value => !string.IsNullOrWhiteSpace(value));
    }

    private static string ComputeContentHash(string title, string h1, string content)
    {
        var fingerprint = $"{Normalize(title)}\n{Normalize(h1)}\n{Normalize(content)}";
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(fingerprint));
        return Convert.ToHexString(bytes);
    }

    private static string ToUrlString(Uri uri)
    {
        var normalized = uri.GetLeftPart(UriPartial.Path).TrimEnd('/');
        return string.IsNullOrWhiteSpace(normalized) ? uri.GetLeftPart(UriPartial.Authority) : normalized;
    }

    [GeneratedRegex(@"(?ix)(?:location(?:\.href)?\s*=|window\.open\(|router\.(?:push|replace)\(|navigate\(|push\()\s*['""](?<url>[^'""]+)['""]")]
    private static partial Regex OnClickUrlRegex();
}

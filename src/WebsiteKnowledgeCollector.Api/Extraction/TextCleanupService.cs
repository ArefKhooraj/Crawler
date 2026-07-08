using System.Text.RegularExpressions;
using HtmlAgilityPack;
using WebsiteKnowledgeCollector.Api.Interfaces;

namespace WebsiteKnowledgeCollector.Api.Extraction;

public sealed class TextCleanupService : ITextCleanupService
{
    private static readonly string[] AlwaysRemovedTags = ["script", "style", "noscript", "svg"];
    private static readonly string[] StructuralNoiseTags = ["header", "aside"];
    private static readonly string[] NoiseKeywords =
    [
        "cookie", "consent", "newsletter", "subscribe", "popup", "modal", "dialog",
        "breadcrumb", "social", "menu", "navbar", "nav", "footer", "header", "banner",
        "cta", "call-to-action", "trial", "demo", "promo", "teaser", "announcement"
    ];
    private static readonly string[] NoiseRoles = ["banner", "dialog", "navigation", "contentinfo", "complementary"];

    public HtmlDocument CreateDocument(string html)
    {
        var document = new HtmlDocument();
        document.LoadHtml(html);
        return document;
    }

    public HtmlDocument CreateCleanDocument(string html, bool removeNavigationAndFooter)
    {
        var document = CreateDocument(html);
        RemoveNodesByTag(document, AlwaysRemovedTags);
        RemoveNodesByTag(document, StructuralNoiseTags);

        if (removeNavigationAndFooter)
        {
            RemoveNodesByTag(document, ["nav", "footer"]);
        }

        RemoveNoiseNodes(document, removeNavigationAndFooter);
        RemoveCommonCallToActionNodes(document);
        return document;
    }

    public string NormalizeText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var normalized = HtmlEntity.DeEntitize(text);
        normalized = Regex.Replace(normalized, @"\s+", " ").Trim();
        return normalized;
    }

    private void RemoveNodesByTag(HtmlDocument document, IEnumerable<string> tagNames)
    {
        foreach (var tagName in tagNames)
        {
            var nodes = document.DocumentNode.SelectNodes($"//{tagName}");
            if (nodes is null)
            {
                continue;
            }

            foreach (var node in nodes)
            {
                node.Remove();
            }
        }
    }

    private void RemoveNoiseNodes(HtmlDocument document, bool removeNavigationAndFooter)
    {
        var candidates = document.DocumentNode
            .Descendants()
            .Where(node =>
            {
                var attributes = $"{node.GetAttributeValue("id", string.Empty)} {node.GetAttributeValue("class", string.Empty)} {node.GetAttributeValue("role", string.Empty)} {node.GetAttributeValue("aria-label", string.Empty)}";
                var matchesKeyword = NoiseKeywords.Any(keyword => attributes.Contains(keyword, StringComparison.OrdinalIgnoreCase));
                var role = node.GetAttributeValue("role", string.Empty);
                var matchesRole = NoiseRoles.Contains(role, StringComparer.OrdinalIgnoreCase);

                if (!removeNavigationAndFooter)
                {
                    matchesKeyword &= !attributes.Contains("nav", StringComparison.OrdinalIgnoreCase) &&
                                      !attributes.Contains("footer", StringComparison.OrdinalIgnoreCase);
                    matchesRole &= !role.Equals("navigation", StringComparison.OrdinalIgnoreCase) &&
                                   !role.Equals("contentinfo", StringComparison.OrdinalIgnoreCase);
                }

                return matchesKeyword || matchesRole;
            })
            .ToList();

        foreach (var node in candidates)
        {
            node.Remove();
        }
    }

    private void RemoveCommonCallToActionNodes(HtmlDocument document)
    {
        var candidates = document.DocumentNode
            .Descendants()
            .Where(node =>
            {
                var attributes = $"{node.GetAttributeValue("id", string.Empty)} {node.GetAttributeValue("class", string.Empty)} {node.GetAttributeValue("aria-label", string.Empty)}";
                if (!attributes.Contains("cta", StringComparison.OrdinalIgnoreCase) &&
                    !attributes.Contains("trial", StringComparison.OrdinalIgnoreCase) &&
                    !attributes.Contains("demo", StringComparison.OrdinalIgnoreCase) &&
                    !attributes.Contains("promo", StringComparison.OrdinalIgnoreCase) &&
                    !attributes.Contains("teaser", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                var text = NormalizeText(node.InnerText);
                return text.Contains("trial", StringComparison.OrdinalIgnoreCase) ||
                       text.Contains("demo", StringComparison.OrdinalIgnoreCase) ||
                       text.Contains("start free", StringComparison.OrdinalIgnoreCase) ||
                       text.Contains("book a demo", StringComparison.OrdinalIgnoreCase);
            })
            .ToList();

        foreach (var node in candidates)
        {
            node.Remove();
        }
    }
}

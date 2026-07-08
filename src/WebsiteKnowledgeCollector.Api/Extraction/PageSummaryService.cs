using System.Text;
using System.Text.RegularExpressions;
using WebsiteKnowledgeCollector.Api.Interfaces;

namespace WebsiteKnowledgeCollector.Api.Extraction;

public sealed partial class PageSummaryService : IPageSummaryService
{
    private const int MaxSummaryLength = 300;

    public string CreateSummary(string title, string h1, IReadOnlyList<string> headings, string mainContent)
    {
        var fragments = new List<string>();
        AddIfMeaningful(fragments, h1);
        AddIfMeaningful(fragments, title);

        foreach (var heading in headings.Take(2))
        {
            AddIfMeaningful(fragments, heading);
        }

        foreach (var sentence in ExtractSentences(mainContent))
        {
            AddIfMeaningful(fragments, sentence);
            if (string.Join(". ", fragments).Length >= MaxSummaryLength)
            {
                break;
            }
        }

        var summary = string.Join(". ", fragments);
        if (summary.Length <= MaxSummaryLength)
        {
            return summary;
        }

        var trimmed = summary[..MaxSummaryLength].Trim();
        var lastBoundary = trimmed.LastIndexOfAny([' ', '.', '!', '?', '،', '؛']);
        return lastBoundary > 120 ? trimmed[..lastBoundary].TrimEnd(' ', '.', '!', '?', '،', '؛') : trimmed;
    }

    private static IEnumerable<string> ExtractSentences(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            yield break;
        }

        foreach (var sentence in SentenceBoundaryRegex().Split(content))
        {
            var normalized = Normalize(sentence);
            if (normalized.Length < 24)
            {
                continue;
            }

            yield return normalized;
        }
    }

    private static void AddIfMeaningful(ICollection<string> fragments, string value)
    {
        var normalized = Normalize(value);
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return;
        }

        if (fragments.Any(existing => existing.Equals(normalized, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        fragments.Add(normalized);
    }

    private static string Normalize(string value)
        => string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    [GeneratedRegex(@"(?<=[\.\!\?؟؛])\s+")]
    private static partial Regex SentenceBoundaryRegex();
}

using WebsiteKnowledgeCollector.Api.Interfaces;

namespace WebsiteKnowledgeCollector.Api.Infrastructure;

public sealed class UrlPolicyService : IUrlPolicyService
{
    private static readonly string[] DisallowedPathFragments =
    [
        "login",
        "signin",
        "register",
        "signup",
        "auth",
        "dashboard",
        "admin",
        "account",
        "profile",
        "cart",
        "checkout",
        "payment"
    ];

    private static readonly HashSet<string> NonHtmlExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".zip", ".rar", ".jpg", ".jpeg", ".png", ".webp", ".gif", ".svg", ".mp4", ".mp3", ".avi", ".mov"
    };

    public Uri Normalize(Uri uri)
    {
        var builder = new UriBuilder(uri)
        {
            Fragment = string.Empty,
            Query = string.Empty
        };

        builder.Host = builder.Host.ToLowerInvariant();
        builder.Path = NormalizePath(builder.Path);

        if (string.IsNullOrWhiteSpace(builder.Path))
        {
            builder.Path = "/";
        }

        return builder.Uri;
    }

    public bool ShouldCrawl(Uri rootUri, Uri candidateUri)
    {
        if (!candidateUri.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
            !candidateUri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var normalizedRoot = Normalize(rootUri);
        var normalizedCandidate = Normalize(candidateUri);
        if (!IsValidPath(normalizedCandidate.AbsolutePath))
        {
            return false;
        }

        if (!BelongsToSameSite(normalizedRoot.Host, normalizedCandidate.Host))
        {
            return false;
        }

        var path = normalizedCandidate.AbsolutePath.ToLowerInvariant();
        if (DisallowedPathFragments.Any(fragment => path.Contains(fragment, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        var extension = Path.GetExtension(path);
        return string.IsNullOrEmpty(extension) || !NonHtmlExtensions.Contains(extension);
    }

    public bool TryCreateAbsolute(Uri currentPage, string href, out Uri? absoluteUri)
    {
        absoluteUri = null;
        if (string.IsNullOrWhiteSpace(href))
        {
            return false;
        }

        if (href.StartsWith('#') ||
            href.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase) ||
            href.StartsWith("tel:", StringComparison.OrdinalIgnoreCase) ||
            href.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!Uri.TryCreate(currentPage, href, out absoluteUri) || absoluteUri is null)
        {
            return false;
        }

        if (!IsValidPath(absoluteUri.AbsolutePath))
        {
            absoluteUri = null;
            return false;
        }

        absoluteUri = Normalize(absoluteUri);
        return true;
    }

    private static string NormalizePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return "/";
        }

        var normalizedSegments = path
            .Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Select(Uri.UnescapeDataString)
            .Where(segment => !string.IsNullOrWhiteSpace(segment) && segment != ".")
            .ToList();

        if (normalizedSegments.Count == 0)
        {
            return "/";
        }

        return "/" + string.Join('/', normalizedSegments);
    }

    private static bool IsValidPath(string path)
    {
        var segments = path
            .Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Select(Uri.UnescapeDataString);

        foreach (var segment in segments)
        {
            if (segment == ".")
            {
                continue;
            }

            if (!segment.Any(char.IsLetterOrDigit))
            {
                return false;
            }
        }

        return true;
    }

    private static bool BelongsToSameSite(string rootHost, string candidateHost)
    {
        if (candidateHost.Equals(rootHost, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return candidateHost.EndsWith($".{rootHost}", StringComparison.OrdinalIgnoreCase);
    }
}

using WebsiteKnowledgeCollector.Api.Infrastructure;

namespace WebsiteKnowledgeCollector.Tests.Infrastructure;

public sealed class UrlPolicyServiceTests
{
    private readonly UrlPolicyService _service = new();

    [Fact]
    public void Normalize_StripsQueryFragmentAndTrailingSlash()
    {
        var normalized = _service.Normalize(new Uri("https://Example.com/products/?ref=ad#section"));

        Assert.Equal("https://example.com/products", normalized.AbsoluteUri);
    }

    [Fact]
    public void Normalize_CollapsesDuplicateSlashesAndCurrentDirectorySegments()
    {
        var normalized = _service.Normalize(new Uri("https://example.com//platform/./features///"));

        Assert.Equal("https://example.com/platform/features", normalized.AbsoluteUri);
    }

    [Fact]
    public void ShouldCrawl_AllowsSameDomainFamilyAndRejectsExternalSkippedPathsAndNonHtmlResources()
    {
        var root = new Uri("https://example.com");

        Assert.True(_service.ShouldCrawl(root, new Uri("https://www.example.com")));
        Assert.True(_service.ShouldCrawl(root, new Uri("https://blog.example.com/post")));
        Assert.True(_service.ShouldCrawl(root, new Uri("https://app.example.com/platform")));
        Assert.False(_service.ShouldCrawl(root, new Uri("https://other.com/page")));
        Assert.False(_service.ShouldCrawl(root, new Uri("https://example.com/login")));
        Assert.False(_service.ShouldCrawl(root, new Uri("https://example.com/file.pdf")));
        Assert.True(_service.ShouldCrawl(root, new Uri("https://example.com/platform")));
    }

    [Fact]
    public void ShouldCrawl_RejectsInvalidPathRepresentations()
    {
        var root = new Uri("https://example.com");

        Assert.False(_service.ShouldCrawl(root, new Uri("https://example.com/&")));
    }

    [Fact]
    public void TryCreateAbsolute_RejectsInvalidLinks()
    {
        var created = _service.TryCreateAbsolute(new Uri("https://example.com"), "/&", out var absoluteUri);

        Assert.False(created);
        Assert.Null(absoluteUri);
    }
}

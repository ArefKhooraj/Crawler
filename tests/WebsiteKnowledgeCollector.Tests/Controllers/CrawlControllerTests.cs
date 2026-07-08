using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WebsiteKnowledgeCollector.Api.Interfaces;
using WebsiteKnowledgeCollector.Api.Models;

namespace WebsiteKnowledgeCollector.Tests.Controllers;

public sealed class CrawlControllerTests
{
    [Fact]
    public async Task PostCrawl_ReturnsPublicContract()
    {
        await using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.ConfigureServices(services =>
                {
                    services.RemoveAll<IWebsiteEvidenceCollector>();
                    services.AddSingleton<IWebsiteEvidenceCollector>(new StubWebsiteEvidenceCollector());
                });
            });

        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/crawl", new CrawlRequest { Domain = "https://example.com" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<CrawlPublicResponse>();
        Assert.NotNull(payload);
        Assert.Equal("https://example.com", payload.Domain);
        Assert.Single(payload.Pages);
        Assert.Equal("Example", payload.SiteMetadata.Title);
        Assert.Equal("Concise page summary", payload.Pages[0].Summary);
    }

    [Fact]
    public async Task PostCrawl_AcceptsBareDomainRequest()
    {
        await using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.ConfigureServices(services =>
                {
                    services.RemoveAll<IWebsiteEvidenceCollector>();
                    services.AddSingleton<IWebsiteEvidenceCollector>(new StubWebsiteEvidenceCollector());
                });
            });

        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/crawl", new CrawlRequest { Domain = "example.com" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task PostCrawlDebug_ReturnsFullDebugContract()
    {
        await using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.ConfigureServices(services =>
                {
                    services.RemoveAll<IWebsiteEvidenceCollector>();
                    services.AddSingleton<IWebsiteEvidenceCollector>(new StubWebsiteEvidenceCollector());
                });
            });

        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/crawl/debug", new CrawlRequest { Domain = "https://example.com" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<CrawlResponse>();
        Assert.NotNull(payload);
        Assert.Equal(["https://example.com"], payload.DiscoveredUrls);
        Assert.Equal(["https://example.com"], payload.CrawledUrls);
        Assert.Empty(payload.ExcludedUrls);
        Assert.Equal(1, payload.CrawlStatistics.TotalDiscovered);
    }

    private sealed class StubWebsiteEvidenceCollector : IWebsiteEvidenceCollector
    {
        public Task<CrawlResponse> CollectAsync(CrawlRequest request, CancellationToken cancellationToken)
        {
            return Task.FromResult(new CrawlResponse
            {
                Domain = request.Domain,
                SiteMetadata = new SiteMetadata
                {
                    Title = "Example",
                    Description = "Description",
                    Language = "en"
                },
                Pages =
                [
                    new PageEvidence
                    {
                        Url = "https://example.com",
                        Title = "Home",
                        Description = "Description",
                        H1 = "Welcome",
                        Headings = ["Section"],
                        Summary = "Concise page summary"
                    }
                ],
                DiscoveredUrls = ["https://example.com"],
                CrawledUrls = ["https://example.com"],
                ExcludedUrls = [],
                CrawlStatistics = new CrawlStatistics
                {
                    TotalDiscovered = 1,
                    TotalCrawled = 1,
                    TotalExcluded = 0
                }
            });
        }
    }
}

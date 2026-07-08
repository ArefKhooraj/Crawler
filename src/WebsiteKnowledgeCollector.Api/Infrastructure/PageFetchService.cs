using WebsiteKnowledgeCollector.Api.Interfaces;
using WebsiteKnowledgeCollector.Api.Models;

namespace WebsiteKnowledgeCollector.Api.Infrastructure;

public sealed class PageFetchService(
    IHttpClientFactory httpClientFactory,
    ILogger<PageFetchService> logger) : IPageFetchService
{
    public async Task<PageFetchResult> FetchAsync(Uri uri, CancellationToken cancellationToken)
    {
        try
        {
            var client = httpClientFactory.CreateClient("crawler");
            using var response = await client.GetAsync(uri, cancellationToken);
            var finalUri = response.RequestMessage?.RequestUri ?? uri;

            if (!response.IsSuccessStatusCode)
            {
                return PageFetchResult.Failure(finalUri, $"HTTP {(int)response.StatusCode}");
            }

            var html = await response.Content.ReadAsStringAsync(cancellationToken);
            return PageFetchResult.Success(finalUri, html, usedJavaScriptRendering: false);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Failed to fetch {Url}", uri);
            return PageFetchResult.Failure(uri, exception.Message);
        }
    }

    public async Task<bool> ResourceExistsAsync(Uri uri, CancellationToken cancellationToken)
    {
        try
        {
            var client = httpClientFactory.CreateClient("crawler");

            using var headRequest = new HttpRequestMessage(HttpMethod.Head, uri);
            using var headResponse = await client.SendAsync(headRequest, cancellationToken);
            if (headResponse.IsSuccessStatusCode)
            {
                return true;
            }

            if (headResponse.StatusCode != System.Net.HttpStatusCode.MethodNotAllowed)
            {
                return false;
            }

            using var getResponse = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            return getResponse.IsSuccessStatusCode;
        }
        catch (Exception exception)
        {
            logger.LogDebug(exception, "Resource probe failed for {Url}", uri);
            return false;
        }
    }

    public async Task<string?> FetchTextAsync(Uri uri, CancellationToken cancellationToken)
    {
        try
        {
            var client = httpClientFactory.CreateClient("crawler");
            using var response = await client.GetAsync(uri, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            return await response.Content.ReadAsStringAsync(cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogDebug(exception, "Text fetch failed for {Url}", uri);
            return null;
        }
    }

}

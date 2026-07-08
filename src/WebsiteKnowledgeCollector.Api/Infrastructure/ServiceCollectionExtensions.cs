using Polly;
using Polly.Extensions.Http;
using WebsiteKnowledgeCollector.Api.Extraction;
using WebsiteKnowledgeCollector.Api.Interfaces;
using WebsiteKnowledgeCollector.Api.Services;

namespace WebsiteKnowledgeCollector.Api.Infrastructure;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddWebsiteKnowledgeCollector(this IServiceCollection services)
    {
        services.AddHttpClient("crawler")
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                AllowAutoRedirect = true,
                AutomaticDecompression = System.Net.DecompressionMethods.GZip |
                                         System.Net.DecompressionMethods.Deflate |
                                         System.Net.DecompressionMethods.Brotli
            })
            .ConfigureHttpClient(client =>
            {
                client.Timeout = TimeSpan.FromSeconds(60);
                client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0.0.0 Safari/537.36");
                client.DefaultRequestHeaders.Accept.ParseAdd("text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8");
                client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en-US,en;q=0.9");
            })
            .AddPolicyHandler(HttpPolicyExtensions
                .HandleTransientHttpError()
                .WaitAndRetryAsync(3, retryAttempt => TimeSpan.FromMilliseconds(250 * retryAttempt)));

        services.AddScoped<IWebsiteEvidenceCollector, WebsiteEvidenceCollector>();
        services.AddScoped<IUrlPolicyService, UrlPolicyService>();
        services.AddScoped<IPageFetchService, PageFetchService>();
        services.AddScoped<IJavaScriptRenderService, JavaScriptRenderService>();
        services.AddScoped<IPageEvidenceExtractor, PageEvidenceExtractor>();
        services.AddScoped<IPageSummaryService, PageSummaryService>();
        services.AddScoped<ITextCleanupService, TextCleanupService>();

        return services;
    }
}

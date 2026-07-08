using Microsoft.Playwright;
using WebsiteKnowledgeCollector.Api.Interfaces;

namespace WebsiteKnowledgeCollector.Api.Infrastructure;

public sealed class JavaScriptRenderService(ILogger<JavaScriptRenderService> logger) : IJavaScriptRenderService
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private IPlaywright? _playwright;
    private IBrowser? _browser;

    public async Task<string?> RenderAsync(Uri uri, CancellationToken cancellationToken)
    {
        try
        {
            await EnsureBrowserAsync(cancellationToken);

            if (_browser is null)
            {
                return null;
            }

            await using var context = await _browser.NewContextAsync(new BrowserNewContextOptions
            {
                UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0.0.0 Safari/537.36"
            });

            var page = await context.NewPageAsync();
            await page.GotoAsync(uri.AbsoluteUri, new PageGotoOptions
            {
                WaitUntil = WaitUntilState.NetworkIdle,
                Timeout = 45_000
            });

            return await page.ContentAsync();
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Playwright rendering failed for {Url}", uri);
            return null;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_browser is not null)
        {
            await _browser.DisposeAsync();
        }

        _playwright?.Dispose();
        _lock.Dispose();
    }

    private async Task EnsureBrowserAsync(CancellationToken cancellationToken)
    {
        if (_browser is not null)
        {
            return;
        }

        await _lock.WaitAsync(cancellationToken);

        try
        {
            if (_browser is not null)
            {
                return;
            }

            _playwright = await Playwright.CreateAsync();
            _browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
            {
                Headless = true
            });
        }
        finally
        {
            _lock.Release();
        }
    }
}

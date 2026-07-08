namespace WebsiteKnowledgeCollector.Api.Interfaces;

public interface IJavaScriptRenderService : IAsyncDisposable
{
    Task<string?> RenderAsync(Uri uri, CancellationToken cancellationToken);
}

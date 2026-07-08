namespace WebsiteKnowledgeCollector.Api.Models;

public sealed class PageFetchResult
{
    private PageFetchResult(bool isSuccess, Uri finalUri, string html, bool usedJavaScriptRendering, string errorMessage)
    {
        IsSuccess = isSuccess;
        FinalUri = finalUri;
        Html = html;
        UsedJavaScriptRendering = usedJavaScriptRendering;
        ErrorMessage = errorMessage;
    }

    public bool IsSuccess { get; }

    public Uri FinalUri { get; }

    public string Html { get; }

    public bool UsedJavaScriptRendering { get; }

    public string ErrorMessage { get; }

    public static PageFetchResult Success(Uri finalUri, string html, bool usedJavaScriptRendering)
        => new(true, finalUri, html, usedJavaScriptRendering, string.Empty);

    public static PageFetchResult Failure(Uri finalUri, string errorMessage)
        => new(false, finalUri, string.Empty, false, errorMessage);
}

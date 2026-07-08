using Microsoft.AspNetCore.Mvc;
using WebsiteKnowledgeCollector.Api.Interfaces;
using WebsiteKnowledgeCollector.Api.Models;

namespace WebsiteKnowledgeCollector.Api.Controllers;

[ApiController]
[Route("crawl")]
public sealed class CrawlController(IWebsiteEvidenceCollector websiteEvidenceCollector) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(CrawlPublicResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status502BadGateway)]
    public async Task<ActionResult<CrawlPublicResponse>> Crawl([FromBody] CrawlRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var response = await websiteEvidenceCollector.CollectAsync(request, cancellationToken);
            return Ok(ToPublicResponse(response));
        }
        catch (ArgumentException exception)
        {
            return ValidationProblem(detail: exception.Message);
        }
        catch (InvalidOperationException exception)
        {
            return Problem(detail: exception.Message, statusCode: StatusCodes.Status502BadGateway);
        }
    }

    [HttpPost("debug")]
    [ProducesResponseType(typeof(CrawlResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status502BadGateway)]
    public async Task<ActionResult<CrawlResponse>> CrawlDebug([FromBody] CrawlRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var response = await websiteEvidenceCollector.CollectAsync(request, cancellationToken);
            return Ok(response);
        }
        catch (ArgumentException exception)
        {
            return ValidationProblem(detail: exception.Message);
        }
        catch (InvalidOperationException exception)
        {
            return Problem(detail: exception.Message, statusCode: StatusCodes.Status502BadGateway);
        }
    }

    private static CrawlPublicResponse ToPublicResponse(CrawlResponse response)
    {
        return new CrawlPublicResponse
        {
            Domain = response.Domain,
            SiteMetadata = response.SiteMetadata,
            Pages = response.Pages
        };
    }
}

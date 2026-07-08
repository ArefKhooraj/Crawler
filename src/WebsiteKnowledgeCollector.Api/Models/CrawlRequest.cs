using System.ComponentModel.DataAnnotations;

namespace WebsiteKnowledgeCollector.Api.Models;

public sealed class CrawlRequest
{
    [Required]
    public string Domain { get; init; } = string.Empty;
}

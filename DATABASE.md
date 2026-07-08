# WebsiteKnowledgeCollector - Database Documentation

## Overview

**This application has no database.** It is a stateless API that processes requests on-demand and returns results immediately. All data is processed in-memory and is not persisted.

## Architecture Decision

The decision to exclude a database was made for the following reasons:

1. **Stateless Processing**: Each crawl request is independent and self-contained
2. **No Persistence Required**: Results are returned directly to the caller
3. **Simplicity**: Eliminates database setup, migrations, and connection management
4. **Performance**: No database I/O overhead during crawl operations
5. **Scalability**: Stateless design allows horizontal scaling without shared state

## Entities

**None**. The application uses in-memory DTOs (Data Transfer Objects) that exist only during request processing:

| DTO | Purpose | Lifetime |
|-----|---------|----------|
| `CrawlRequest` | Input validation | Request scope |
| `CrawlResponse` | Full crawl output | Request scope |
| `CrawlPublicResponse` | Public API output | Request scope |
| `PageEvidence` | Extracted page data | Request scope |
| `PageFetchResult` | HTTP response wrapper | Request scope |
| `PageExtractionResult` | Internal extraction result | Request scope |
| `SiteMetadata` | Site-level information | Request scope |
| `CrawlStatistics` | Crawl metrics | Request scope |
| `ExcludedUrlInfo` | Exclusion tracking | Request scope |

## Relationships

**None**. DTOs are flat data structures with no relationships:

```
CrawlResponse
├── SiteMetadata (1:1)
├── PageEvidence[] (1:N)
├── ExcludedUrlInfo[] (1:N)
└── CrawlStatistics (1:1)
```

## Indexes

**None**. No database exists to index.

## Constraints

**None**. No database constraints exist. Validation is performed in code:

- `CrawlRequest.Domain`: Required, must be valid HTTP/HTTPS URI
- URL normalization: Enforced by `UrlPolicyService`
- Crawl limits: Enforced by `WebsiteEvidenceCollector` constants

## Migrations

**None**. No database schema exists to migrate.

## Important Business Rules

### Data Lifecycle

1. **Request Arrives**: `CrawlRequest` DTO created with domain
2. **Crawl Processing**: In-memory collections track URLs, pages, exclusions
3. **Response Generated**: `CrawlResponse` DTO populated with results
4. **Response Returned**: All data returned to caller, memory released

### In-Memory Collections

During crawl execution, these collections exist temporarily:

| Collection | Type | Purpose |
|------------|------|---------|
| `queue` | `PriorityQueue` | URLs to crawl, scored by priority |
| `enqueued` | `HashSet<string>` | Deduplication of queued URLs |
| `processedUrls` | `HashSet<string>` | Deduplication of crawled URLs |
| `processedCanonicals` | `HashSet<string>` | Deduplication by canonical URL |
| `processedContentFingerprints` | `HashSet<string>` | Deduplication by content hash |
| `pages` | `List<PageEvidence>` | Extracted page evidence |
| `discoveredUrls` | `List<string>` | All discovered URLs |
| `crawledUrls` | `List<string>` | Successfully crawled URLs |
| `excludedUrls` | `List<ExcludedUrlInfo>` | Excluded URLs with reasons |

### Crawl Limits

| Constant | Value | Purpose |
|----------|-------|---------|
| `MaxPages` | 20 | Maximum pages to process |
| `MaxDepth` | 2 | Maximum link depth from root |
| `MaxFollowedLinksPerPage` | 40 | Links followed per page |
| `MaxQueuedUrls` | 250 | Maximum URLs in queue |
| `MaxCrawlDuration` | 240s | Total crawl timeout |

### Content Fingerprinting

For deduplication, content fingerprints are computed:

```csharp
SHA256(Title + H1 + MainContent)
```

This prevents processing pages with identical content even if URLs differ.

## Future Considerations

If persistence is needed in the future, consider:

1. **Crawl History**: Store completed crawls for auditing
2. **Rate Limiting**: Track request counts per IP
3. **Caching**: Cache crawl results for repeated requests
4. **Analytics**: Track crawl patterns and popular domains

### Recommended Database (if added)

- **SQLite**: For single-instance deployment
- **PostgreSQL**: For production deployment
- **Redis**: For caching and rate limiting

### Entity Schema (hypothetical)

```csharp
public class CrawlJob
{
    public Guid Id { get; set; }
    public string Domain { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public int PagesCrawled { get; set; }
    public string Status { get; set; }
}

public class CrawlPage
{
    public Guid Id { get; set; }
    public Guid CrawlJobId { get; set; }
    public string Url { get; set; }
    public string Title { get; set; }
    public string Description { get; set; }
    public string H1 { get; set; }
    public string Summary { get; set; }
    public DateTime CrawledAt { get; set; }
}
```

## Summary

This application is intentionally database-free. All data processing occurs in-memory during request execution. This design choice simplifies deployment, improves performance, and eliminates the need for database management, migrations, and connection pooling.
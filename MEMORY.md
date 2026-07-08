# WebsiteKnowledgeCollector - AI Memory

## Architecture Decisions

- **Framework**: ASP.NET Core 10.0 Web API, stateless, synchronous request processing
- **No database**: All processing is in-memory; no persistence layer
- **No background jobs**: Crawl runs within request lifecycle (240s max)
- **Interface-based DI**: All services registered via `ServiceCollectionExtensions.AddWebsiteKnowledgeCollector()`
- **Layered architecture**: Controller → Service → Infrastructure/Extraction → Models
- **Primary constructors**: Used throughout for dependency injection
- **Sealed classes**: All services and DTOs are `sealed`
- **Immutable DTOs**: Use `init` properties on all request/response models

## Important Services

| Service | Purpose |
|---------|---------|
| `WebsiteEvidenceCollector` | Orchestrates entire crawl: queue management, deduplication, budget enforcement |
| `PageFetchService` | HTTP client with Polly retry policies (3 retries, 250ms backoff) |
| `JavaScriptRenderService` | Playwright-based rendering for SPA frameworks (React, Vue, Angular, Blazor) |
| `UrlPolicyService` | URL normalization, same-site validation, disallowed path filtering |
| `PageEvidenceExtractor` | HTML parsing via HtmlAgilityPack; extracts titles, headings, links, summaries |
| `PageSummaryService` | Generates 300-char summaries from headings and main content |
| `TextCleanupService` | Removes noise (scripts, styles, nav, footer, CTAs) from HTML |

## Business Rules

- **Max 20 pages** per crawl, **depth 2**, **240s timeout**
- **Max 40 links followed** per page, **250 URLs** queued total
- **High-value paths** prioritized: pricing, about, features, docs, blog, etc.
- **Deduplication**: By URL, canonical URL, and content fingerprint (SHA256 of title+h1+content)
- **JavaScript rendering trigger**: Auto-renders if <2 internal links found AND page contains SPA markers (`__NEXT_DATA__`, `data-reactroot`, `window.__NUXT__`, etc.)
- **Sitemap discovery**: Automatically fetches `/sitemap.xml` and queues discovered URLs

## External Integrations

- **Target websites**: Fetches and parses external web pages via HTTP
- **Playwright**: Headless Chromium browser for JavaScript rendering
- **Polly**: HTTP retry policies (transient error handling)

## Background Jobs

**None**. All processing is synchronous within the request lifecycle.

## Database Structure

**None**. Stateless API with no persistence.

## Important Implementation Details

- **Priority queue**: URLs scored by depth + path keywords (lower score = higher priority)
- **Content fingerprinting**: `SHA256(Title + H1 + MainContent)` for deduplication
- **URL normalization**: Strips query/fragment, lowercases host, normalizes path segments
- **Same-site validation**: Allows subdomains (`*.rootHost`)
- **Disallowed paths**: login, signin, register, signup, auth, dashboard, admin, account, profile, cart, checkout, payment
- **Non-HTML extensions**: .pdf, .zip, .rar, .jpg, .jpeg, .png, .webp, .gif, .svg, .mp4, .mp3, .avi, .mov
- **HTTP client config**: Chrome user agent, GZip/Deflate/Brotli decompression, 60s timeout

## Known Limitations

- **No streaming**: Full HTML must be read into memory
- **No pagination**: Returns all pages in single response
- **No rate limiting**: Relies on server-side limits and Polly retries
- **No authentication**: Cannot crawl authenticated pages
- **JavaScript rendering**: Limited to 45s timeout per page
- **Content extraction**: Strips navigation/footer; may miss important content in sidebars
- **Summary generation**: Simple sentence extraction; no AI/ML summarization

## Frequently Referenced Classes

| Class | File | Usage |
|-------|------|-------|
| `CrawlRequest` | Models/CrawlRequest.cs | Input DTO with `Domain` property |
| `CrawlResponse` | Models/CrawlResponse.cs | Full output with pages, URLs, statistics |
| `CrawlPublicResponse` | Models/CrawlPublicResponse.cs | Public output (domain, metadata, pages only) |
| `PageEvidence` | Models/PageEvidence.cs | Page data: URL, title, description, H1, headings, summary |
| `PageFetchResult` | Models/PageFetchResult.cs | HTTP response wrapper with success/failure state |
| `PageExtractionResult` | Models/PageExtractionResult.cs | Internal result with page, canonical, language, links |
| `SiteMetadata` | Models/SiteMetadata.cs | Site-level title, description, language |
| `CrawlStatistics` | Models/CrawlStatistics.cs | Counts: discovered, crawled, excluded |
| `ExcludedUrlInfo` | Models/ExcludedUrlInfo.cs | URL + reason for exclusion |
| `ServiceCollectionExtensions` | Infrastructure/ServiceCollectionExtensions.cs | DI registration and HTTP client setup |

## API Endpoints

- `POST /crawl` → `CrawlPublicResponse` (public)
- `POST /crawl/debug` → `CrawlResponse` (full debug info)

## Testing

- xUnit tests mirror source structure
- `Microsoft.AspNetCore.Mvc.Testing` for integration tests
- Tests exist for: CrawlController, WebsiteEvidenceCollector, PageEvidenceExtractor, UrlPolicyService
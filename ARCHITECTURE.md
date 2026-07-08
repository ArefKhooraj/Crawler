# WebsiteKnowledgeCollector - Architecture

## Overall Architecture

The application follows a **layered architecture** pattern with clear separation of concerns:

```
┌─────────────────────────────────────────────────────────┐
│                    API Layer (Controllers)               │
├─────────────────────────────────────────────────────────┤
│                 Business Logic (Services)                │
├─────────────────────────────────────────────────────────┤
│              Infrastructure & Extraction                 │
├─────────────────────────────────────────────────────────┤
│                      Models (DTOs)                       │
└─────────────────────────────────────────────────────────┘
```

## Layer Responsibilities

### 1. API Layer (`Controllers/`)
- Handles HTTP requests and responses
- Validates input via model validation
- Maps internal responses to public DTOs
- Returns appropriate HTTP status codes

### 2. Business Logic (`Services/`)
- Orchestrates crawl workflow
- Manages URL queue and prioritization
- Enforces crawl limits and budgets
- Handles deduplication logic

### 3. Infrastructure (`Infrastructure/`)
- HTTP client management with Polly policies
- JavaScript rendering via Playwright
- URL normalization and policy enforcement
- Dependency injection registration

### 4. Extraction (`Extraction/`)
- HTML parsing via HtmlAgilityPack
- Content extraction (titles, headings, summaries)
- Text cleanup and noise removal
- Link discovery and validation

### 5. Models (`Models/`)
- Request/Response DTOs
- Data structures for crawl results
- Immutable with `init` properties

## Request Flow

```mermaid
sequenceDiagram
    participant Client
    participant Controller
    participant Collector
    participant FetchService
    participant RenderService
    participant Extractor
    participant UrlPolicy

    Client->>Controller: POST /crawl {domain}
    Controller->>Collector: CollectAsync(request)
    
    loop For each URL in queue
        Collector->>UrlPolicy: Normalize(uri)
        Collector->>FetchService: FetchAsync(uri)
        
        alt Fetch failed
            Collector->>RenderService: RenderAsync(uri)
            RenderService-->>Collector: Rendered HTML
        end
        
        Collector->>Extractor: Extract(uri, html)
        Extractor-->>Collector: PageExtractionResult
        
        alt Low link count & SPA markers
            Collector->>RenderService: RenderAsync(uri)
            RenderService-->>Collector: Rendered HTML
            Collector->>Extractor: Extract(uri, renderedHtml)
        end
        
        Collector->>UrlPolicy: ShouldCrawl(root, candidate)
    end
    
    Collector-->>Controller: CrawlResponse
    Controller->>Controller: ToPublicResponse()
    Controller-->>Client: CrawlPublicResponse
```

## Dependency Graph

```mermaid
graph TD
    A[CrawlController] --> B[IWebsiteEvidenceCollector]
    B --> C[IUrlPolicyService]
    B --> D[IPageFetchService]
    B --> E[IJavaScriptRenderService]
    B --> F[IPageEvidenceExtractor]
    
    F --> G[ITextCleanupService]
    F --> H[IPageSummaryService]
    F --> C
    
    D --> I[HttpClientFactory]
    E --> J[Playwright]
    
    subgraph Infrastructure
        K[ServiceCollectionExtensions]
        K --> L[HttpClient Configuration]
        K --> M[Polly Policies]
    end
    
    subgraph Models
        N[CrawlRequest]
        O[CrawlResponse]
        P[PageEvidence]
        Q[PageFetchResult]
    end
```

## Major Services

### WebsiteEvidenceCollector (Orchestrator)
- **Purpose**: Coordinates entire crawl workflow
- **Key Methods**: `CollectAsync(CrawlRequest, CancellationToken)`
- **Responsibilities**:
  - URL queue management with priority scoring
  - Crawl budget enforcement (pages, depth, time)
  - Deduplication (URL, canonical, content fingerprint)
  - Sitemap discovery and processing

### PageFetchService (HTTP Client)
- **Purpose**: Fetches web pages via HTTP
- **Key Methods**: `FetchAsync(Uri, CancellationToken)`
- **Features**:
  - Polly retry policies (3 retries, 250ms backoff)
  - Automatic decompression (GZip, Deflate, Brotli)
  - Chrome user agent spoofing
  - 60-second timeout

### JavaScriptRenderService (Playwright)
- **Purpose**: Renders JavaScript-heavy pages
- **Key Methods**: `RenderAsync(Uri, CancellationToken)`
- **Features**:
  - Headless Chromium browser
  - 45-second timeout per page
  - Network idle wait state
  - Lazy browser initialization with semaphore

### UrlPolicyService (URL Validation)
- **Purpose**: Normalizes and validates URLs
- **Key Methods**: `Normalize(Uri)`, `ShouldCrawl(Uri, Uri)`
- **Rules**:
  - Same-site validation (allows subdomains)
  - Disallowed path filtering (login, admin, etc.)
  - Non-HTML extension filtering
  - Path segment normalization

### PageEvidenceExtractor (HTML Parser)
- **Purpose**: Extracts content from HTML
- **Key Methods**: `Extract(Uri, string, Uri)`
- **Extracts**:
  - Title, description, H1, headings
  - Internal links (from href, routerLink, onclick, etc.)
  - Canonical URL, language
  - Content hash for deduplication

## Background Workers

**None**. The application is stateless and processes requests synchronously within the HTTP request lifecycle.

## Scheduled Jobs

**None**. All processing is on-demand via API requests.

## API Flow

### POST /crawl (Public)
```mermaid
graph LR
    A[Request] --> B{Validate}
    B -->|Invalid| C[400 Bad Request]
    B -->|Valid| D[CollectAsync]
    D --> E{Success?}
    E -->|No| F[502 Bad Gateway]
    E -->|Yes| G[ToPublicResponse]
    G --> H[200 OK]
```

### POST /crawl/debug
```mermaid
graph LR
    A[Request] --> B{Validate}
    B -->|Invalid| C[400 Bad Request]
    B -->|Valid| D[CollectAsync]
    D --> E{Success?}
    E -->|No| F[502 Bad Gateway]
    E -->|Yes| G[200 OK]
```

## External APIs

### Target Websites
- **Protocol**: HTTP/HTTPS
- **Purpose**: Fetch and parse web pages
- **Rate limiting**: Relies on server-side limits and Polly retries
- **Authentication**: None (public pages only)

### Playwright Browser
- **Purpose**: JavaScript rendering for SPA frameworks
- **Browser**: Headless Chromium
- **Timeout**: 45 seconds per page
- **User Agent**: Chrome 126.0.0.0

## Database Interaction

**None**. The application is stateless with no persistence layer. All data is processed in-memory and returned in the response.

## Key Design Decisions

1. **Stateless**: No in-memory caching or session state; each request is independent
2. **Interface-based**: All services depend on interfaces, not concrete implementations
3. **Immutable DTOs**: Use `init` properties for data transfer objects
4. **Sealed classes**: All services and DTOs are `sealed` for performance
5. **Primary constructors**: Used throughout for cleaner dependency injection
6. **Cancellation tokens**: Always passed and respected for timeout budgets
7. **Error handling**: ArgumentException for validation, InvalidOperationException for external failures
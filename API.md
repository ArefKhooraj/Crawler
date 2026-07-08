# WebsiteKnowledgeCollector - API Reference

## Base URL

```
http://localhost:5204
```

## Endpoints

### POST /crawl

**Business Purpose**: Crawls a website and returns structured evidence (titles, descriptions, headings, summaries) for up to 20 pages.

**Authentication**: None (public endpoint)

**Request**:

```http
POST /crawl HTTP/1.1
Content-Type: application/json

{
  "domain": "https://example.com"
}
```

**Request DTO**:

| Field | Type | Required | Description |
|-------|------|----------|-------------|
| `domain` | string | Yes | Valid HTTP/HTTPS URL or domain name |

**Validation Rules**:
- `domain` must not be null or empty
- Must be a valid absolute HTTP or HTTPS URI
- If no scheme provided, `https://` is prepended automatically

**Response DTO** (`CrawlPublicResponse`):

```json
{
  "domain": "https://example.com",
  "siteMetadata": {
    "title": "Example Domain",
    "description": "This domain is for use in illustrative examples",
    "language": "en"
  },
  "pages": [
    {
      "url": "https://example.com",
      "title": "Example Domain",
      "description": "This domain is for use in illustrative examples",
      "h1": "Example Domain",
      "headings": ["Example Domain"],
      "summary": "Example Domain. This domain is for use in illustrative examples in documents."
    }
  ]
}
```

**Response Fields**:

| Field | Type | Description |
|-------|------|-------------|
| `domain` | string | Normalized root domain |
| `siteMetadata.title` | string | Title from first crawled page |
| `siteMetadata.description` | string | Meta description from first crawled page |
| `siteMetadata.language` | string | HTML lang attribute from first crawled page |
| `pages` | array | List of extracted page evidence |
| `pages[].url` | string | Normalized page URL |
| `pages[].title` | string | HTML title tag |
| `pages[].description` | string | Meta description tag |
| `pages[].h1` | string | First H1 heading |
| `pages[].headings` | array | H2-H4 headings |
| `pages[].summary` | string | 300-char summary of page content |

**Possible Status Codes**:

| Code | Condition | Error Body |
|------|-----------|------------|
| 200 | Crawl completed successfully | `CrawlPublicResponse` |
| 400 | Invalid domain format | `ValidationProblem` with detail message |
| 502 | Root page unreachable or no pages discovered | `Problem` with detail message |
| 500 | Unexpected server error | `Problem` |

**Error Messages**:

- `"A valid absolute HTTP or HTTPS domain is required."` → 400
- `"Unable to crawl root page: {error}"` → 502
- `"Root page redirected outside the allowed domain."` → 502
- `"No crawlable pages were discovered from the requested domain."` → 502

---

### POST /crawl/debug

**Business Purpose**: Same as `/crawl` but returns full crawl details including all discovered URLs, crawled URLs, excluded URLs, and statistics.

**Authentication**: None (public endpoint)

**Request**:

```http
POST /crawl/debug HTTP/1.1
Content-Type: application/json

{
  "domain": "https://example.com"
}
```

**Request DTO**: Same as `/crawl`

**Response DTO** (`CrawlResponse`):

```json
{
  "domain": "https://example.com",
  "siteMetadata": {
    "title": "Example Domain",
    "description": "This domain is for use in illustrative examples",
    "language": "en"
  },
  "pages": [
    {
      "url": "https://example.com",
      "title": "Example Domain",
      "description": "This domain is for use in illustrative examples",
      "h1": "Example Domain",
      "headings": ["Example Domain"],
      "summary": "Example Domain. This domain is for use in illustrative examples in documents."
    }
  ],
  "discoveredUrls": [
    "https://example.com",
    "https://example.com/about",
    "https://example.com/contact"
  ],
  "crawledUrls": [
    "https://example.com"
  ],
  "excludedUrls": [
    {
      "url": "https://example.com/login",
      "reason": "invalid-url"
    }
  ],
  "crawlStatistics": {
    "totalDiscovered": 3,
    "totalCrawled": 1,
    "totalExcluded": 2
  }
}
```

**Additional Response Fields** (beyond `CrawlPublicResponse`):

| Field | Type | Description |
|-------|------|-------------|
| `discoveredUrls` | array | All URLs found during crawl |
| `crawledUrls` | array | URLs successfully fetched and processed |
| `excludedUrls` | array | URLs skipped with exclusion reason |
| `excludedUrls[].url` | string | Excluded URL |
| `excludedUrls[].reason` | string | Exclusion reason code |
| `crawlStatistics.totalDiscovered` | int | Count of discovered URLs |
| `crawlStatistics.totalCrawled` | int | Count of crawled URLs |
| `crawlStatistics.totalExcluded` | int | Count of excluded URLs |

**Exclusion Reasons**:

| Reason | Description |
|--------|-------------|
| `fetch-failed` | HTTP request failed |
| `invalid-url` | URL failed validation checks |
| `crawl-limit` | Exceeded page/depth/queue limits |
| `duplicate-url` | URL already processed |
| `canonical-duplicate` | Canonical URL already processed |
| `duplicate-content` | Content fingerprint already seen |

**Possible Status Codes**: Same as `/crawl`

---

## Common Headers

**Request Headers**:

| Header | Value |
|--------|-------|
| Content-Type | application/json |
| Accept | application/json |

**Response Headers**:

| Header | Value |
|--------|-------|
| Content-Type | application/json |

## Rate Limiting

None implemented. Crawl limits are enforced per-request:
- Max 20 pages
- Max depth 2
- Max 240 seconds
- Max 250 queued URLs

## Error Response Format

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "Bad Request",
  "status": 400,
  "errors": {
    "Domain": ["A valid absolute HTTP or HTTPS domain is required."]
  },
  "detail": "A valid absolute HTTP or HTTPS domain is required.",
  "traceId": "00-abc123-def456-00"
}
```

## Example Usage

### cURL

```bash
# Public endpoint
curl -X POST http://localhost:5204/crawl \
  -H "Content-Type: application/json" \
  -d '{"domain": "https://example.com"}'

# Debug endpoint
curl -X POST http://localhost:5204/crawl/debug \
  -H "Content-Type: application/json" \
  -d '{"domain": "https://example.com"}'
```

### JavaScript (fetch)

```javascript
const response = await fetch('http://localhost:5204/crawl', {
  method: 'POST',
  headers: { 'Content-Type': 'application/json' },
  body: JSON.stringify({ domain: 'https://example.com' })
});
const data = await response.json();
```

### Python (requests)

```python
import requests

response = requests.post(
    'http://localhost:5204/crawl',
    json={'domain': 'https://example.com'}
)
data = response.json()
```
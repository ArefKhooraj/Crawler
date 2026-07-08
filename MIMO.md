# WebsiteKnowledgeCollector - Project Guidelines

## Project Overview

ASP.NET Core 10.0 Web API that crawls websites to extract structured evidence: titles, descriptions, headings, summaries, and internal link structures. Stateless, synchronous request processing with no database or background jobs.

## Coding Conventions

- **Language**: C# with nullable reference types enabled
- **Framework**: .NET 10.0 (ASP.NET Core)
- **Style**: File-scoped namespaces, primary constructors, collection expressions
- **Immutability**: Use `init` properties on DTOs, `sealed` classes by default
- **No comments**: Code should be self-documenting through naming
- **No XML docs**: Unless explicitly required for public APIs

## Architecture Rules

- **Pattern**: Layered architecture with clear separation of concerns
- **Flow**: Controller → Service → Infrastructure/Extraction → Models
- **Dependencies**: Depend on interfaces, not concrete implementations
- **Stateless**: No in-memory caching or session state; each request is independent
- **Single Responsibility**: Each service handles one concern

## Naming Conventions

- **Interfaces**: Prefix with `I` (e.g., `IPageFetchService`)
- **Services**: Suffix with `Service` (e.g., `UrlPolicyService`)
- **DTOs**: Descriptive names without suffixes (e.g., `CrawlRequest`, `PageEvidence`)
- **Methods**: Verb-noun pattern (e.g., `FetchAsync`, `Extract`, `Normalize`)
- **Private fields**: `_camelCase` with underscore prefix
- **Constants**: `PascalCase` or `UPPER_SNAKE_CASE` for config values

## Folder Responsibilities

```
Controllers/    → HTTP endpoints, request validation, response mapping
Services/       → Core business logic and orchestration
Extraction/     → HTML parsing, content extraction, text processing
Infrastructure/ → HTTP clients, external integrations, DI registration
Interfaces/     → Abstractions for all services
Models/         → DTOs, request/response types, data structures
```

## Dependency Injection Rules

- Register services in `ServiceCollectionExtensions.AddWebsiteKnowledgeCollector()`
- Use `AddScoped` for request-scoped services
- Use `AddHttpClient("crawler")` for HTTP clients with Polly policies
- Never resolve services directly; always use constructor injection
- Prefer interface dependencies over concrete types

## Error Handling Rules

- **Validation errors**: Throw `ArgumentException` → returns 400 Bad Request
- **External failures**: Throw `InvalidOperationException` → returns 502 Bad Gateway
- **Log and swallow**: For non-critical operations (sitemap parsing, resource probes)
- **Never catch and hide**: If an error should propagate, let it bubble up
- **Cancellation tokens**: Always pass and respect `CancellationToken`

## Logging Rules

- Use `ILogger<T>` injected via primary constructor
- `LogInformation` for crawl progress and significant events
- `LogWarning` for recoverable failures (fetch errors, render failures)
- `LogDebug` for probe failures and non-critical paths
- Include structured parameters: `{Url}`, `{Depth}`, `{Reason}`
- Never log sensitive data (credentials, tokens, PII)

## Async Programming Guidelines

- All I/O operations must be `async/await`
- Use `ConfigureAwait(false)` only in library code (not needed in ASP.NET Core)
- Always accept `CancellationToken` parameters
- Use `CancellationTokenSource.CreateLinkedTokenSource` for timeout budgets
- Avoid `.Result` or `.Wait()` - always await
- Use `ValueTask` for hot paths with synchronous completion

## Database Guidelines

**None** - This project has no database. All processing is in-memory and stateless.

## API Conventions

- **Route prefix**: `/crawl`
- **HTTP methods**: `POST` for all operations
- **Content type**: `application/json`
- **Status codes**: 200 (success), 400 (validation), 502 (external failure)
- **Responses**: Wrap in `ActionResult<T>` for proper status code handling
- **OpenAPI**: Enabled in development via `MapOpenApi()`

## Instructions for Future AI Agents

1. **Read existing code first**: Understand patterns before adding new features
2. **Follow interface pattern**: Always create `I{Name}` interface before implementing
3. **Register new services**: Add to `ServiceCollectionExtensions.cs`
4. **Keep it stateless**: Don't add in-memory caching or session state
5. **Respect crawl limits**: Honor `MaxPages`, `MaxDepth`, `MaxCrawlDuration`
6. **Test edge cases**: Invalid URLs, empty responses, JavaScript-heavy sites
7. **Preserve error handling**: Maintain the ArgumentException/InvalidOperationException pattern
8. **Update models**: Use `init` properties, keep DTOs immutable
9. **No external dependencies**: Don't add new NuGet packages without explicit approval
10. **Follow naming**: Use established conventions for new services and methods

## Key Constraints

- **Target framework**: net10.0
- **Max pages per crawl**: 20
- **Max crawl depth**: 2
- **Max crawl duration**: 240 seconds
- **HTTP timeout**: 60 seconds
- **Playwright timeout**: 45 seconds
- **Max summary length**: 300 characters
- **Max content length**: 2500 characters

## Common Pitfalls

- Don't use `HttpClient` directly; use `IHttpClientFactory` with named client "crawler"
- Don't forget to handle `OperationCanceledException` for timeouts
- Don't bypass `UrlPolicyService` for URL normalization
- Don't add synchronous HTTP calls; always use async methods
- Don't modify `CrawlResponse` public API without updating `CrawlPublicResponse` mapping
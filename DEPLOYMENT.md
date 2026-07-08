# WebsiteKnowledgeCollector - Deployment Guide

## Prerequisites

- .NET 10.0 SDK
- Playwright browsers (for JavaScript rendering)
- IIS with ASP.NET Core Module (for Windows hosting)

## Build

### Development Build

```bash
dotnet build
```

### Release Build

```bash
dotnet build -c Release
```

### Output Location

```
artifacts/build2/
```

## Publish

### Self-Contained (Windows)

```bash
dotnet publish -c Release -r win-x64 --self-contained
```

### Framework-Dependent

```bash
dotnet publish -c Release
```

### Output Location

```
artifacts/publish/
```

## IIS Deployment

### 1. Install ASP.NET Core Hosting Bundle

Download and install from: https://dotnet.microsoft.com/download/dotnet

### 2. Configure IIS

1. Open IIS Manager
2. Add Application Pool
   - Name: `WebsiteKnowledgeCollector`
   - .NET CLR Version: `No Managed Code`
3. Add Website
   - Site name: `WebsiteKnowledgeCollector`
   - Application pool: `WebsiteKnowledgeCollector`
   - Physical path: Published output directory
   - Binding: `http:*:5204`

### 3. Web.config (auto-generated)

The publish process generates `web.config` for IIS:

```xml
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <location path="." inheritInChildApplications="false">
    <system.webServer>
      <handlers>
        <add name="aspNetCore" path="*" verb="*" modules="AspNetCoreModuleV2" resourceType="Unspecified" />
      </handlers>
      <aspNetCore processPath="dotnet" arguments=".\WebsiteKnowledgeCollector.dll" stdoutLogEnabled="false" stdoutLogFile=".\logs\stdout" hostingModel="inprocess" />
    </system.webServer>
  </location>
</configuration>
```

### 4. Enable stdout Logging (optional)

```xml
<aspNetCore processPath="dotnet" 
            arguments=".\WebsiteKnowledgeCollector.dll" 
            stdoutLogEnabled="true" 
            stdoutLogFile=".\logs\stdout" 
            hostingModel="inprocess" />
```

Create `logs/` directory in the application root.

## Environment Variables

| Variable | Default | Description |
|----------|---------|-------------|
| `ASPNETCORE_ENVIRONMENT` | `Production` | Environment name (Development, Staging, Production) |
| `ASPNETCORE_URLS` | `http://localhost:5204` | Listening URLs |
| `ASPNETCORE_HTTPS_PORT` | `443` | HTTPS port |

### Setting Environment Variables

**Windows (System Properties)**:
```powershell
[System.Environment]::SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Production", "Machine")
```

**IIS (web.config)**:
```xml
<environmentVariables>
  <environmentVariable name="ASPNETCORE_ENVIRONMENT" value="Production" />
</environmentVariables>
```

**Command Line**:
```bash
set ASPNETCORE_ENVIRONMENT=Production
dotnet WebsiteKnowledgeCollector.dll
```

## Secrets

**None required**. This application does not use secrets or API keys.

If secrets are added in the future:

### User Secrets (Development)

```bash
dotnet user-secrets init
dotnet user-secrets set "ApiKey" "your-api-key"
```

### Environment Variables (Production)

```powershell
[System.Environment]::SetEnvironmentVariable("ApiKey", "your-api-key", "Machine")
```

### Azure Key Vault / AWS Secrets Manager

For cloud deployments, use platform-native secret management.

## Connection Strings

**None required**. This application has no database.

If a database is added in future:

### appsettings.json

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost;Database=WebsiteKnowledgeCollector;Trusted_Connection=True;"
  }
}
```

### Environment Variable

```powershell
[System.Environment]::SetEnvironmentVariable("ConnectionStrings__DefaultConnection", "Server=localhost;Database=WebsiteKnowledgeCollector;", "Machine")
```

## Logging

### Default Configuration

From `appsettings.json`:

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  }
}
```

### Log Levels

| Level | Usage |
|-------|-------|
| `Trace` | Most verbose, not recommended for production |
| `Debug` | Diagnostic information |
| `Information` | Crawl progress, significant events |
| `Warning` | Recoverable failures (fetch errors, render failures) |
| `Error` | Unhandled exceptions |
| `Critical` | Application-ending errors |

### Custom Logging Configuration

**appsettings.Production.json**:

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Warning",
      "Microsoft.AspNetCore": "Warning",
      "WebsiteKnowledgeCollector": "Information"
    }
  }
}
```

### File Logging

Add to `Program.cs`:

```csharp
builder.Logging.AddFile("logs/app-{Date}.txt");
```

Install NuGet package: `Serilog.Extensions.Logging.File`

### Structured Logging

The application uses structured logging:

```csharp
logger.LogInformation("Crawling discovered page {Url} at depth {Depth}", currentUri, depth);
logger.LogWarning(exception, "Failed to fetch {Url}", uri);
```

## Health Checks

**Not implemented**. Add health checks for production monitoring.

### Implementation

Add to `Program.cs`:

```csharp
builder.Services.AddHealthChecks();

app.MapHealthChecks("/health");
```

### Custom Health Check

```csharp
public class PlaywrightHealthCheck : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        // Check Playwright browser availability
        return HealthCheckResult.Healthy("Playwright browser is available");
    }
}
```

### Registration

```csharp
builder.Services.AddHealthChecks()
    .AddCheck<PlaywrightHealthCheck>("playwright");
```

## Reverse Proxy

### Nginx Configuration

```nginx
server {
    listen 80;
    server_name example.com;

    location / {
        proxy_pass http://localhost:5204;
        proxy_http_version 1.1;
        proxy_set_header Upgrade $http_upgrade;
        proxy_set_header Connection keep-alive;
        proxy_set_header Host $host;
        proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
        proxy_set_header X-Forwarded-Proto $scheme;
        proxy_cache_bypass $http_upgrade;
        proxy_read_timeout 300s;
        proxy_connect_timeout 75s;
    }
}
```

### Apache Configuration

```apache
<VirtualHost *:80>
    ServerName example.com
    
    ProxyPreserveHost On
    ProxyPass / http://localhost:5204/
    ProxyPassReverse / http://localhost:5204/
    
    RequestHeader set X-Forwarded-Proto "http"
    RequestHeader set X-Forwarded-For "%{REMOTE_ADDR}s"
</VirtualHost>
```

### IIS Reverse Proxy

1. Install URL Rewrite and Application Request Routing (ARR)
2. Add reverse proxy rule:

```xml
<rule name="ReverseProxy" stopProcessing="true">
  <match url="(.*)" />
  <action type="Rewrite" url="http://localhost:5204/{R:1}" />
  <serverVariables>
    <set name="HTTP_X_FORWARDED_HOST" value="{HTTP_HOST}" />
    <set name="HTTP_X_FORWARDED_PROTO" value="http" />
  </serverVariables>
</rule>
```

## Playwright Setup

### Install Browsers

```bash
pwsh -Command "& {dotnet tool install --global Microsoft.Playwright.CLI; playwright install chromium}"
```

### Linux Dependencies

```bash
sudo apt-get install -y libwoff1 libopus0 libwebpdemux2 libwebpmux3 libwebp6 libenchant1c2a libgudev-1.0-0 libsecret-1-0 libhyphen0 libgdk-pixbuf2.0-0 libpango-1.0-0 libcairo2 libasound2 libnspr4 libnss3 libxss1 libgconf-2-4 libgtk-3-0
```

### Docker

```dockerfile
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
RUN apt-get update && apt-get install -y \
    libwoff1 libopus0 libwebpdemux2 libwebpmux3 libwebp6 \
    libenchant1c2a libgudev-1.0-0 libsecret-1-0 libhyphen0 \
    libgdk-pixbuf2.0-0 libpango-1.0-0 libcairo2 libasound2 \
    libnspr4 libnss3 libxss1 libgconf-2-4 libgtk-3-0
```

## Performance Tuning

### Kestrel Configuration

```csharp
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxConcurrentConnections = 100;
    options.Limits.MaxConcurrentUpgradedConnections = 100;
    options.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(60);
});
```

### HTTP Client Pooling

The application uses `IHttpClientFactory` which manages connection pooling automatically.

### Memory Management

Playwright browser instances are reused across requests via lazy initialization with semaphore synchronization.

## Monitoring

### Application Insights (Azure)

```csharp
builder.Services.AddApplicationInsightsTelemetry();
```

### Prometheus Metrics

```csharp
builder.Services.AddMetrics();
builder.Services.AddPrometheusExporter();
```

## Troubleshooting

### Common Issues

| Issue | Solution |
|-------|----------|
| Playwright fails to start | Run `playwright install chromium` |
| Port already in use | Change `ASPNETCORE_URLS` or stop conflicting process |
| 502 Bad Gateway | Check IIS application pool is started |
| Timeout errors | Increase `MaxCrawlDuration` or `Timeout` |
| Memory issues | Reduce `MaxPages` or `MaxQueuedUrls` |

### Logs Location

- **IIS stdout**: `.\logs\stdout`
- **Windows Event Viewer**: Application log
- **Console**: Standard output when running directly
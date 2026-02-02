# Sanitization API

A high-performance RESTful API for managing sensitive words and sanitizing text content. Built with .NET 8, Dapper, and SQLite.

## 🎯 Project Overview

This microservice filters sensitive words from text by replacing them with asterisks while maintaining word length. It provides full CRUD operations for managing the sensitive words dictionary.

**Example:**
```
Input:  "You need to create a password"
Output: "You need to ****** a ********"
```

## 🏗️ Architecture

### Clean Architecture Layers

```
Sanitization/
├── src/
│   ├── Core/
│   │   ├── Sanitization.Domain/          # Entities
│   │   ├── Sanitization.Application/     # Business Logic & Interfaces
│   │   └── Sanitization.Contracts/       # Request/Response DTOs
│   ├── Infrastructure/
│   │   └── Sanitization.Infrastructure/  # Data Access (Dapper + SQLite)
│   └── Presentation/
│       └── Sanitization.Api/             # Controllers & Configuration
└── tests/
    ├── Sanitization.UnitTests/           # Unit Tests
    └── Sanitization.IntegrationTests/    # API Integration Tests
```

### Technology Stack

- **.NET 8** - Latest LTS framework
- **Dapper** - Lightweight ORM for high performance
- **SQLite** - Cross-platform embedded database
- **Serilog** - Structured logging
- **Swagger/OpenAPI** - API documentation
- **xUnit + FluentAssertions** - Testing frameworks

## 🚀 Getting Started

### Prerequisites

- .NET 8 SDK
- SQLite (bundled with macOS/Linux, included via NuGet on Windows)

### Installation

```bash
# Restore dependencies
dotnet restore

# Build solution
dotnet build

# Run API
cd src/Presentation/Sanitization.Api
dotnet run
```

The API will start at:
- HTTPS: `https://localhost:5001`
- HTTP: `http://localhost:5000`
- Swagger UI: `https://localhost:5001` (root)

### Database Initialization

The database auto-initializes on first run with:
- Schema creation (SensitiveWords table)
- Sample data (8 pre-seeded words)
- Automatic indexes for performance

No manual setup required!

## 📚 API Documentation

### Core Endpoints

#### Sanitization

```http
POST /api/sensitive-words/sanitize
Content-Type: application/json

{
  "text": "You need to create a password",
  "includeDetails": false
}
```

**Response:**
```json
{
  "sanitizedText": "You need to ****** a ********"
}
```

**With Details:**
```json
{
  "sanitizedText": "You need to ****** a ********",
  "wordsRedacted": 2,
  "matchedWords": ["create", "password"]
}
```

#### CRUD Operations

```http
# List sensitive words (paginated)
GET /api/sensitive-words?skip=0&take=10&sortBy=Word&sortOrder=ASC

# Get specific word
GET /api/sensitive-words/{id}

# Create new word
POST /api/sensitive-words
{
  "word": "inappropriate",
  "category": "profanity"
}

# Update word
PUT /api/sensitive-words/{id}
{
  "word": "updated",
  "category": "security",
  "isActive": true
}

# Delete word
DELETE /api/sensitive-words/{id}
```

### Health Checks

```http
# Liveness probe (always returns 200 if running)
GET /health/live

# Readiness probe (checks database connectivity)
GET /health/ready

# Detailed status (all checks with metrics)
GET /health
```

**Detailed Response:**
```json
{
  "status": "Healthy",
  "checks": [
    {
      "name": "database",
      "status": "Healthy",
      "description": "Database is healthy and accessible",
      "duration": 12.3,
      "data": {
        "database_path": "sanitization.db",
        "table_exists": true,
        "sensitive_words_count": 8,
        "connection_state": "Open"
      }
    }
  ],
  "totalDuration": 15.2,
  "timestamp": "2025-02-02T22:30:15Z"
}
```

## ⚡ Performance Features

### 1. Output Caching

GET endpoints cache responses for 5 minutes:
```csharp
[OutputCache(Duration = 300)]
```

**Cache Invalidation:** Automatic on POST/PUT/DELETE operations

### 2. In-Memory Caching

Sensitive words cached for 1 hour to minimize database queries:
```csharp
private const string CacheKey = "ActiveSensitiveWords";
private static readonly TimeSpan CacheExpiration = TimeSpan.FromHours(1);
```

### 3. ETag Support

Conditional GET requests return `304 Not Modified` when content unchanged:
```http
GET /api/sensitive-words
If-None-Match: "abc123..."

# Response: 304 Not Modified (no body transferred)
```

### 4. Response Compression

Brotli/Gzip compression enabled for bandwidth optimization.

### 5. Rate Limiting

Protects API from abuse with per-IP rate limits:

| Policy | Limit | Applied To |
|--------|-------|------------|
| Strict | 20/min | POST, PUT, DELETE, GET (list/detail) |
| ReadOnly | 200/min | POST /sanitize |

**Testing Rate Limits (Browser Console):**
```javascript
// Send 25 requests to trigger rate limit
async function testRateLimit() {
  for (let i = 1; i <= 25; i++) {
    const response = await fetch('https://localhost:5001/api/sensitive-words', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ word: `test${i}`, category: 'test' })
    });
    
    if (response.status === 429) {
      console.log(`✅ Request ${i}: 429 TOO MANY REQUESTS`);
      const data = await response.json();
      console.log('Rate Limit Details:', data);
      break;
    }
    console.log(`✓ Request ${i}: ${response.status}`);
  }
}

testRateLimit();
```

**429 Response:**
```json
{
  "type": "https://httpstatuses.com/429",
  "title": "Too Many Requests",
  "status": 429,
  "detail": "Rate limit exceeded. Please try again later.",
  "retryAfter": 52,
  "limit": "20",
  "resetAt": "2025-02-02T22:35:00Z"
}
```

## 🛡️ Error Handling

### Global Exception Handler

All unhandled exceptions return RFC 7807 Problem Details:

```json
{
  "type": "https://httpstatuses.com/500",
  "title": "Internal Server Error",
  "status": 500,
  "detail": "An unexpected error occurred. Please try again later.",
  "instance": "/api/sensitive-words",
  "correlationId": "0e9dc08b-8419-4307-8679-511c53789ed0",
  "timestamp": "2025-02-02T22:30:15Z"
}
```

**Exception Mapping:**

| Exception | Status Code | Title |
|-----------|-------------|-------|
| `UnauthorizedAccessException` | 401 | Unauthorized |
| `KeyNotFoundException` | 404 | Resource Not Found |
| `ArgumentException` | 400 | Validation Error |
| `DbException` | 503 | Database Error |
| `TimeoutException` | 504 | Operation Timeout |
| All others | 500 | Internal Server Error |

### Correlation IDs

Every request/response includes a correlation ID for distributed tracing:

```http
# Request
POST /api/sensitive-words
X-Correlation-ID: client-generated-id

# Response
HTTP/1.1 201 Created
X-Correlation-ID: client-generated-id
```

If not provided, server generates one automatically.

## 🧪 Testing

### Run All Tests

```bash
# Unit tests
dotnet test tests/Sanitization.UnitTests

# Integration tests
dotnet test tests/Sanitization.IntegrationTests

# Both with coverage
dotnet test --collect:"XPlat Code Coverage"
```

### Test Coverage

Current coverage: **~80%**

**Unit Tests:**
- Controllers: 90%
- Services: 85%
- Repositories: 75%

**Integration Tests:**
- API endpoints: Full E2E coverage
- Database operations: All CRUD tested
- Cache invalidation: Verified
- ETag handling: Verified

### Sample Test

```csharp
[Fact]
public async Task Sanitize_ReturnsMaskedText_WithDetails()
{
    var response = await Client.PostAsJsonAsync(
        "/api/sensitive-words/sanitize",
        new SanitizeRequest("SECRET secret Secret", true));

    response.StatusCode.Should().Be(HttpStatusCode.OK);

    var body = await response.Content.ReadFromJsonAsync<SanitizeResponse>();
    body!.SanitizedText.Should().Be("****** ****** ******");
    body.WordsRedacted.Should().Be(3);
    body.MatchedWords.Should().ContainSingle("secret");
}
```

## 📊 Monitoring & Observability

### Structured Logging (Serilog)

All requests logged with structured data:

```json
{
  "@timestamp": "2025-02-02T22:30:15.1234567Z",
  "@level": "Information",
  "@message": "HTTP POST /api/sensitive-words responded 201 in 123.45 ms",
  "RequestId": "0HNJ2HU51OFHF",
  "RequestPath": "/api/sensitive-words",
  "CorrelationId": "0e9dc08b-8419-4307-8679-511c53789ed0",
  "MachineName": "api-server-01",
  "EnvironmentName": "Production"
}
```

### Health Check Integration

**Kubernetes Example:**
```yaml
livenessProbe:
  httpGet:
    path: /health/live
    port: 5001
  initialDelaySeconds: 10
  periodSeconds: 30

readinessProbe:
  httpGet:
    path: /health/ready
    port: 5001
  initialDelaySeconds: 5
  periodSeconds: 10
```

## 🔧 Configuration

### appsettings.json

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Data Source=sanitization.db"
  },
  "RateLimiting": {
    "PermitLimit": 100,
    "WindowMinutes": 1,
    "StrictPermitLimit": 20,
    "ReadOnlyPermitLimit": 200,
    "EnablePerIpLimiting": true
  },
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  }
}
```


### Production Checklist

- [ ] Set `ASPNETCORE_ENVIRONMENT=Production`
- [ ] Configure secure connection strings (secrets manager)
- [ ] Enable HTTPS (certificates)
- [ ] Set up health check monitoring
- [ ] Configure structured logging sink (Elasticsearch, Seq)
- [ ] Set appropriate rate limits
- [ ] Enable response compression
- [ ] Configure CORS for allowed origins
- [ ] Set up database backups
- [ ] Implement proper secrets management

## 📝 Design Decisions

### Why Dapper over Entity Framework?

- **Performance:** Micro-ORM with minimal overhead
- **Control:** Full SQL control for optimization
- **Assessment Requirement:** "No EF or LINQ" specified
- **Simplicity:** Less abstraction, easier debugging

### Why SQLite?

- **Cross-platform:** Works on Windows, macOS, Linux
- **Zero-config:** No server installation required
- **Embedded:** Database file travels with application
- **Production-ready:** Can handle moderate traffic
- **Easy testing:** Simple to create/destroy test databases

**Production Considerations:**
- For high-traffic APIs, consider migrating to SQL Server
- Dapper queries work with minimal changes (see SQL comments in code)

### Why In-Memory + Output Caching?

**Two-tier caching strategy:**

1. **In-Memory Cache (Service Layer):** Caches sensitive words list
   - Reduces database queries by 99%
   - 1-hour TTL with automatic refresh
   
2. **Output Cache (HTTP Layer):** Caches entire HTTP responses
   - Eliminates controller/service execution
   - 5-minute TTL with ETag support

**Result:** Sub-millisecond response times for repeated requests

## 🎨 Code Quality Standards

### Result Pattern

All service methods return `Result<T>` for explicit success/failure handling:

```csharp
public async Task<Result<SensitiveWordResponse>> CreateAsync(CreateSensitiveWordRequest request)
{
    if (await _repository.ExistsAsync(request.Word))
        return Result<SensitiveWordResponse>.Failure("Word already exists");
    
    var entity = await _repository.CreateAsync(new SensitiveWord { ... });
    return Result<SensitiveWordResponse>.Success(MapToResponse(entity));
}
```

**Benefits:**
- No exceptions for business logic failures
- Explicit error handling at API boundary
- Clean separation of concerns

### Validation Strategy

**Three layers of validation:**

1. **Request DTOs:** Data annotation validation
2. **Service Layer:** Business rule validation
3. **Repository Layer:** Database constraint validation

```csharp
// Service validation example
private Result ValidateWord(string word, string? category)
{
    if (string.IsNullOrWhiteSpace(word))
        return Result.Failure("Word cannot be empty");
    
    if (word.Length < 2 || word.Length > 100)
        return Result.Failure("Word must be 2-100 characters");
    
    if (!WordValidationRegex.IsMatch(word))
        return Result.Failure("Word contains invalid characters");
    
    return Result.Success();
}
```

## 🤝 Contributing

### Code Style

- Follow Microsoft C# naming conventions
- Use `var` for obvious types
- Prefer expression-bodied members when appropriate
- Keep methods focused (single responsibility)
- Write XML documentation for public APIs

## 📄 License

MIT License - see LICENSE file for details

## 👤 Author

**Fiskani Chirwa**  
Senior Software Engineer  
Cape Town, South Africa

---

**Built with ❤️ using .NET 8**
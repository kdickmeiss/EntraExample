# Weather API Client - Entra ID Authentication

This client application demonstrates **best practices** for calling a protected API using Microsoft Entra ID (Azure AD) service-to-service authentication with the **Delegating Handler pattern**.

## 📋 Table of Contents

- [Architecture Overview](#architecture-overview)
- [How It Works](#how-it-works)
- [The Delegating Handler Pattern](#the-delegating-handler-pattern)
- [Best Practices](#best-practices)
- [Configuration](#configuration)
- [Running the Application](#running-the-application)
- [Troubleshooting](#troubleshooting)

## 🏗️ Architecture Overview

```
┌─────────────────────────────────────────────────────────────┐
│                    Client Application                        │
│  ┌──────────────────────────────────────────────────────┐  │
│  │  WeatherClient                                        │  │
│  │  - GetWeatherAsync()                                 │  │
│  │    (Business logic only, no auth code!)              │  │
│  └────────────────┬─────────────────────────────────────┘  │
│                   │ HttpClient.GetAsync()                   │
│                   ▼                                          │
│  ┌──────────────────────────────────────────────────────┐  │
│  │  EntraTokenHandler (DelegatingHandler)               │  │
│  │  - Intercepts request                                │  │
│  │  - Gets/caches access token                          │  │
│  │  - Adds Authorization header                         │  │
│  └────────────────┬─────────────────────────────────────┘  │
│                   │ HTTP Request + Bearer Token             │
└───────────────────┼─────────────────────────────────────────┘
                    │
                    ▼
          ┌─────────────────────┐
          │  Entra ID           │◀──── (1) Get Token
          │  Token Endpoint     │
          └─────────────────────┘
                    │
                    │ (2) Access Token
                    ▼
          ┌─────────────────────┐
          │  Weather API        │◀──── (3) Request + Token
          │  (Protected)        │
          └─────────────────────┘
                    │
                    │ (4) Weather Data
                    ▼
          ┌─────────────────────┐
          │  Client Application │
          └─────────────────────┘
```

## 🔄 How It Works

### Step-by-Step Flow

1. **Client Request**: Your code calls `weatherClient.GetWeatherAsync()`
2. **Handler Intercepts**: `EntraTokenHandler` intercepts the HTTP request before it's sent
3. **Token Check**: Handler checks if cached token exists and is still valid
4. **Get Token** (if needed): Handler requests new token from Entra ID using client credentials
5. **Token Caching**: Token is cached with expiration time (typically 60-90 minutes)
6. **Add Authorization**: Handler adds `Authorization: Bearer {token}` header to request
7. **Send Request**: Request is sent to Weather API with Bearer token
8. **API Validates**: Weather API validates token and checks for required role (`Weather.Read.All`)
9. **Return Data**: Weather data is returned to your application

### Key Components

#### 1. **EntraTokenHandler** (Delegating Handler)
```csharp
public class EntraTokenHandler : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        // Get token (from cache or Entra ID)
        var token = await GetAccessTokenAsync(cancellationToken);
        
        // Add to request
        request.Headers.Authorization = 
            new AuthenticationHeaderValue("Bearer", token);

        // Continue with the request pipeline
        return await base.SendAsync(request, cancellationToken);
    }
}
```

**Responsibilities:**
- Token acquisition
- Token caching (avoids requesting new token for every call)
- Adding Authorization header
- Token refresh when expired

#### 2. **WeatherClient** (Service Class)
```csharp
public class WeatherClient
{
    private readonly HttpClient _httpClient;

    public async Task<WeatherForecast[]> GetWeatherAsync()
    {
        // Just make the call - token handling is automatic!
        var response = await _httpClient.GetAsync("/weatherforecast");
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<WeatherForecast[]>();
    }
}
```

**Responsibilities:**
- Business logic only
- Making HTTP requests
- Deserializing responses
- Error handling

**Notice**: No authentication code! The delegating handler takes care of it automatically.

#### 3. **Program.cs** (Dependency Injection Setup)
```csharp
// Register the handler as a service
builder.Services.AddTransient<EntraTokenHandler>();

// Configure HttpClient with handler
builder.Services.AddHttpClient<WeatherClient>(client =>
{
    client.BaseAddress = new Uri(configuration["WeatherApi:BaseUrl"]);
})
.AddHttpMessageHandler<EntraTokenHandler>();  // ← The magic happens here!
```

## 🎯 The Delegating Handler Pattern

### What is a Delegating Handler?

A **DelegatingHandler** is middleware for `HttpClient` that can:
- Intercept outgoing HTTP requests
- Modify requests before they're sent
- Inspect/modify responses before they're returned
- Chain multiple handlers together

### Why Use It for Authentication?

#### ✅ Benefits

1. **Separation of Concerns**
   - Authentication logic is isolated from business logic
   - `WeatherClient` doesn't need to know about tokens
   - Easy to test business logic without authentication

2. **Reusability**
   - One handler can be used with multiple `HttpClient` instances
   - Same authentication logic for all protected API calls

3. **Token Caching**
   - Tokens are automatically cached
   - Avoids unnecessary token requests
   - Improves performance and reduces load on Entra ID

4. **Centralized Error Handling**
   - Authentication errors handled in one place
   - Easy to implement retry logic
   - Can add circuit breaker patterns

5. **Testability**
   - Mock the handler in unit tests
   - Test business logic without real authentication
   - Test authentication logic separately

6. **Maintainability**
   - Change authentication method in one place
   - Add logging/metrics easily
   - Upgrade to newer auth libraries without touching business code

### Handler Pipeline

Multiple handlers can be chained:

```csharp
builder.Services.AddHttpClient<WeatherClient>(client => { })
    .AddHttpMessageHandler<EntraTokenHandler>()      // 1. Add auth token
    .AddHttpMessageHandler<LoggingHandler>()         // 2. Log request
    .AddHttpMessageHandler<RetryHandler>()           // 3. Retry on failure
    .AddHttpMessageHandler<CircuitBreakerHandler>(); // 4. Circuit breaker
```

Execution order:
```
Request  → Handler1 → Handler2 → Handler3 → HTTP Request → API
Response ← Handler1 ← Handler2 ← Handler3 ← HTTP Response ← API
```

## ✅ Best Practices

### 1. Use Typed HttpClient Pattern

**✅ DO:**
```csharp
// Register typed client
builder.Services.AddHttpClient<WeatherClient>(client => 
{
    client.BaseAddress = new Uri("https://api.example.com");
})
.AddHttpMessageHandler<EntraTokenHandler>();

// Inject in your code
public class MyService
{
    private readonly WeatherClient _client;
    
    public MyService(WeatherClient client)
    {
        _client = client;
    }
}
```

**❌ DON'T:**
```csharp
// Don't create HttpClient instances manually
using var httpClient = new HttpClient(); // ❌ Socket exhaustion!
```

**Why?** Typed clients are:
- Managed by DI container
- Properly disposed
- Avoid socket exhaustion
- Support handler pipeline

### 2. Cache Tokens with Expiration Buffer

**✅ DO:**
```csharp
// Cache token with 5-minute buffer before expiration
if (_cachedToken != null && _tokenExpiry > DateTime.UtcNow.AddMinutes(5))
{
    return _cachedToken;
}
```

**Why?** 
- Avoids token expiring mid-request
- Reduces authentication failures
- Better user experience

### 3. Register Handler as Transient

**✅ DO:**
```csharp
builder.Services.AddTransient<EntraTokenHandler>();
```

**❌ DON'T:**
```csharp
builder.Services.AddSingleton<EntraTokenHandler>(); // ❌ Wrong!
```

**Why?**
- Handlers are created per `HttpClient` instance
- Singleton can cause concurrency issues
- Transient ensures proper lifecycle

### 4. Use Base Address with Relative URLs

**✅ DO:**
```csharp
// In Program.cs
client.BaseAddress = new Uri("https://localhost:7169");

// In WeatherClient
var response = await _httpClient.GetAsync("/weatherforecast"); // ✅ Relative URL
```

**❌ DON'T:**
```csharp
var response = await _httpClient.GetAsync("https://localhost:7169/weatherforecast"); // ❌ Full URL
```

**Why?**
- Easier to change base URL per environment
- More maintainable
- Follows REST conventions

### 5. Handle Token Acquisition Failures

**✅ DO:**
```csharp
private async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken)
{
    try
    {
        var response = await httpClient.PostAsync(tokenEndpoint, content, cancellationToken);
        
        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync();
            _logger.LogError("Token acquisition failed: {Error}", error);
            throw new AuthenticationException($"Failed to get token: {error}");
        }

        response.EnsureSuccessStatusCode();
        // ... rest of code
    }
    catch (HttpRequestException ex)
    {
        _logger.LogError(ex, "Network error during token acquisition");
        throw;
    }
}
```

### 6. Configure Timeouts

**✅ DO:**
```csharp
builder.Services.AddHttpClient<WeatherClient>(client =>
{
    client.BaseAddress = new Uri(configuration["WeatherApi:BaseUrl"]);
    client.Timeout = TimeSpan.FromSeconds(30); // ✅ Set timeout
})
.AddHttpMessageHandler<EntraTokenHandler>();
```

### 7. Use Configuration for All Settings

**✅ DO:**
```csharp
client.BaseAddress = new Uri(builder.Configuration["WeatherApi:BaseUrl"]!);
```

**❌ DON'T:**
```csharp
client.BaseAddress = new Uri("https://localhost:7169"); // ❌ Hardcoded
```

**Why?**
- Different URLs per environment (dev/staging/prod)
- Easier to configure without code changes
- Follows 12-factor app principles

### 8. Store Secrets Securely

**✅ DO - Development:**
```bash
# Use .NET User Secrets
dotnet user-secrets init
dotnet user-secrets set "EntraClient:ClientSecret" "your-secret"
```

**✅ DO - Production:**
- Use Azure Key Vault
- Use managed identities when possible
- Never commit secrets to source control

**❌ DON'T:**
```json
{
  "EntraClient": {
    "ClientSecret": "SEe8Q~sFaBJeDAUDV9..." // ❌ In source control
  }
}
```

### 9. Add Resilience with Polly

**✅ DO:**
```csharp
builder.Services.AddHttpClient<WeatherClient>(client => { })
    .AddHttpMessageHandler<EntraTokenHandler>()
    .AddPolicyHandler(Policy
        .Handle<HttpRequestException>()
        .WaitAndRetryAsync(3, retryAttempt => 
            TimeSpan.FromSeconds(Math.Pow(2, retryAttempt))));
```

**Why?**
- Handles transient failures
- Implements exponential backoff
- Improves reliability

### 10. Log Important Events

**✅ DO:**
```csharp
public class EntraTokenHandler : DelegatingHandler
{
    private readonly ILogger<EntraTokenHandler> _logger;

    protected override async Task<HttpResponseMessage> SendAsync(...)
    {
        _logger.LogDebug("Acquiring access token for request to {Uri}", request.RequestUri);
        
        var token = await GetAccessTokenAsync(cancellationToken);
        
        _logger.LogInformation("Retrieved access token, expires at {Expiry}", _tokenExpiry);
        
        // ... rest of code
    }
}
```

**Log:**
- Token acquisition
- Token expiration
- Authentication failures
- Retry attempts

**Don't log:**
- ❌ Full tokens
- ❌ Client secrets
- ❌ Sensitive data

## ⚙️ Configuration

### appsettings.Development.json

```json
{
  "EntraClient": {
    "TenantId": "f661c651-6e90-4132-a6e4-2711778513e0",
    "ClientId": "c8f47986-a2b3-4a14-8293-36f6eee6c9c0",
    "ClientSecret": "YOUR-CLIENT-SECRET",
    "Scope": "0fa003d9-cbbc-4290-ab5a-307de47fefa8/.default"
  },
  "WeatherApi": {
    "BaseUrl": "https://localhost:7169"
  }
}
```

### Configuration Explanation

| Setting | Description | Example |
|---------|-------------|---------|
| `TenantId` | Your Azure AD tenant ID | `f661c651-6e90-...` |
| `ClientId` | Client app registration ID | `c8f47986-a2b3-...` |
| `ClientSecret` | Client app secret (store securely!) | `5Gp8Q~oa3g-...` |
| `Scope` | API scope to request | `{api-client-id}/.default` |
| `BaseUrl` | Weather API base URL | `https://localhost:7169` |

**Scope Explanation:**
- Format: `{API-Client-ID}/.default`
- `/.default` means "request all app-level permissions granted to this client"
- For client credentials flow, this is the standard pattern

## 🚀 Running the Application

### Prerequisites

1. **Weather API is running** at `https://localhost:7169`
2. **Azure app registrations configured** (see main project README)
3. **Admin consent granted** for the `Weather.Read.All` role

### Start the Client

```bash
cd EntraExample.Client
dotnet run
```

### Expected Output

```
2026-01-29: 15°C - Mild
2026-01-30: -5°C - Freezing
2026-01-31: 22°C - Warm
2026-02-01: 8°C - Cool
2026-02-02: 35°C - Sweltering
```

### What Happens Behind the Scenes

1. `WeatherClient` is injected via DI
2. `GetWeatherAsync()` calls `_httpClient.GetAsync("/weatherforecast")`
3. `EntraTokenHandler` intercepts the request
4. Handler requests token from Entra ID (first time only)
5. Handler adds `Authorization: Bearer {token}` header
6. Request sent to Weather API
7. Weather API validates token and checks role
8. Data returned to client
9. Client prints weather forecasts

## 🐛 Troubleshooting

### "Failed to get token: 404 Not Found"

**Cause**: Wrong tenant ID or malformed URL

**Solution**:
1. Verify `TenantId` in `appsettings.Development.json`
2. Check Azure Portal → Entra ID → Overview → Tenant ID
3. Ensure no extra spaces or line breaks in configuration

### "Failed to get token: 401 Unauthorized"

**Cause**: Wrong client ID or secret

**Solution**:
1. Verify `ClientId` matches your client app registration in Azure
2. Verify `ClientSecret` is correct and not expired
3. Generate new secret if needed

### "403 Forbidden" from Weather API

**Cause**: Token doesn't contain required role

**Solution**:
1. Check admin consent was granted in Azure Portal
2. Verify API permissions include `Weather.Read.All`
3. Request a new token (old one might be cached without role)
4. Decode token at [jwt.ms](https://jwt.ms) - should have `"roles": ["Weather.Read.All"]`

### "Connection refused" or "Cannot connect"

**Cause**: Weather API is not running

**Solution**:
1. Start the Weather API: `cd EntraExample.Api && dotnet run`
2. Verify it's running on the correct port (7169)
3. Check `BaseUrl` in configuration matches API's URL

### Token Caching Issues

**Symptoms**: 
- Using old token without new permissions
- Token expires during long-running operation

**Solution**:
1. Clear token cache by restarting the application
2. Reduce expiration buffer if needed
3. Add explicit token refresh logic for long operations

### Debugging Tips

**Enable detailed logging:**

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Debug",
      "System.Net.Http": "Debug"
    }
  }
}
```

**Inspect token:**
1. Add logging to print the token
2. Copy token to [jwt.ms](https://jwt.ms)
3. Verify:
   - `aud` matches API client ID
   - `roles` contains `Weather.Read.All`
   - `exp` is in the future (not expired)

## 📚 Additional Resources

- [HttpClient Best Practices](https://docs.microsoft.com/en-us/dotnet/fundamentals/networking/http/httpclient-guidelines)
- [DelegatingHandler Documentation](https://docs.microsoft.com/en-us/dotnet/api/system.net.http.delegatinghandler)
- [OAuth 2.0 Client Credentials Flow](https://docs.microsoft.com/en-us/azure/active-directory/develop/v2-oauth2-client-creds-grant-flow)
- [Polly Resilience Library](https://github.com/App-vNext/Polly)
- [Main API Documentation](../EntraExample.Api/README.md)

## 🎓 Key Takeaways

1. **Delegating Handler = Best Practice** for adding cross-cutting concerns (auth, logging, retry)
2. **Typed HttpClient** avoids common pitfalls (socket exhaustion, memory leaks)
3. **Token Caching** improves performance and reduces Entra ID load
4. **Separation of Concerns** keeps business logic clean and testable
5. **Configuration Over Code** makes apps flexible across environments
6. **Secure Secret Management** protects your credentials

---

**Questions?** Check the main [EntraExample.Api README](../EntraExample.Api/README.md) or Microsoft Identity Platform documentation.

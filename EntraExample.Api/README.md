# Entra ID Service-to-Service Authentication Guide

This project demonstrates how to implement secure service-to-service authentication using Microsoft Entra ID (formerly Azure AD) with ASP.NET Core.

## 📋 Table of Contents

- [Overview](#overview)
- [Architecture](#architecture)
- [Azure Configuration](#azure-configuration)
- [Application Configuration](#application-configuration)
- [Testing the API](#testing-the-api)
- [Best Practices](#best-practices)
- [Troubleshooting](#troubleshooting)

## 🔍 Overview

This API uses **OAuth 2.0 Client Credentials Flow** for service-to-service authentication. This flow is ideal when:

- No user is involved (service-to-service communication)
- A daemon/background service needs to call an API
- You need to authenticate based on application identity, not user identity

### Key Concepts

- **Client Credentials Flow**: Service authenticates using client ID and secret to get an access token
- **App Roles**: Define what permissions an application has (not user scopes)
- **JWT Bearer Token**: Token validated by the API to authorize requests

## 🏗️ Architecture

```
┌─────────────────┐                  ┌──────────────────────┐
│                 │                  │                      │
│  Client Service │                  │  Microsoft Entra ID  │
│  (Client App)   │─────(1)──────────▶│                      │
│                 │  Get Token       │                      │
└─────────────────┘                  └──────────────────────┘
         │                                      │
         │                                      │
         │◀──────────(2)─────────────────────────┘
         │          Access Token
         │          (with roles claim)
         │
         │
         │           ┌──────────────────────┐
         │           │                      │
         └───(3)────▶│   Weather API        │
             Request │   (API App)          │
             + Token │                      │
                     └──────────────────────┘
```

**Flow:**
1. Client authenticates with Entra ID using client credentials
2. Entra ID returns JWT access token with `roles` claim
3. Client calls API with token in Authorization header
4. API validates token and checks for required role

## ⚙️ Azure Configuration

### Step 1: Create API App Registration

This represents your API service.

1. Go to **Azure Portal** → **Entra ID** → **App registrations**
2. Click **New registration**
3. Configure:
   - **Name**: `Weather API` (or your API name)
   - **Supported account types**: `Accounts in this organizational directory only`
   - **Redirect URI**: Leave empty (not needed for APIs)
4. Click **Register**
5. **Save the Application (client) ID** - this is your API's identity

### Step 2: Expose an API

This makes your API discoverable for permission grants.

1. In your API app registration, go to **Expose an API**
2. Click **Set** next to "Application ID URI"
3. Accept the default: `api://<your-api-client-id>`
   - Example: `api://0fa003d9-cbbc-4290-ab5a-307de47fefa8`
4. Click **Save**

### Step 3: Define App Roles

App roles define what permissions exist for your API.

1. In your API app registration, go to **App roles**
2. Click **Create app role**
3. Configure:
   - **Display name**: `Weather.Read.All`
   - **Allowed member types**: `Applications` ⚠️ (not Users/Groups)
   - **Value**: `Weather.Read.All`
   - **Description**: `Read weather forecast data`
   - **Enable this app role**: ✅ Checked
4. Click **Apply**

> 💡 **Tip**: Use descriptive role names like `Resource.Action.Scope` (e.g., `Weather.Read.All`, `Orders.Write.All`)

### Step 4: Create Client App Registration

This represents the service that will call your API.

1. Go to **App registrations** → **New registration**
2. Configure:
   - **Name**: `Weather Client` (or your client service name)
   - **Supported account types**: `Accounts in this organizational directory only`
3. Click **Register**
4. **Save the Application (client) ID** - this is your client's identity

### Step 5: Create Client Secret

The client uses this secret to authenticate.

1. In your client app registration, go to **Certificates & secrets**
2. Click **New client secret**
3. Configure:
   - **Description**: `Local Development Secret` or `Production Secret`
   - **Expires**: Choose appropriate duration (6 months, 12 months, 24 months)
4. Click **Add**
5. **⚠️ IMPORTANT**: Copy the **Value** immediately - it won't be shown again!

> 🔒 **Security**: Store secrets in Azure Key Vault or secure secret management, never commit to source control

### Step 6: Grant API Permissions

Grant your client app permission to call your API.

1. In your **client** app registration, go to **API permissions**
2. Click **Add a permission**
3. Go to **My APIs** tab
4. Select your **Weather API**
5. Choose **Application permissions** (not Delegated)
6. Select the checkbox for `Weather.Read.All`
7. Click **Add permissions**
8. **⚠️ CRITICAL**: Click **Grant admin consent for [Your Organization]**
   - This is required for client credentials flow
   - Requires admin privileges

> ⚡ **Important**: Without admin consent, tokens won't contain the `roles` claim!

### Verification Checklist

- [ ] API app registration created with Application ID URI
- [ ] App role `Weather.Read.All` defined with "Applications" member type
- [ ] Client app registration created
- [ ] Client secret created and saved securely
- [ ] API permission granted to client app
- [ ] ✅ Admin consent granted (green checkmark should appear)

## 🔧 Application Configuration

### appsettings.json

Configure your API to validate tokens:

```json
{
  "AzureAd": {
    "Instance": "https://login.microsoftonline.com/",
    "TenantId": "YOUR-TENANT-ID",
    "ClientId": "YOUR-API-CLIENT-ID",
    "Audience": "YOUR-API-CLIENT-ID"
  },
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*"
}
```

**Configuration Explanation:**

- `Instance`: Microsoft login endpoint (always this value)
- `TenantId`: Your organization's tenant ID from Azure
- `ClientId`: Your **API's** application (client) ID
- `Audience`: Expected audience in the token (usually same as ClientId)

> 🔐 **Security Tip**: Use different configurations per environment (Development, Staging, Production)

### Program.cs

```csharp
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Identity.Web;

var builder = WebApplication.CreateBuilder(args);

// Add JWT Bearer authentication with Microsoft Identity
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddMicrosoftIdentityWebApi(builder.Configuration.GetSection("AzureAd"));

builder.Services.AddAuthorization();
builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.UseAuthentication(); // Validate JWT tokens
app.UseAuthorization();  // Check roles/policies

var summaries = new[]
{
    "Freezing", "Bracing", "Chilly", "Cool", "Mild", "Warm", "Balmy", "Hot", "Sweltering", "Scorching"
};

// Protected endpoint with role-based authorization
app.MapGet("/weatherforecast", () =>
    {
        var forecast = Enumerable.Range(1, 5).Select(index =>
                new WeatherForecast
                (
                    DateOnly.FromDateTime(DateTime.Now.AddDays(index)),
                    Random.Shared.Next(-20, 55),
                    summaries[Random.Shared.Next(summaries.Length)]
                ))
            .ToArray();
        return forecast;
    })
    .WithName("GetWeatherForecast")
    .RequireAuthorization(policy => policy.RequireRole("Weather.Read.All"));

app.Run();

record WeatherForecast(DateOnly Date, int TemperatureC, string? Summary)
{
    public int TemperatureF => 32 + (int)(TemperatureC / 0.5556);
}
```

**Key Points:**

- `.RequireAuthorization()` ensures only authenticated requests are allowed
- `policy.RequireRole("Weather.Read.All")` checks for specific app role in token
- Roles come from the `roles` claim in the JWT token

## 🧪 Testing the API

### Using HTTP File (EntraExample.http)

Create an `.http` file for testing:

```http
@EntraExample_HostAddress = https://localhost:7169

# Step 1: Get access token from Entra ID
# @name getToken
POST https://login.microsoftonline.com/YOUR-TENANT-ID/oauth2/v2.0/token
Content-Type: application/x-www-form-urlencoded

client_id=YOUR-CLIENT-APP-ID
&scope=YOUR-API-CLIENT-ID/.default
&client_secret=YOUR-CLIENT-SECRET
&grant_type=client_credentials

###

# Step 2: Call API with token
GET {{EntraExample_HostAddress}}/weatherforecast/
Accept: application/json
Authorization: Bearer {{getToken.response.body.access_token}}
```

**Parameter Explanation:**

- `client_id`: Your **client app's** application ID (the service calling the API)
- `scope`: Your **API's** application ID + `/.default` (requests all granted permissions)
- `client_secret`: The secret you created for your client app
- `grant_type`: Always `client_credentials` for service-to-service

> 💡 **Note**: The `@name getToken` captures the response, and `{{getToken.response.body.access_token}}` uses the token dynamically

### Expected Results

**Successful Response (200 OK):**
```json
[
  {
    "date": "2026-01-29",
    "temperatureC": 15,
    "summary": "Mild",
    "temperatureF": 58
  },
  ...
]
```

**Unauthorized (401):**
- Token is missing, expired, or invalid
- Check token expiration and signature

**Forbidden (403):**
- Token is valid but missing required role
- Verify admin consent was granted
- Check token contains `"roles": ["Weather.Read.All"]`

### Debugging Tokens

Use [jwt.ms](https://jwt.ms) to decode your token and verify:

1. Copy the access token from the POST response
2. Paste into https://jwt.ms
3. Check for:
   - `aud`: Should match your API's client ID
   - `roles`: Should contain `["Weather.Read.All"]`
   - `exp`: Token expiration (Unix timestamp)
   - `iss`: Should be `https://sts.windows.net/YOUR-TENANT-ID/`

## ✅ Best Practices

### Security

1. **Never commit secrets to source control**
   - Use Azure Key Vault for production
   - Use User Secrets for local development: `dotnet user-secrets set "AzureAd:ClientSecret" "your-secret"`
   - Add secrets to `.gitignore`

2. **Use separate app registrations per service**
   - Each service should have its own identity
   - Makes permission management clearer
   - Easier to audit and revoke access

3. **Implement principle of least privilege**
   - Only grant roles that are actually needed
   - Create specific roles for different operations (Read vs Write)
   - Review permissions regularly

4. **Rotate secrets regularly**
   - Set reasonable expiration dates (not "never")
   - Create new secret before old one expires
   - Update all services before deleting old secret

5. **Use certificate-based authentication in production**
   - More secure than client secrets
   - Harder to leak or steal
   - Can be managed through Azure Key Vault

### Authorization

1. **Always use role-based authorization for service-to-service**
   - Client credentials flow doesn't have user scopes
   - Use app roles, not delegated permissions
   - Define roles in API app registration

2. **Validate roles in your code**
   - Use `.RequireAuthorization(policy => policy.RequireRole("RoleName"))`
   - Or define named policies for reusability
   - Don't rely only on authentication - check authorization!

3. **Use meaningful role names**
   - Follow pattern: `Resource.Action.Scope`
   - Examples: `Orders.Read.All`, `Customers.Write.Own`
   - Makes permissions self-documenting

### Development

1. **Use separate tenants/apps for dev, staging, production**
   - Isolate environments
   - Different secrets per environment
   - Easier to manage and troubleshoot

2. **Enable detailed logging during development**
   ```json
   "Logging": {
     "LogLevel": {
       "Default": "Information",
       "Microsoft.AspNetCore.Authentication": "Debug",
       "Microsoft.IdentityModel": "Debug"
     }
   }
   ```

3. **Test with expired tokens**
   - Ensure proper error handling
   - Return meaningful error messages
   - Log authentication failures

4. **Document your API permissions**
   - Keep README updated with required roles
   - Document which roles are needed for each endpoint
   - Include example tokens for testing

### Operational

1. **Monitor token usage**
   - Log authentication attempts
   - Alert on repeated failures
   - Track which services are calling your API

2. **Plan for token expiration**
   - Default is 60-90 minutes
   - Implement token refresh logic in clients
   - Don't cache tokens beyond their expiration

3. **Have a secret rotation plan**
   - Document the process
   - Test rotation in non-production first
   - Keep backup secret active during rotation

## 🐛 Troubleshooting

### "The audience '(null)' is invalid"

**Cause**: The `Audience` property is missing or doesn't match the token's `aud` claim.

**Solution**:
1. Add `"Audience": "YOUR-API-CLIENT-ID"` to `appsettings.json`
2. Ensure it matches the `aud` claim in your token

### "Bearer error=invalid_token"

**Causes & Solutions**:

1. **Token expired**: Request a new token
2. **Wrong audience**: Check `scope` parameter in token request matches your API
3. **Wrong tenant**: Verify tenant ID in token endpoint URL
4. **Invalid signature**: Check token was issued by Microsoft Entra ID

### "403 Forbidden" even with valid token

**Cause**: Token doesn't contain required role.

**Solution**:
1. Verify admin consent was granted in Azure Portal
2. Check token at jwt.ms - look for `roles` claim
3. Ensure app role is defined with "Applications" member type (not "Users/Groups")
4. Request a new token after granting consent

### "IDX10214: Audience validation failed"

**Cause**: The `aud` claim in token doesn't match configured `Audience`.

**Solution**:
1. Check your token at jwt.ms - note the `aud` value
2. Update `appsettings.json` to match: `"Audience": "the-aud-value"`
3. Or update your token request `scope` parameter to match your API

### Roles not appearing in token

**Checklist**:
- [ ] App role defined in API app registration
- [ ] App role "Allowed member types" is set to "Applications"
- [ ] Client app has API permission added
- [ ] Admin consent granted (green checkmark in Azure Portal)
- [ ] Requested new token after granting consent
- [ ] Scope in token request is `YOUR-API-CLIENT-ID/.default`

## 📚 Additional Resources

- [Microsoft Identity Platform Documentation](https://docs.microsoft.com/en-us/azure/active-directory/develop/)
- [OAuth 2.0 Client Credentials Flow](https://docs.microsoft.com/en-us/azure/active-directory/develop/v2-oauth2-client-creds-grant-flow)
- [Microsoft Identity Web Library](https://github.com/AzureAD/microsoft-identity-web)
- [JWT Token Decoder](https://jwt.ms)
- [Azure SDK for .NET](https://github.com/Azure/azure-sdk-for-net)

## 🔒 Security Considerations

⚠️ **Important Security Notes:**

- Never expose client secrets in logs or error messages
- Always use HTTPS in production
- Validate all tokens - never trust without verification
- Implement rate limiting to prevent abuse
- Use Azure Key Vault for production secrets
- Enable audit logging for all authentication events
- Regularly review and rotate credentials
- Monitor for suspicious access patterns

---

**Questions?** Contact your team lead or review the Microsoft Identity Platform documentation.

**Found an issue?** Update this README to help the next developer!

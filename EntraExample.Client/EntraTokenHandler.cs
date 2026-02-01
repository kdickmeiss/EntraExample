// using System.Net.Http.Headers;
// using System.Text.Json.Serialization;
//
// namespace EntraExample.Client;
//
// internal class EntraTokenHandler(IConfiguration configuration) : DelegatingHandler
// {
//     private string? _cachedToken;
//     private DateTime _tokenExpiry = DateTime.MinValue;
//
//     protected override async Task<HttpResponseMessage> SendAsync(
//         HttpRequestMessage request,
//         CancellationToken cancellationToken)
//     {
//         var token = await GetAccessTokenAsync(cancellationToken);
//         request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
//
//         return await base.SendAsync(request, cancellationToken);
//     }
//
//     private async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken)
//     {
//         // Return cached token if still valid
//         if (_cachedToken != null && _tokenExpiry > DateTime.UtcNow.AddMinutes(5))
//         {
//             return _cachedToken;
//         }
//
//         var tenantId = configuration["EntraClient:TenantId"];
//         var clientId = configuration["EntraClient:ClientId"];
//         var clientSecret = configuration["EntraClient:ClientSecret"];
//         var scope = configuration["EntraClient:Scope"];
//
//         using var httpClient = new HttpClient();
//         var tokenEndpoint = $"https://login.microsoftonline.com/{tenantId}/oauth2/v2.0/token";
//
//         var content = new FormUrlEncodedContent([
//             new KeyValuePair<string, string>("client_id", clientId!),
//             new KeyValuePair<string, string>("scope", scope!),
//             new KeyValuePair<string, string>("client_secret", clientSecret!),
//             new KeyValuePair<string, string>("grant_type", "client_credentials")
//         ]);
//
//         var response = await httpClient.PostAsync(tokenEndpoint, content, cancellationToken);
//         response.EnsureSuccessStatusCode();
//
//         var tokenResponse = await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken);
//
//         _cachedToken = tokenResponse!.AccessToken;
//         _tokenExpiry = DateTime.UtcNow.AddSeconds(tokenResponse.ExpiresIn);
//
//         return _cachedToken;
//     }
//
//     private class TokenResponse
//     {
//         [JsonPropertyName("access_token")]
//         public string AccessToken { get; init; } = string.Empty;
//
//         [JsonPropertyName("expires_in")]
//         public int ExpiresIn { get; init; }
//     }
// }

using System.Net.Http.Headers;
using System.Text.Json.Serialization;
using Microsoft.Identity.Client;

namespace EntraExample.Client;

internal class EntraTokenHandler(IConfiguration configuration) : DelegatingHandler
{
    private string? _cachedToken;
    private DateTime _tokenExpiry = DateTime.MinValue;

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var token = await GetAccessTokenAsync(cancellationToken);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return await base.SendAsync(request, cancellationToken);
    }

    private async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken)
    {
        
        // DONT DO THIS IN PRODUCTION: Return cached token if still valid
        if (_cachedToken != null && _tokenExpiry > DateTime.UtcNow.AddMinutes(5))
        {
            return _cachedToken;
        }

        var tenantId = configuration["EntraClient:TenantId"];
        var clientId = configuration["EntraClient:ClientId"];
        var scope = configuration["EntraClient:Scope"];

        // Device code flow (delegated)
        var app = PublicClientApplicationBuilder
            .Create(clientId)
            .WithTenantId(tenantId)
            .WithDefaultRedirectUri()
            .Build();
        
        // For this no returl url needs to be configued in the app registration
        // CHECK THE CONSOLE OUTPUT FOR THE CODE TO ENTER
        var result = await app.AcquireTokenWithDeviceCode(
            [scope],
            deviceCodeResult =>
            {
                Console.WriteLine(deviceCodeResult.Message);
                return Task.CompletedTask;
            }).ExecuteAsync(cancellationToken);
        
        // Microsoft hates mac uses
        // for this http://localhost needs to be added as a redirect url in the app registration
        // var result = await app.AcquireTokenInteractive([scope])
        //     .WithPrompt(Prompt.SelectAccount)
        //     .ExecuteAsync(cancellationToken);

        _cachedToken = result.AccessToken;
        _tokenExpiry = result.ExpiresOn.DateTime;
        return _cachedToken;
    }

    private class TokenResponse
    {
        [JsonPropertyName("access_token")]
        public string AccessToken { get; init; } = string.Empty;

        [JsonPropertyName("expires_in")]
        public int ExpiresIn { get; init; }
    }
}
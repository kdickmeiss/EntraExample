using EntraExample.Api;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Identity.Web;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    // naming is an example
    // AddMicrosoftIdentityWebApi is especially for entra scenarios
    // To make our lives easier.
    .AddMicrosoftIdentityWebApi(builder.Configuration.GetSection("AzureAd"));
builder.Services.AddAuthorization();

// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();

var summaries = new[]
{
    "Freezing", "Bracing", "Chilly", "Cool", "Mild", "Warm", "Balmy", "Hot", "Sweltering", "Scorching"
};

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
    //.RequireAuthorization()
    .RequireAuthorization(policy => policy.RequireScope("Weather.Read.All"));

app.MapGet("/weatherforecastrole", () =>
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
    .WithName("GetWeatherForecastRole")
    // We need this later on :D
    // In azure it is so configured that the backend appreg has a role named Maintenance
    // Right now only my user has the role 'Maintenance' so all the other users cannot call this request
    
    // User authentication flow:
    // 1. User logs in via the client app (SPA/mobile/desktop)
    // 2. Client requests a token for a specific backend API using the API's scope
    //    (e.g., "api://backend-id/access_as_user")
    // 3. Entra ID validates the user and checks which roles the user has 
    //    assigned for that specific API
    // 4. Token is issued with:
    //    - 'aud' claim: The target API's ID
    //    - 'scp' claim: The requested scope (proves app has permission to call API)
    //    - 'roles' claim: The user's roles for that specific API (if any)
    // 5. Backend API validates the token and enforces authorization based on roles
    .RequireAuthorization(policy => policy.RequireRole("Maintenance"));

app.Run();

namespace EntraExample.Api
{
    record WeatherForecast(DateOnly Date, int TemperatureC, string? Summary)
    {
        public int TemperatureF => 32 + (int)(TemperatureC / 0.5556);
    }
}
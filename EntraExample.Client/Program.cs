using EntraExample.Client;

var builder = Host.CreateApplicationBuilder(args);

builder.Configuration.AddJsonFile(
    "appsettings.Development.json",
    optional: true,
    reloadOnChange: true);

// Register the delegating handler
builder.Services.AddTransient<EntraTokenHandler>();

// Configure HttpClient with base address and handler
builder.Services.AddHttpClient<WeatherClient>(client =>
    {
        // Normally you would get this from configuration
        client.BaseAddress = new Uri("https://localhost:7169");
    })
    .AddHttpMessageHandler<EntraTokenHandler>();

var app = builder.Build();

var client = app.Services.GetRequiredService<WeatherClient>();
var forecast = await client.GetWeatherAsync();

foreach (var day in forecast)
{
    Console.WriteLine($"{day.Date}: {day.TemperatureC}°C - {day.Summary}");
}
namespace EntraExample.Client;

internal class WeatherClient(HttpClient httpClient)
{
    public async Task<WeatherForecast[]> GetWeatherAsync()
    {
        var response = await httpClient.GetAsync("/weatherforecast");
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<WeatherForecast[]>()
               ?? Array.Empty<WeatherForecast>();
    }
}

public record WeatherForecast(DateOnly Date, int TemperatureC, string? Summary);
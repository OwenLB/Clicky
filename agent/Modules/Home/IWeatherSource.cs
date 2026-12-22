using System.Globalization;
using System.Text.Json;
using Clicky.Agent.Contracts;
using Clicky.Agent.Setup;

namespace Clicky.Agent.Modules.Home;

public interface IWeatherSource
{
    string Name { get; }
    Task<Weather?> LoadAsync(CancellationToken ct);
}

public sealed class DemoWeatherSource : IWeatherSource
{
    public string Name => "démo";
    public Task<Weather?> LoadAsync(CancellationToken ct) =>
        Task.FromResult<Weather?>(new Weather(6, WeatherIcon.Cloud, 3, 9, L.T("pluie vers 18 h", "rain around 6 pm")));
}

/// <summary>Météo de ta ville par Open-Meteo (sans clé, attribution CC BY 4.0). Pas de ville choisie : la position du PC.</summary>
public sealed class OpenMeteoWeatherSource(HttpClient http, UserSettings settings, IPcPosition position, TimeProvider? clock = null) : IWeatherSource
{
    private static string Url(City city) =>
        $"https://api.open-meteo.com/v1/forecast?latitude={CitySearch.Number(city.Latitude)}&longitude={CitySearch.Number(city.Longitude)}" +
        "&current=temperature_2m,weather_code&daily=temperature_2m_max,temperature_2m_min" +
        "&hourly=precipitation_probability&timezone=auto&forecast_days=2";

    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    public string Name => "Open-Meteo";

    public async Task<Weather?> LoadAsync(CancellationToken ct)
    {
        if ((settings.City ?? await position.FindAsync(ct)) is not { } city) return null;
        await using var stream = await http.GetStreamAsync(Url(city), ct);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        return OpenMeteoParser.Parse(doc.RootElement, _clock.GetLocalNow().DateTime) is { } w ? w with { Place = city.Name.Length > 0 ? city.Name : null } : null;
    }
}

public static class OpenMeteoParser
{
    /// <summary>Probabilité de précipitations à partir de laquelle on annonce « pluie vers … h ».</summary>
    public const int RainThreshold = 50;

    public static Weather? Parse(JsonElement root, DateTime localNow)
    {
        if (!root.TryGetProperty("current", out var current)) return null;
        var temp = (int)Math.Round(current.GetProperty("temperature_2m").GetDouble());
        var icon = IconFor(current.GetProperty("weather_code").GetInt32());

        var daily = root.GetProperty("daily");
        var max = (int)Math.Round(daily.GetProperty("temperature_2m_max")[0].GetDouble());
        var min = (int)Math.Round(daily.GetProperty("temperature_2m_min")[0].GetDouble());

        return new Weather(temp, icon, min, max, icon is WeatherIcon.Rain or WeatherIcon.Storm ? null : RainNote(root, localNow));
    }

    /// <summary>« pluie vers 18 h » : la première heure à venir (dans les 12 h) où la pluie est probable.</summary>
    private static string? RainNote(JsonElement root, DateTime localNow)
    {
        if (!root.TryGetProperty("hourly", out var hourly)) return null;
        var times = hourly.GetProperty("time");
        var probs = hourly.GetProperty("precipitation_probability");
        for (var i = 0; i < times.GetArrayLength(); i++)
        {
            if (!DateTime.TryParse(times[i].GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var t)) continue;
            if (t <= localNow || t > localNow.AddHours(12)) continue;
            if (probs[i].ValueKind == JsonValueKind.Number && probs[i].GetInt32() >= RainThreshold)
                return L.T($"pluie vers {t.Hour} h", $"rain around {(t.Hour + 11) % 12 + 1} {(t.Hour < 12 ? "am" : "pm")}");
        }
        return null;
    }

    /// <summary>Codes météo WMO utilisés par Open-Meteo.</summary>
    public static WeatherIcon IconFor(int code) => code switch
    {
        0 => WeatherIcon.Clear,
        1 or 2 => WeatherIcon.Partly,
        3 => WeatherIcon.Cloud,
        45 or 48 => WeatherIcon.Fog,
        >= 51 and <= 67 or >= 80 and <= 82 => WeatherIcon.Rain,
        >= 71 and <= 77 or 85 or 86 => WeatherIcon.Snow,
        >= 95 => WeatherIcon.Storm,
        _ => WeatherIcon.Cloud,
    };

    public static string Label(WeatherIcon icon) => icon switch
    {
        WeatherIcon.Clear => L.T("Dégagé", "Clear"),
        WeatherIcon.Partly => L.T("Éclaircies", "Partly cloudy"),
        WeatherIcon.Cloud => L.T("Nuageux", "Cloudy"),
        WeatherIcon.Rain => L.T("Pluie", "Rain"),
        WeatherIcon.Snow => L.T("Neige", "Snow"),
        WeatherIcon.Storm => L.T("Orage", "Storm"),
        WeatherIcon.Fog => L.T("Brouillard", "Fog"),
        _ => "",
    };
}

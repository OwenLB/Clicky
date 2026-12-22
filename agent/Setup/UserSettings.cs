using System.Globalization;
using System.Text.Json;

namespace Clicky.Agent.Setup;

public sealed record City(string Name, double Latitude, double Longitude);

/// <summary>Ce qui se règle depuis la page du PC : la langue (vide : celle de Windows) et la ville de la météo.</summary>
public sealed record UserSettings(string? Lang = null, City? City = null)
{
    public static string PathIn(string dataDir) => Path.Combine(dataDir, "reglages.json");

    /// <summary>Fichier absent ou abîmé : réglages d'origine, l'agent démarre quand même.</summary>
    public static UserSettings Load(string dataDir)
    {
        try { return JsonSerializer.Deserialize<UserSettings>(File.ReadAllText(PathIn(dataDir))) ?? new(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return new(); }
    }

    public void Save(string dataDir)
    {
        Directory.CreateDirectory(dataDir);
        File.WriteAllText(PathIn(dataDir), JsonSerializer.Serialize(this));
    }
}

/// <summary>Trouve une ville par son nom (Open-Meteo, sans clé).</summary>
public static class CitySearch
{
    public static async Task<City?> FindAsync(HttpClient http, string name, CancellationToken ct)
    {
        await using var stream = await http.GetStreamAsync(
            $"https://geocoding-api.open-meteo.com/v1/search?count=1&language={L.Code}&name={Uri.EscapeDataString(name)}", ct);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        return Parse(doc.RootElement);
    }

    public static City? Parse(JsonElement root) =>
        root.TryGetProperty("results", out var list) && list.ValueKind == JsonValueKind.Array && list.GetArrayLength() > 0
            ? new City(list[0].GetProperty("name").GetString() ?? "?", list[0].GetProperty("latitude").GetDouble(), list[0].GetProperty("longitude").GetDouble())
            : null;

    public static string Number(double v) => v.ToString("0.####", CultureInfo.InvariantCulture);
}

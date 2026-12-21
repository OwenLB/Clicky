using System.Text.Json;

namespace Clicky.Agent.Modules.Dev;

/// <summary>Lecture tolérante du JSON des hooks et de la barre de statut : un champ absent ou d'un autre type vaut null.</summary>
public static class Json
{
    public static JsonElement? Get(this JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind != JsonValueKind.Null ? v : null;

    public static JsonElement? Get(this JsonElement? e, string name) => e is { } v ? v.Get(name) : null;

    public static string? Str(this JsonElement? e) => e is { ValueKind: JsonValueKind.String } v ? v.GetString() : null;

    public static double? Num(this JsonElement? e) =>
        e is { ValueKind: JsonValueKind.Number } v && v.TryGetDouble(out var d) ? d : null;

    public static string ProjectName(string? cwd)
    {
        var last = (cwd ?? "").Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries).LastOrDefault();
        return last ?? "?";
    }

    public static string Cut(string s, int max) => s.Length <= max ? s : s[..(max - 1)] + "…";
}

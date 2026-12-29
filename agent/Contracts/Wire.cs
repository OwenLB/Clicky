using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Clicky.Agent.Contracts;

/// <summary>Un message du protocole : <c>{ "t": …, "d": … }</c>. <c>D</c> est null quand le cahier le prévoit.</summary>
public sealed record Envelope(string T, object? D)
{
    /// <summary>Numéro d'ordre donné par l'état (jamais envoyé) : un message plus ancien que le dernier vu de son type est périmé.</summary>
    public long Seq { get; init; }

    /// <summary>Message dont le contenu est l'objet donné ; le type <c>t</c> se déduit de son type C#.</summary>
    public static Envelope Of<TPayload>(TPayload payload) where TPayload : notnull =>
        new(Wire.TypeOf(typeof(TPayload)), payload);

    /// <summary>Message « rien à afficher » (<c>d: null</c>) : <c>media</c>, <c>game</c>, <c>discord</c>, <c>perm</c>, <c>ask</c>.</summary>
    public static Envelope Empty(string t) => new(t, null);
}

public static class Wire
{
    // Correspondance type de message ↔ type C#. Un message inconnu est ignoré par l'appelant.
    private static readonly Dictionary<string, Type> ByName = new()
    {
        ["snapshot"] = typeof(Snapshot),
        ["time"] = typeof(Time),
        ["view"] = typeof(View),
        ["keys"] = typeof(Keys),
        ["mascot"] = typeof(Mascot),
        ["power"] = typeof(Power),
        ["home"] = typeof(Home),
        ["focus"] = typeof(Focus),
        ["hw"] = typeof(Hw),
        ["media"] = typeof(Media),
        ["cover"] = typeof(Cover),
        ["game"] = typeof(Game),
        ["discord"] = typeof(Discord),
        ["sounds"] = typeof(Sounds),
        ["dev"] = typeof(Dev),
        ["perm"] = typeof(Perm),
        ["ask"] = typeof(Ask),
        ["err"] = typeof(Err),
        ["hello"] = typeof(Hello),
        ["key"] = typeof(Key),
        ["enc"] = typeof(Enc),
        ["click"] = typeof(Click),
        ["perm.answer"] = typeof(PermAnswer),
        ["ask.answer"] = typeof(AskAnswer),
        ["media.seek"] = typeof(MediaSeek),
        ["media.source"] = typeof(MediaPick),
        ["wake"] = typeof(Wake),
        ["goto"] = typeof(Goto),
        ["ping"] = typeof(Ping),
        ["pong"] = typeof(Pong),
    };

    private static readonly Dictionary<Type, string> ByType = ByName.ToDictionary(p => p.Value, p => p.Key);

    public static IReadOnlyCollection<string> KnownTypes => ByName.Keys;

    internal static string TypeOf(Type t) =>
        ByType.TryGetValue(t, out var name) ? name : throw new ArgumentException($"Type sans message : {t.Name}");

    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    public static string Serialize(Envelope e) =>
        new JsonObject
        {
            ["t"] = e.T,
            ["d"] = e.D is null ? null : JsonSerializer.SerializeToNode(e.D, e.D.GetType(), Options),
        }.ToJsonString(Options);

    public static string Serialize<TPayload>(TPayload payload) where TPayload : notnull =>
        Serialize(Envelope.Of(payload));

    public static bool TryParse(string line, out Envelope? envelope, out string? error)
    {
        envelope = null;
        error = null;
        try
        {
            if (JsonNode.Parse(line) is not JsonObject root || root["t"]?.GetValue<string>() is not { } t)
            {
                error = "enveloppe invalide";
                return false;
            }
            if (!ByName.TryGetValue(t, out var type))
            {
                error = $"type inconnu : {t}";
                return false;
            }
            var d = root["d"];
            envelope = new Envelope(t, d is null ? null : d.Deserialize(type, Options));
            return true;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
        {
            error = ex.Message;
            return false;
        }
    }
}

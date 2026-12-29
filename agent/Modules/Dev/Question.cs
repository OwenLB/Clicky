using System.Text.Json;
using System.Text.Json.Nodes;
using Clicky.Agent.Contracts;

namespace Clicky.Agent.Modules.Dev;

/// <summary>
/// Les questions posées par Claude en un seul appel de l'outil AskUserQuestion (une à quatre), et les réponses déjà données.
/// Claude Code attend en retour l'entrée de l'outil telle quelle, avec un objet <c>answers</c> : question → option choisie.
/// </summary>
public sealed class Question
{
    public const string ToolName = "AskUserQuestion";
    private const int Keys = 4;

    private sealed record Item(string Text, string? Header, IReadOnlyList<AskOption> Options, bool Multi);

    private readonly JsonElement _input;
    private readonly IReadOnlyList<Item> _items;
    private readonly JsonObject _answers = [];
    private int _index;

    private Question(JsonElement input, IReadOnlyList<Item> items) => (_input, _items) = (input, items);

    /// <summary>Null si la demande n'a pas la forme attendue : elle reste alors dans le terminal.</summary>
    public static Question? Read(JsonElement? toolInput)
    {
        if (toolInput is not { } input || input.Get("questions") is not { ValueKind: JsonValueKind.Array } list) return null;
        var items = new List<Item>();
        foreach (JsonElement? q in list.EnumerateArray())
        {
            if (q.Get("question").Str() is not { Length: > 0 } text || q.Get("options") is not { ValueKind: JsonValueKind.Array } raw) return null;
            var options = new List<AskOption>();
            foreach (JsonElement? o in raw.EnumerateArray())
            {
                if (o.Get("label").Str() is not { Length: > 0 } label) return null;
                options.Add(new AskOption(label, o.Get("description").Str()));
            }
            if (options.Count == 0) return null;
            items.Add(new Item(text, q.Get("header").Str(), options, q.Get("multiSelect") is { ValueKind: JsonValueKind.True }));
        }
        return items.Count == 0 ? null : new Question(input, items);
    }

    /// <summary>Quatre touches, une seule option par question : au-delà, il faut le terminal.</summary>
    public bool Answerable => _items.All(i => !i.Multi && i.Options.Count <= Keys);

    /// <summary>Avec quatre options, toutes les touches sont prises ; la question reste de toute façon ouverte dans le terminal.</summary>
    public bool CanDismiss => !Answerable || Current.Options.Count < Keys;

    private Item Current => _items[_index];

    /// <summary>Note l'option choisie (1 à 4) et passe à la question suivante. Rend vrai après la dernière.</summary>
    public bool Pick(int n)
    {
        _answers[Current.Text] = Current.Options[n - 1].Label;
        if (_index + 1 == _items.Count) return true;
        _index++;
        return false;
    }

    public bool Has(int n) => Answerable && n >= 1 && n <= Current.Options.Count;

    /// <summary>L'entrée de l'outil, complétée des réponses.</summary>
    public JsonObject Answered()
    {
        var o = JsonObject.Create(_input.Clone())!;
        o["answers"] = _answers.DeepClone();
        return o;
    }

    /// <summary>L'identifiant change à chaque question : un appui parti pour la précédente ne répond pas à la suivante.</summary>
    public string CardId(string id) => $"{id}.{_index}";

    public Ask Card(string id, string project, long expires, int queued) => new(
        CardId(id), project, Current.Text, Current.Options, _index, _items.Count, expires, queued,
        Current.Header, Answerable ? null : true);

    public string KeyLabel(int n) =>
        Has(n) ? Json.Cut(Current.Options[n - 1].Label.Replace(" (Recommended)", ""), 14) : n == Keys && CanDismiss ? "↗ Terminal" : "—";
}

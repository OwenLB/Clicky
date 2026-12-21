using System.Text.RegularExpressions;
using Clicky.Agent.Contracts;

namespace Clicky.Agent.Modules.Dev;

/// <summary>
/// Niveau de risque d'une demande. C'est une aide à la lecture, jamais une validation automatique.
/// Tout ce qui n'est pas reconnu est classé élevé, et aucune phrase rassurante n'est alors affichée.
/// </summary>
public static partial class RiskClassifier
{
    public sealed record Assessment(Risk Risk, IReadOnlyList<string> Impact);

    public static Assessment Assess(string tool, string? command) => tool switch
    {
        "Read" or "Glob" or "Grep" => new(Risk.Low, ["Lecture seule"]),
        "Edit" or "Write" or "MultiEdit" or "NotebookEdit" => new(Risk.Mid, ["Modifie un fichier"]),
        "WebFetch" or "WebSearch" => new(Risk.High, ["Accède au réseau"]),
        "Bash" or "PowerShell" => Shell(command ?? ""),
        _ => new(Risk.High, ["Outil non reconnu"]),
    };

    private static Assessment Shell(string command)
    {
        // Substitution de commande : impossible de savoir ce qui sera exécuté.
        // <(…) et >(…) en bash ; en PowerShell, de simples parenthèses suffisent (hors texte entre guillemets).
        if (command.Contains("$(") || command.Contains('`') || command.Contains("<(") || command.Contains(">(")
            || Quoted().Replace(command, "").Contains('('))
            return new(Risk.High, ["Contient une commande imbriquée"]);

        var risk = Risk.Low;
        var impact = new List<string>();
        void Raise(Risk r, string why)
        {
            if (r > risk) risk = r;
            if (!impact.Contains(why)) impact.Add(why);
        }

        var segments = Separators().Split(command).Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
        if (segments.Count == 0) return new(Risk.High, ["Commande vide ou illisible"]);

        foreach (var s in segments)
        {
            if (Deletes().IsMatch(s)) Raise(Risk.High, "Peut supprimer des fichiers");
            else if (Network().IsMatch(s)) Raise(Risk.High, "Accède au réseau");
            else if (Installs().IsMatch(s)) Raise(Risk.Mid, "Installe des paquets (réseau)");
            else if (Writes().IsMatch(s)) Raise(Risk.Mid, "Modifie des fichiers ou le dépôt");
            else if (ReadOnly().IsMatch(s)) Raise(Risk.Low, "Lecture seule");
            else if (BuildOrTest().IsMatch(s)) Raise(Risk.Low, "Build ou tests du projet");
            else Raise(Risk.High, "Commande non reconnue");
        }
        if (command.Contains('>')) Raise(Risk.Mid, "Écrit dans un fichier");
        return new(risk, impact);
    }

    [GeneratedRegex(@"'[^']*'|""[^""]*""")]
    private static partial Regex Quoted();

    [GeneratedRegex(@"&&|\|\||[;|&\r\n]")]
    private static partial Regex Separators();

    [GeneratedRegex(@"^(rm|rmdir|rd|del|erase|Remove-Item|ri|shred|format)\b|^git\s+(clean|reset|checkout|restore)\b|\s--delete\b", RegexOptions.IgnoreCase)]
    private static partial Regex Deletes();

    [GeneratedRegex(@"^(curl|wget|ssh|scp|ftp|Invoke-WebRequest|Invoke-RestMethod|iwr|irm)\b|^git\s+(push|pull|fetch|clone)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Network();

    [GeneratedRegex(@"^(npm\s+(install|i|ci|add)|pnpm\s+(install|add)|yarn\s+add|pip\s+install|dotnet\s+(add|restore|tool)|winget\s+install)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Installs();

    [GeneratedRegex(@"^(mkdir|cp|mv|copy|move|touch|New-Item|Set-Content|Copy-Item|Move-Item)\b|^git\s+(add|commit|merge|rebase|stash)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Writes();

    [GeneratedRegex(@"^(ls|dir|cat|type|pwd|echo|head|tail|wc|rg|grep|cd|Get-ChildItem|Get-Content|Get-Location)\b(?!.*\s--?output)|^git\s+(status|diff|log|show)\b(?!.*--output)", RegexOptions.IgnoreCase)]
    private static partial Regex ReadOnly();

    [GeneratedRegex(@"^(dotnet\s+(build|test)|npm\s+(test|run\s+(build|test|typecheck))|npx\s+(vitest|tsc|vue-tsc)|vitest|tsc)(\s|$)", RegexOptions.IgnoreCase)]
    private static partial Regex BuildOrTest();
}

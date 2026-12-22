using Clicky.Agent.Contracts;

namespace Clicky.Agent.Modules.Hardware;

/// <summary>
/// Alerte quand un composant approche la température à laquelle il réduit ses fréquences
/// (Ryzen 7000 : 95 °C ; Radeon RX 7000 : 110 °C au point chaud). Il faut 5 mesures de suite au-dessus,
/// et redescendre de 3° pour que l'alerte tombe : un pic isolé ne fait rien clignoter.
/// </summary>
public sealed class ThermalWatch
{
    private const int Samples = 5, Margin = 3;

    private readonly Dictionary<string, int> _over = [];
    private readonly HashSet<string> _alerting = [];

    /// <summary>Seuil d'alerte par sonde, en °C.</summary>
    public static int Limit(string name) => name switch
    {
        "CPU" => 92,
        "GPU" => 95,
        "GPU point chaud" => 105,
        "Mémoire GPU" => 100,
        "SSD" => 75,
        _ => 90,
    };

    // Les noms français servent d'identifiants (seuils, enregistrement) : on ne traduit qu'à l'affichage.
    private static string English(string name) => name switch
    {
        "GPU point chaud" => "GPU hot spot", "Mémoire GPU" => "GPU memory", "Carte mère" => "Motherboard", _ => name,
    };

    public Hw Check(Hw hw)
    {
        if (hw.Temps is null) return hw;
        string? alert = null;
        foreach (var t in hw.Temps)
        {
            var limit = Limit(t.Name);
            if (t.C is not { } c || c < limit - Margin)
            {
                _over.Remove(t.Name);
                _alerting.Remove(t.Name);
                continue;
            }
            if (c >= limit)
            {
                if ((_over[t.Name] = _over.GetValueOrDefault(t.Name) + 1) >= Samples) _alerting.Add(t.Name);
            }
            else _over.Remove(t.Name);
            if (alert is null && _alerting.Contains(t.Name)) alert = L.T($"{t.Name} à {c}° : risque de bridage", $"{English(t.Name)} at {c}°: may throttle");
        }
        return hw with { Alert = alert, Temps = hw.Temps.Select(t => t with { Limit = Limit(t.Name) }).ToList() };
    }
}

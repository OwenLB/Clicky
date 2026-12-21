using System.Security.Cryptography;
using System.Text;

namespace Clicky.Agent.Security;

/// <summary>
/// Le jeton partagé BUDDY_TOKEN (variable d'environnement utilisateur), exigé des hooks Claude Code
/// (en-tête X-Buddy-Token) et du simulateur TCP. Sans jeton configuré, tout est refusé.
/// </summary>
public sealed class BuddyToken(string? value)
{
    public const string EnvironmentVariable = "BUDDY_TOKEN";
    public const string HeaderName = "X-Buddy-Token";
    public const int MinLength = 16;

    public static BuddyToken FromEnvironment() => new(Environment.GetEnvironmentVariable(EnvironmentVariable));

    public bool IsConfigured => value is { Length: >= MinLength };

    public bool Matches(string? candidate) =>
        IsConfigured && candidate is not null && SecretsEqual(value!, candidate);

    /// <summary>Comparaison en temps constant, pour ne rien laisser deviner par la durée de la réponse.</summary>
    public static bool SecretsEqual(string a, string b)
    {
        var ha = SHA256.HashData(Encoding.UTF8.GetBytes(a));
        var hb = SHA256.HashData(Encoding.UTF8.GetBytes(b));
        return CryptographicOperations.FixedTimeEquals(ha, hb);
    }
}

using System.Security.Cryptography;
using Clicky.Agent.Security;

namespace Clicky.Agent.Pairing;

/// <summary>Un appairage en cours : le jeton du QR code et le code à 6 chiffres, valables ensemble une seule fois.</summary>
public sealed record PairingOffer(string Otp, string Code, DateTimeOffset ExpiresAt);

/// <summary>
/// Appairage d'un téléphone : l'agent affiche un QR code (jeton à usage unique) et un code à 6 chiffres de secours ;
/// le téléphone les échange contre un jeton de session. Une offre vaut 2 minutes et une seule utilisation ;
/// 5 échecs bloquent l'appairage pendant 5 minutes.
/// </summary>
public sealed class PairingService(SessionTokenStore sessions, TimeProvider? clock = null)
{
    public static readonly TimeSpan OfferLifetime = TimeSpan.FromMinutes(2);
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(5);
    public const int MaxFailures = 5;

    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly object _gate = new();
    private PairingOffer? _offer;
    private int _failures;
    private DateTimeOffset _lockedUntil;

    public bool IsLocked
    {
        get { lock (_gate) return _clock.GetUtcNow() < _lockedUntil; }
    }

    /// <summary>Ouvre une nouvelle offre (remplace la précédente).</summary>
    public PairingOffer Begin()
    {
        var offer = new PairingOffer(
            Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant(),
            RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6"),
            _clock.GetUtcNow() + OfferLifetime);
        lock (_gate) _offer = offer;
        return offer;
    }

    /// <summary>Échange le jeton du QR code ou le code à 6 chiffres contre un jeton de session. Null si refusé.</summary>
    public string? Redeem(string? secret, string deviceLabel)
    {
        lock (_gate)
        {
            var now = _clock.GetUtcNow();
            if (now < _lockedUntil) return null;

            var offer = _offer;
            var ok = offer is not null
                && now < offer.ExpiresAt
                && !string.IsNullOrEmpty(secret)
                && (BuddyToken.SecretsEqual(offer.Otp, secret) || BuddyToken.SecretsEqual(offer.Code, secret));

            if (!ok)
            {
                if (++_failures >= MaxFailures)
                {
                    _lockedUntil = now + LockoutDuration;
                    _failures = 0;
                    _offer = null;
                }
                return null;
            }

            _offer = null;
            _failures = 0;
            return sessions.Issue(deviceLabel, now);
        }
    }
}

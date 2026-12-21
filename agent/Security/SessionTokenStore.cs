using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Clicky.Agent.Security;

/// <summary>
/// Les jetons de session des téléphones appairés. Seules les empreintes SHA-256 sont gardées
/// (en mémoire, et dans un fichier si un chemin est donné) : le jeton lui-même n'existe que sur le téléphone.
/// </summary>
public sealed class SessionTokenStore
{
    /// <summary>Un téléphone qui ne s'est pas connecté depuis ce délai doit être réappairé.</summary>
    public static readonly TimeSpan MaxIdle = TimeSpan.FromDays(90);

    private readonly object _gate = new();
    private readonly TimeProvider _clock;
    private CancellationTokenSource _revoked = new();
    private readonly string? _path;
    private readonly Dictionary<string, SessionInfo> _byHash = new();

    public SessionTokenStore(string? path = null, TimeProvider? clock = null)
    {
        _clock = clock ?? TimeProvider.System;
        _path = path;
        if (path is not null && File.Exists(path))
        {
            // Fichier abîmé : on repart sans téléphone appairé plutôt que d'empêcher l'agent de démarrer.
            try
            {
                foreach (var s in JsonSerializer.Deserialize<List<SessionInfo>>(File.ReadAllText(path)) ?? []) _byHash[s.Hash] = s;
            }
            catch (JsonException) { _byHash.Clear(); }
        }
    }

    public sealed record SessionInfo(string Hash, string Label, DateTimeOffset CreatedAt, DateTimeOffset? LastSeen = null);

    /// <summary>Annulé quand tous les téléphones sont oubliés : les liaisons ouvertes se ferment.</summary>
    public CancellationToken Revoked { get { lock (_gate) return _revoked.Token; } }

    public int Count { get { lock (_gate) return _byHash.Count; } }

    /// <summary>Crée un jeton de session et renvoie sa valeur (à donner au téléphone, une seule fois).</summary>
    public string Issue(string label, DateTimeOffset now)
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        lock (_gate)
        {
            _byHash[Hash(token)] = new SessionInfo(Hash(token), label, now);
            Save();
        }
        return token;
    }

    public bool IsValid(string? token)
    {
        if (string.IsNullOrEmpty(token)) return false;
        lock (_gate)
        {
            var hash = Hash(token);
            if (!_byHash.TryGetValue(hash, out var session)) return false;
            var now = _clock.GetUtcNow();
            var seen = session.LastSeen ?? session.CreatedAt;
            if (now - seen > MaxIdle)
            {
                _byHash.Remove(hash);
                Save();
                return false;
            }
            // Une écriture par jour suffit.
            if (now - seen > TimeSpan.FromDays(1))
            {
                _byHash[hash] = session with { LastSeen = now };
                Save();
            }
            return true;
        }
    }

    public void RevokeAll()
    {
        CancellationTokenSource open;
        lock (_gate)
        {
            _byHash.Clear();
            Save();
            (open, _revoked) = (_revoked, new CancellationTokenSource());
        }
        open.Cancel();
    }

    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private void Save()
    {
        if (_path is null) return;
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        // Écrit à côté puis remplacé : une coupure en pleine écriture ne perd pas les téléphones.
        File.WriteAllText(_path + ".tmp", JsonSerializer.Serialize(_byHash.Values.ToList()));
        File.Move(_path + ".tmp", _path, overwrite: true);
    }
}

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
    private readonly object _gate = new();
    private readonly string? _path;
    private readonly Dictionary<string, SessionInfo> _byHash = new();

    public SessionTokenStore(string? path = null)
    {
        _path = path;
        if (path is not null && File.Exists(path))
        {
            var items = JsonSerializer.Deserialize<List<SessionInfo>>(File.ReadAllText(path)) ?? [];
            foreach (var s in items) _byHash[s.Hash] = s;
        }
    }

    public sealed record SessionInfo(string Hash, string Label, DateTimeOffset CreatedAt);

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
        lock (_gate) return _byHash.ContainsKey(Hash(token));
    }

    public void RevokeAll()
    {
        lock (_gate)
        {
            _byHash.Clear();
            Save();
        }
    }

    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private void Save()
    {
        if (_path is null) return;
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        File.WriteAllText(_path, JsonSerializer.Serialize(_byHash.Values.ToList()));
    }
}

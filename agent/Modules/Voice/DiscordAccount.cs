using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Clicky.Agent.Modules.Dev;

namespace Clicky.Agent.Modules.Voice;

/// <summary>Coffre des secrets : le Gestionnaire d'identifiants Windows, jamais le dépôt ni un fichier de réglages.</summary>
public interface ISecretStore
{
    string? Read(string name);
    void Write(string name, string value);
}

public sealed record DiscordApp(string ClientId, string Secret);
public sealed record DiscordToken(string Access, string Refresh);

public static class DiscordSecrets
{
    public const string App = "Clicky:Discord:app";
    public const string Token = "Clicky:Discord:token";

    public static T? Get<T>(this ISecretStore store, string name) where T : class =>
        store.Read(name) is { } json ? JsonSerializer.Deserialize<T>(json) : null;

    public static void Set<T>(this ISecretStore store, string name, T value) => store.Write(name, JsonSerializer.Serialize(value));
}

/// <summary>Échange des jetons OAuth2 avec Discord.</summary>
public interface IDiscordTokens
{
    Task<DiscordToken> ExchangeAsync(DiscordApp app, string code, CancellationToken ct);
    Task<DiscordToken> RefreshAsync(DiscordApp app, string refresh, CancellationToken ct);
}

public sealed class DiscordTokens(HttpClient http) : IDiscordTokens
{
    /// <summary>À déclarer à l'identique dans le portail développeur de Discord (OAuth2 → Redirects).</summary>
    public const string RedirectUri = "http://localhost";

    public Task<DiscordToken> ExchangeAsync(DiscordApp app, string code, CancellationToken ct) =>
        PostAsync(app, new() { ["grant_type"] = "authorization_code", ["code"] = code, ["redirect_uri"] = RedirectUri }, ct);

    public Task<DiscordToken> RefreshAsync(DiscordApp app, string refresh, CancellationToken ct) =>
        PostAsync(app, new() { ["grant_type"] = "refresh_token", ["refresh_token"] = refresh }, ct);

    private async Task<DiscordToken> PostAsync(DiscordApp app, Dictionary<string, string> form, CancellationToken ct)
    {
        form["client_id"] = app.ClientId;
        form["client_secret"] = app.Secret;
        using var response = await http.PostAsync("https://discord.com/api/oauth2/token", new FormUrlEncodedContent(form), ct);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"Discord refuse le jeton ({(int)response.StatusCode}) : vérifie le Client Secret et le redirect {RedirectUri}.");
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        JsonElement? root = doc.RootElement;
        return new DiscordToken(root.Get("access_token").Str()!, root.Get("refresh_token").Str() ?? "");
    }
}

public sealed class WindowsCredentialStore : ISecretStore
{
    private const uint Generic = 1, LocalMachine = 2;

    public string? Read(string name)
    {
        if (!OperatingSystem.IsWindows() || !CredRead(name, Generic, 0, out var pointer)) return null;
        try
        {
            var credential = Marshal.PtrToStructure<Credential>(pointer);
            var bytes = new byte[credential.BlobSize];
            Marshal.Copy(credential.Blob, bytes, 0, bytes.Length);
            return Encoding.UTF8.GetString(bytes);
        }
        finally { CredFree(pointer); }
    }

    public void Write(string name, string value)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Coffre d'identifiants : Windows seulement.");
        var bytes = Encoding.UTF8.GetBytes(value);
        var blob = Marshal.AllocHGlobal(bytes.Length);
        try
        {
            Marshal.Copy(bytes, 0, blob, bytes.Length);
            var credential = new Credential { Type = Generic, TargetName = name, Blob = blob, BlobSize = (uint)bytes.Length, Persist = LocalMachine, UserName = "Clicky" };
            if (!CredWrite(ref credential, 0)) throw new Win32Exception(Marshal.GetLastWin32Error());
        }
        finally { Marshal.FreeHGlobal(blob); }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Credential
    {
        public uint Flags, Type;
        public string TargetName;
        public string? Comment;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
        public uint BlobSize;
        public IntPtr Blob;
        public uint Persist, AttributeCount;
        public IntPtr Attributes;
        public string? TargetAlias;
        public string UserName;
    }

    [DllImport("advapi32.dll", EntryPoint = "CredReadW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredRead(string target, uint type, uint flags, out IntPtr credential);

    [DllImport("advapi32.dll", EntryPoint = "CredWriteW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredWrite(ref Credential credential, uint flags);

    [DllImport("advapi32.dll")]
    private static extern void CredFree(IntPtr buffer);
}

/// <summary><c>dotnet run -- discord-login</c> : range le Client ID et le Client Secret de ton application Discord.</summary>
public static class DiscordLogin
{
    public static int Run(ISecretStore store)
    {
        Console.Write("Client ID de ton application Discord : ");
        var id = Console.ReadLine()?.Trim() ?? "";
        Console.Write("Client Secret (rien ne s'affiche) : ");
        var secret = ReadHidden().Trim();
        Console.WriteLine();
        if (id.Length == 0 || !id.All(char.IsDigit) || secret.Length == 0)
        {
            Console.Error.WriteLine("Le Client ID est un nombre et le Secret ne peut pas être vide : rien n'a été enregistré.");
            return 1;
        }
        store.Set(DiscordSecrets.App, new DiscordApp(id, secret));
        Console.WriteLine("Enregistré dans le Gestionnaire d'identifiants Windows. Relance l'agent, Discord ouvert, et accepte la fenêtre d'autorisation.");
        return 0;
    }

    private static string ReadHidden()
    {
        if (Console.IsInputRedirected) return Console.ReadLine() ?? "";
        var text = new StringBuilder();
        for (var key = Console.ReadKey(true); key.Key != ConsoleKey.Enter; key = Console.ReadKey(true))
        {
            if (key.Key == ConsoleKey.Backspace) { if (text.Length > 0) text.Length--; }
            else if (key.KeyChar != '\0') text.Append(key.KeyChar);
        }
        return text.ToString();
    }
}

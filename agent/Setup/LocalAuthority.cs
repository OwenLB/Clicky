using System.Formats.Asn1;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Clicky.Agent.Modules.Voice;

namespace Clicky.Agent.Setup;

/// <summary>
/// Le certificat HTTPS de Clicky, sans outil à installer. Une autorité propre à ce PC est créée au premier démarrage ;
/// le téléphone lui fait confiance une fois. Elle ne vaut que pour les noms en .local et les adresses privées
/// (contrainte de noms) : même volée, elle ne permet d'imiter aucun site d'Internet. Sa clé reste dans le coffre Windows.
/// Le certificat du serveur, lui, est refait en mémoire à chaque démarrage et à chaque changement d'adresse.
/// </summary>
public sealed class LocalAuthority
{
    public const string SecretName = "Clicky:Certificat";

    private sealed record Stored(string Cert, string Key);

    private readonly X509Certificate2 _root;
    private readonly ECDsa _key;
    private readonly TimeProvider _clock;
    private readonly Func<string?> _address;
    private readonly object _gate = new();
    private (string? Address, DateTimeOffset Until, X509Certificate2 Cert)? _server;

    private LocalAuthority(X509Certificate2 root, ECDsa key, string? hostName, Func<string?> address, TimeProvider clock) =>
        (_root, _key, HostName, _address, _clock) = (root, key, hostName, address, clock);

    /// <summary>Le nom du PC sur le réseau (« bureau.local »), qui ne change pas avec l'adresse. Null s'il est inutilisable.</summary>
    public string? HostName { get; }

    public byte[] Certificate => _root.RawData;
    public string Name => _root.GetNameInfo(X509NameType.SimpleName, false);

    /// <summary>L'empreinte à comparer entre le PC et le téléphone.</summary>
    public string Fingerprint => string.Join(' ', Convert.ToHexString(SHA256.HashData(_root.RawData)).Chunk(4).Select(c => new string(c)));

    public static LocalAuthority Open(ISecretStore store, string machine, Func<string?> address, TimeProvider? clock = null)
    {
        clock ??= TimeProvider.System;
        var host = LocalName(machine);
        if (Read(store, clock) is { } known) return new(known.Root, known.Key, host, address, clock);

        var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var root = Create(machine, key, clock.GetUtcNow());
        store.Set(SecretName, new Stored(Convert.ToBase64String(root.RawData), Convert.ToBase64String(key.ExportPkcs8PrivateKey())));
        return new(root, key, host, address, clock);
    }

    private static (X509Certificate2 Root, ECDsa Key)? Read(ISecretStore store, TimeProvider clock)
    {
        try
        {
            if (store.Get<Stored>(SecretName) is not { } s) return null;
            var root = X509CertificateLoader.LoadCertificate(Convert.FromBase64String(s.Cert));
            if (root.NotAfter.ToUniversalTime() < clock.GetUtcNow().UtcDateTime.AddDays(30)) return null;
            var key = ECDsa.Create();
            key.ImportPkcs8PrivateKey(Convert.FromBase64String(s.Key), out _);
            return (root, key);
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException or System.Text.Json.JsonException) { return null; }
    }

    private static X509Certificate2 Create(string machine, ECDsa key, DateTimeOffset now)
    {
        var name = new X500DistinguishedNameBuilder();
        name.AddCommonName($"Clicky ({machine})");
        var request = new CertificateRequest(name.Build(), key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, true, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        request.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(request.PublicKey, false));
        request.CertificateExtensions.Add(new X509Extension("2.5.29.30", Constraints(), true));
        using var withKey = request.CreateSelfSigned(now.AddDays(-1), now.AddYears(10));
        return X509CertificateLoader.LoadCertificate(withKey.RawData);
    }

    /// <summary>NameConstraints (RFC 5280) : .local et les adresses IPv4 privées, rien d'autre.</summary>
    private static byte[] Constraints()
    {
        var asn = new AsnWriter(AsnEncodingRules.DER);
        using (asn.PushSequence())
        using (asn.PushSequence(new Asn1Tag(TagClass.ContextSpecific, 0)))
        {
            using (asn.PushSequence()) asn.WriteCharacterString(UniversalTagNumber.IA5String, "local", new Asn1Tag(TagClass.ContextSpecific, 2));
            foreach (var range in new byte[][] { [10, 0, 0, 0, 255, 0, 0, 0], [172, 16, 0, 0, 255, 240, 0, 0], [192, 168, 0, 0, 255, 255, 0, 0] })
                using (asn.PushSequence()) asn.WriteOctetString(range, new Asn1Tag(TagClass.ContextSpecific, 7));
        }
        return asn.Encode();
    }

    /// <summary>Le certificat à présenter maintenant.</summary>
    public X509Certificate2 Server()
    {
        lock (_gate)
        {
            var now = _clock.GetUtcNow();
            var address = _address();
            if (_server is { } s && s.Address == address && now < s.Until) return s.Cert;
            var cert = Issue(address, now);
            _server = (address, now.AddDays(180), cert);
            return cert;
        }
    }

    private X509Certificate2 Issue(string? address, DateTimeOffset now)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=Clicky", key, HashAlgorithmName.SHA256);
        var names = new SubjectAlternativeNameBuilder();
        if (HostName is not null) names.AddDnsName(HostName);
        // Une adresse hors contrainte ferait refuser tout le certificat.
        if (IPAddress.TryParse(address, out var ip) && Web.NetworkInfo.IsPrivate(ip)) names.AddIpAddress(ip);
        request.CertificateExtensions.Add(names.Build());
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], false));
        request.CertificateExtensions.Add(X509AuthorityKeyIdentifierExtension.CreateFromCertificate(_root, true, false));

        // iOS refuse un certificat de serveur valable plus de 825 jours.
        using var signed = request.Create(_root.SubjectName, X509SignatureGenerator.CreateForECDsa(_key), now.AddDays(-1), now.AddDays(365), RandomNumberGenerator.GetBytes(16));
        using var withKey = signed.CopyWithPrivateKey(key);
        // Windows (SChannel) veut une clé venue d'un PKCS#12.
        return X509CertificateLoader.LoadPkcs12(withKey.Export(X509ContentType.Pfx), null);
    }

    public static string? LocalName(string machine)
    {
        var name = machine.Split('.')[0].ToLowerInvariant();
        return name.Length is > 0 and <= 63 && name.All(c => char.IsAsciiLetterOrDigit(c) || c == '-') && name[0] != '-' && name[^1] != '-' ? name + ".local" : null;
    }
}

using System.Net;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Clicky.Agent.Modules.Voice;
using Clicky.Agent.Modules.Home;
using Clicky.Agent.Setup;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Clicky.Agent.Tests;

public class LocalAuthorityTests
{
    private sealed class Vault : ISecretStore
    {
        public readonly Dictionary<string, string> Items = [];
        public string? Read(string name) => Items.GetValueOrDefault(name);
        public void Write(string name, string value) => Items[name] = value;
    }

    private static X509ChainStatusFlags Check(LocalAuthority authority, X509Certificate2 server)
    {
        using var chain = new X509Chain();
        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        chain.ChainPolicy.CustomTrustStore.Add(X509CertificateLoader.LoadCertificate(authority.Certificate));
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        chain.Build(server);
        return chain.ChainStatus.Aggregate(X509ChainStatusFlags.NoError, (all, s) => all | s.Status);
    }

    [Fact]
    public void Le_certificat_vaut_pour_le_nom_et_l_adresse_du_pc()
    {
        var authority = LocalAuthority.Open(new Vault(), "Bureau", () => "192.168.1.42");
        var server = authority.Server();

        Assert.Equal(X509ChainStatusFlags.NoError, Check(authority, server));
        Assert.True(server.HasPrivateKey);
        Assert.True(server.MatchesHostname("bureau.local"));
        Assert.True(server.MatchesHostname("192.168.1.42"));
        Assert.False(server.MatchesHostname("example.com"));
        Assert.True(server.NotAfter - server.NotBefore < TimeSpan.FromDays(825)); // limite d'iOS
    }

    [Fact]
    public void L_autorite_est_gardee_et_tient_dans_le_coffre_de_Windows()
    {
        var vault = new Vault();
        var first = LocalAuthority.Open(vault, "Bureau", () => null);
        Assert.Equal(first.Fingerprint, LocalAuthority.Open(vault, "Bureau", () => null).Fingerprint);
        Assert.True(System.Text.Encoding.UTF8.GetByteCount(vault.Items[LocalAuthority.SecretName]) < 2560); // CRED_MAX_CREDENTIAL_BLOB_SIZE

        vault.Items[LocalAuthority.SecretName] = """{"Cert":"abime","Key":""}""";
        Assert.NotEqual(first.Fingerprint, LocalAuthority.Open(vault, "Bureau", () => null).Fingerprint);
    }

    [Fact]
    public void Une_nouvelle_adresse_donne_un_nouveau_certificat_sans_changer_d_autorite()
    {
        var address = "192.168.1.42";
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var authority = LocalAuthority.Open(new Vault(), "Bureau", () => address, clock);
        var before = authority.Server();
        Assert.Same(before, authority.Server());

        address = "10.0.0.7";
        var after = authority.Server();
        Assert.True(after.MatchesHostname("10.0.0.7"));
        Assert.Equal(X509ChainStatusFlags.NoError, Check(authority, after));

        clock.Advance(TimeSpan.FromDays(181));
        Assert.NotSame(after, authority.Server());
    }

    [Fact]
    public void Une_adresse_publique_est_laissee_de_cote() =>
        Assert.False(LocalAuthority.Open(new Vault(), "Bureau", () => "8.8.8.8").Server().MatchesHostname("8.8.8.8"));

    [Theory]
    [InlineData("DESKTOP-4F2", "desktop-4f2.local")]
    [InlineData("pc.maison.lan", "pc.local")]
    [InlineData("PC_Léa", null)]
    [InlineData("", null)]
    public void Nom_du_pc_sur_le_reseau(string machine, string? expected) => Assert.Equal(expected, LocalAuthority.LocalName(machine));
}

public class SetupGateTests
{
    [Fact]
    public void L_installation_du_telephone_se_referme_apres_un_quart_d_heure()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var gate = new SetupGate(clock);
        Assert.False(gate.IsOpen);
        gate.Open();
        clock.Advance(TimeSpan.FromMinutes(14));
        Assert.True(gate.IsOpen);
        clock.Advance(TimeSpan.FromMinutes(2));
        Assert.False(gate.IsOpen);
    }
}

public class UserSettingsTests
{
    [Fact]
    public void Les_reglages_survivent_et_un_fichier_abime_ne_bloque_rien()
    {
        var dir = Directory.CreateTempSubdirectory("clicky").FullName;
        try
        {
            var settings = new UserSettings("en", new City("Lyon", 45.75, 4.85));
            settings.Save(dir);
            Assert.Equal(settings, UserSettings.Load(dir));
            File.WriteAllText(UserSettings.PathIn(dir), "{ oups");
            Assert.Equal(new UserSettings(), UserSettings.Load(dir));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task La_position_du_PC_est_arrondie_gardee_et_reprise()
    {
        var clock = new FakeTimeProvider();
        (double, double)? windows = null;
        var asked = 0;
        var position = new PcPosition(clock, _ => { asked++; return Task.FromResult(windows); });
        Assert.Null(await position.FindAsync(default));
        Assert.True(position.Missing);

        windows = (45.748461, 4.846711);
        var here = new City("", 45.75, 4.85);
        Assert.Equal(here, await position.FindAsync(default));
        Assert.False(position.Missing);
        await position.FindAsync(default);
        Assert.Equal(2, asked);

        clock.Advance(PcPosition.Fresh);
        windows = null;
        Assert.Equal(here, await position.FindAsync(default));
        Assert.Equal(3, asked);
        Assert.False(position.Missing);
    }

    [Theory]
    [InlineData(null, "latitude=45.75&longitude=4.85", null)]
    [InlineData("Brest", "latitude=48.39&longitude=-4.49", "Brest")]
    public async Task La_ville_choisie_passe_avant_la_position(string? chosen, string expected, string? place)
    {
        var web = new FakeWeb("""{"current":{"temperature_2m":9.2,"weather_code":3},"daily":{"temperature_2m_max":[11],"temperature_2m_min":[4]}}""");
        var settings = new UserSettings(null, chosen is null ? null : new City(chosen, 48.39, -4.49));
        var position = new PcPosition(TimeProvider.System, _ => Task.FromResult<(double, double)?>((45.75, 4.85)));
        var weather = await new OpenMeteoWeatherSource(new HttpClient(web), settings, position).LoadAsync(default);
        Assert.Contains(expected, web.Asked);
        Assert.Equal(9, weather!.Now);
        Assert.Equal(place, weather.Place);
    }

    private sealed class FakeWeb(string json) : HttpMessageHandler
    {
        public string Asked = "";
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Asked = request.RequestUri!.ToString();
            return Task.FromResult(new HttpResponseMessage { Content = new StringContent(json) });
        }
    }

    [Fact]
    public void Lit_la_ville_trouvee_ou_rien()
    {
        using var found = JsonDocument.Parse("""{"results":[{"id":1,"name":"Lyon","latitude":45.74846,"longitude":4.84671}]}""");
        Assert.Equal(new City("Lyon", 45.74846, 4.84671), CitySearch.Parse(found.RootElement));
        using var none = JsonDocument.Parse("""{"generationtime_ms":0.5}""");
        Assert.Null(CitySearch.Parse(none.RootElement));
    }
}

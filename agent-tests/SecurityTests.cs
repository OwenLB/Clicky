using Clicky.Agent.Pairing;
using Clicky.Agent.Security;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Clicky.Agent.Tests;

public class BuddyTokenTests
{
    [Fact]
    public void Le_bon_jeton_passe_et_les_autres_non()
    {
        var token = new BuddyToken("0123456789abcdef0123456789abcdef");
        Assert.True(token.Matches("0123456789abcdef0123456789abcdef"));
        Assert.False(token.Matches("0123456789abcdef0123456789abcdeX"));
        Assert.False(token.Matches(""));
        Assert.False(token.Matches(null));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("trop-court")]
    public void Sans_jeton_valide_configure_tout_est_refuse(string? configured)
    {
        var token = new BuddyToken(configured);
        Assert.False(token.IsConfigured);
        Assert.False(token.Matches(configured));
        Assert.False(token.Matches("n'importe quoi"));
    }
}

public class SessionTokenStoreTests
{
    [Fact]
    public void Un_jeton_emis_est_valide_et_seule_son_empreinte_est_gardee()
    {
        var path = Path.Combine(Path.GetTempPath(), $"clicky-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SessionTokenStore(path);
            var token = store.Issue("iPhone", DateTimeOffset.UtcNow);

            Assert.True(store.IsValid(token));
            Assert.False(store.IsValid(token + "x"));
            Assert.DoesNotContain(token, File.ReadAllText(path));

            // Un redémarrage de l'agent garde les téléphones appairés.
            Assert.True(new SessionTokenStore(path).IsValid(token));

            var open = store.Revoked;
            store.RevokeAll();
            Assert.False(store.IsValid(token));
            Assert.True(open.IsCancellationRequested); // les liaisons ouvertes se ferment
            Assert.False(store.Revoked.IsCancellationRequested);

            // Un fichier abîmé n'empêche pas l'agent de démarrer.
            File.WriteAllText(path, "[{");
            Assert.Equal(0, new SessionTokenStore(path).Count);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Un_telephone_inutilise_90_jours_est_oublie()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.Parse("2026-12-21T12:00:00Z"));
        var store = new SessionTokenStore(clock: clock);
        var token = store.Issue("iPhone", clock.GetUtcNow());

        clock.Advance(TimeSpan.FromDays(60));
        Assert.True(store.IsValid(token)); // utilisé : le délai repart
        clock.Advance(TimeSpan.FromDays(60));
        Assert.True(store.IsValid(token));
        clock.Advance(TimeSpan.FromDays(91));
        Assert.False(store.IsValid(token));
    }
}

public class PairingServiceTests
{
    private static (PairingService Service, SessionTokenStore Store, FakeTimeProvider Clock) Create()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.Parse("2026-12-21T12:00:00Z"));
        var store = new SessionTokenStore(clock: clock);
        return (new PairingService(store, clock), store, clock);
    }

    [Fact]
    public void Le_jeton_du_QR_code_marche_une_seule_fois()
    {
        var (service, store, _) = Create();
        var offer = service.Begin();

        var token = service.Redeem(offer.Otp, "iPhone");
        Assert.NotNull(token);
        Assert.True(store.IsValid(token));
        Assert.Null(service.Redeem(offer.Otp, "iPhone"));
    }

    [Fact]
    public void Le_code_a_six_chiffres_marche_aussi()
    {
        var (service, _, _) = Create();
        var offer = service.Begin();
        Assert.Matches("^[0-9]{6}$", offer.Code);
        Assert.NotNull(service.Redeem(offer.Code, "iPhone"));
    }

    [Fact]
    public void Une_offre_expire_apres_deux_minutes()
    {
        var (service, _, clock) = Create();
        var offer = service.Begin();
        clock.Advance(PairingService.OfferLifetime + TimeSpan.FromSeconds(1));
        Assert.Null(service.Redeem(offer.Otp, "iPhone"));
    }

    [Fact]
    public void Cinq_echecs_bloquent_l_appairage_cinq_minutes()
    {
        var (service, _, clock) = Create();
        var offer = service.Begin();
        for (var i = 0; i < PairingService.MaxFailures; i++) Assert.Null(service.Redeem("000000x", "iPhone"));

        Assert.True(service.IsLocked);
        Assert.Null(service.Redeem(offer.Otp, "iPhone")); // même le bon, et l'offre est brûlée

        clock.Advance(PairingService.LockoutDuration + TimeSpan.FromSeconds(1));
        Assert.False(service.IsLocked);
        Assert.NotNull(service.Redeem(service.Begin().Otp, "iPhone"));
    }

    [Fact]
    public void Sans_offre_rien_ne_passe()
    {
        var (service, _, _) = Create();
        Assert.Null(service.Redeem("123456", "iPhone"));
        Assert.Null(service.Redeem(null, "iPhone"));
    }
}

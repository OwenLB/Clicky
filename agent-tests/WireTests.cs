using System.Text.Json.Nodes;
using Clicky.Agent.Contracts;
using Xunit;

namespace Clicky.Agent.Tests;

public class WireTests
{
    public static IEnumerable<object[]> Examples() =>
        Repo.ProtocolExamples().Select((line, i) => new object[] { i + 1, line });

    [Theory]
    [MemberData(nameof(Examples))]
    public void Chaque_exemple_fait_l_aller_retour_sans_rien_perdre(int n, string line)
    {
        Assert.True(Wire.TryParse(line, out var envelope, out var error), $"ligne {n} : {error}");
        var again = Wire.Serialize(envelope!);
        Assert.True(
            JsonNode.DeepEquals(JsonNode.Parse(line), JsonNode.Parse(again)),
            $"ligne {n} différente après l'aller-retour :\n  avant : {line}\n  après : {again}");
    }

    [Fact]
    public void Les_exemples_couvrent_tous_les_types_de_message()
    {
        var covered = Repo.ProtocolExamples()
            .Select(l => JsonNode.Parse(l)!["t"]!.GetValue<string>())
            .ToHashSet();
        Assert.Equal(Wire.KnownTypes.OrderBy(x => x), covered.OrderBy(x => x));
    }

    [Theory]
    [InlineData("pas du json")]
    [InlineData("{\"t\":\"nope\",\"d\":{}}")]
    [InlineData("{\"t\":\"key\",\"d\":{\"n\":1,\"extra\":2}}")]
    [InlineData("{\"d\":{}}")]
    public void Un_message_invalide_est_refuse_sans_exception(string line)
    {
        Assert.False(Wire.TryParse(line, out _, out var error));
        Assert.False(string.IsNullOrEmpty(error));
    }

    [Fact]
    public void Un_contenu_vide_s_ecrit_d_null()
    {
        Assert.Equal("{\"t\":\"media\",\"d\":null}", Wire.Serialize(Envelope.Empty("media")));
    }

    [Fact]
    public void Les_enums_s_ecrivent_en_camelCase()
    {
        Assert.Contains("\"bar\":\"orangePulse\"", Wire.Serialize(new Mascot(Anim.Alert, Bar.OrangePulse)));
    }
}

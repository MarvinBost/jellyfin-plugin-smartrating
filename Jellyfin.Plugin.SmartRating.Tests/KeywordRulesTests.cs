using Jellyfin.Plugin.SmartRating.Services;
using Xunit;

namespace Jellyfin.Plugin.SmartRating.Tests;

public class KeywordRulesTests
{
    private static readonly KeywordRules Defaults = KeywordRules.Parse(KeywordRules.Default);

    [Fact]
    public void ReglesParDefaut_SontLisibles()
    {
        Assert.Empty(Defaults.Errors);
        Assert.True(Defaults.Count > 10);
    }

    [Fact]
    public void AmericanPie_TeenSexComedy_Donne16()
    {
        var match = Defaults.Evaluate(["virgin", "high school", "Teen Sex Comedy", "prom"]);

        Assert.Equal(new KeywordMatch("teen sex comedy", 16), match);
    }

    [Fact]
    public void LeParrain2_EtiquettesGeneriques_AucuneRegle()
    {
        // Étiquettes réelles de la fiche Jellyfin.
        var match = Defaults.Evaluate(["new york city", "gangster", "murder", "betrayal", "organized crime", "mafia", "violence"]);

        Assert.Null(match);
    }

    [Fact]
    public void PlusieursCorrespondances_LaPlusStricteGagne()
    {
        var match = Defaults.Evaluate(["sex", "rape"]);
        Assert.Equal(16, match!.Age);
    }

    [Theory]
    [InlineData("sussex")]
    [InlineData("sexy")]
    [InlineData("sex education")]
    public void CorrespondanceSurEtiquetteEntiere_PasDeFauxPositif(string tag)
    {
        Assert.Null(Defaults.Evaluate([tag]));
    }

    [Fact]
    public void EspacesEtMajuscules_SontIgnores()
    {
        Assert.NotNull(Defaults.Evaluate(["  Drug   Addiction "]));
    }

    [Fact]
    public void Parse_IgnoreCommentairesEtSignaleLesLignesInvalides()
    {
        var rules = KeywordRules.Parse("# commentaire\n\n12+: horror\nn'importe quoi\n200: trop vieux\n16: horror");

        Assert.Equal(["n'importe quoi", "200: trop vieux"], rules.Errors);
        Assert.Equal(16, rules.Evaluate(["horror"])!.Age); // l'âge le plus élevé l'emporte
    }

    [Fact]
    public void ReglesVides_AucuneCorrespondance()
    {
        Assert.Null(KeywordRules.Parse("").Evaluate(["rape"]));
        Assert.Null(KeywordRules.Parse(null).Evaluate(null));
    }
}

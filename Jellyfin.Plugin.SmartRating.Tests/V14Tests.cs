using System.Collections.Generic;
using Jellyfin.Plugin.SmartRating.Configuration;
using Jellyfin.Plugin.SmartRating.Services;
using Xunit;

namespace Jellyfin.Plugin.SmartRating.Tests;

public class V14Tests
{
    private static readonly int[] Levels = [0, 6, 9, 10, 12, 13, 14, 16, 18];

    [Theory]
    [InlineData("PG", "AU", 8)]
    [InlineData("M", "AU", 13)]
    [InlineData("MA 15+", "AU", 15)]
    [InlineData("ma15+", "au", 15)]
    [InlineData("PG", "IE", 8)]
    [InlineData("15A", "IE", 15)]
    [InlineData("7", "ES", 7)]
    [InlineData("APTA", "ES", 0)]
    [InlineData("14A", "CA", 14)]
    [InlineData("PG", "UK", 8)]
    [InlineData("Κ-12", "GR", 12)]
    [InlineData("IIB", "HK", 15)]
    public void CertificationTable_CorrigeLesTablesDeJellyfin(string cert, string country, int expected)
    {
        Assert.Equal(expected, CertificationTable.Lookup(cert, country));
    }

    [Theory]
    [InlineData("R", "US")]
    [InlineData("16", "DE")]
    [InlineData("PG", "BR")]
    public void CertificationTable_LaisseLeResteAJellyfin(string cert, string country)
    {
        Assert.Null(CertificationTable.Lookup(cert, country));
    }

    [Fact]
    public void Strict_Prend75ePercentile()
    {
        // 10 pays : 0, 0, 8, 12, 12, 12, 13, 15, 15, 17 -> 8e valeur = 15 -> 16 ; la médiane haute donne 12.
        var certs = new Dictionary<string, string>
        {
            ["A"] = "0", ["B"] = "0", ["C"] = "8", ["D"] = "12", ["E"] = "12",
            ["F"] = "12", ["G"] = "13", ["H"] = "15", ["I"] = "15", ["J"] = "17",
        };
        int? Parse(string c, string _) => int.Parse(c, System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal(16, RatingCalculator.Compute(certs, Parse, Levels, CombineStrategy.Strict, 2)!.FinalAge);
        Assert.Equal(12, RatingCalculator.Compute(certs, Parse, Levels, CombineStrategy.UpperMedian, 2)!.FinalAge);
    }

    [Fact]
    public void Upgrade_RemplaceLesAnciensDefauts()
    {
        var config = new PluginConfiguration
        {
            ConfigVersion = 0,
            Countries = "FR, DE, US, UK",
            KeywordRules = KeywordRules.DefaultV13.Replace("\n", "\r\n", System.StringComparison.Ordinal),
        };

        Assert.True(config.Upgrade());
        Assert.Equal(PluginConfiguration.DefaultCountries, config.Countries);
        Assert.Equal(KeywordRules.Default, config.KeywordRules);
        Assert.Equal(PluginConfiguration.CurrentConfigVersion, config.ConfigVersion);
        Assert.False(config.Upgrade());
    }

    [Fact]
    public void Upgrade_ConserveLesChoixDeLUtilisateur()
    {
        var config = new PluginConfiguration { ConfigVersion = 0, Countries = "FR,DE", KeywordRules = "16: gore" };

        config.Upgrade();

        Assert.Equal("FR,DE", config.Countries);
        Assert.Equal("16: gore", config.KeywordRules);
    }

    [Fact]
    public void Upgrade_RemplaceLesReglesParDefautDeLa140()
    {
        var config = new PluginConfiguration { ConfigVersion = 2, Countries = "FR,DE", KeywordRules = KeywordRules.DefaultV14 };

        Assert.True(config.Upgrade());
        Assert.Equal(KeywordRules.Default, config.KeywordRules);
        Assert.Equal("FR,DE", config.Countries);
    }

    [Fact]
    public void Torture_NestPlusUneRegleParDefaut()
    {
        Assert.Null(KeywordRules.Parse(KeywordRules.Default).Evaluate(["torture"]));
    }

    [Theory]
    [InlineData("suicide", 12)]
    [InlineData("strip club", 16)]
    [InlineData("prostitute", 16)]
    public void NouvellesRegles_AgesCalibres(string tag, int age)
    {
        Assert.Equal(age, KeywordRules.Parse(KeywordRules.Default).Evaluate([tag])!.Age);
    }
}

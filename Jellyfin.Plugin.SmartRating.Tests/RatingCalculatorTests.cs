using System;
using System.Collections.Generic;
using System.Text.Json;
using Jellyfin.Plugin.SmartRating.Configuration;
using Jellyfin.Plugin.SmartRating.Services;
using Xunit;

namespace Jellyfin.Plugin.SmartRating.Tests;

public class RatingCalculatorTests
{
    // Paliers du menu « Classification parentale maximale » d'un serveur en français.
    private static readonly int[] Levels = [0, 6, 9, 10, 12, 13, 14, 16, 18];

    // Extraits des tables de Jellyfin 12.2 (Emby.Server.Implementations/Localization/Ratings/*.json).
    private static readonly Dictionary<string, Dictionary<string, int>> Tables = new(StringComparer.OrdinalIgnoreCase)
    {
        ["fr"] = new(StringComparer.OrdinalIgnoreCase) { ["TP"] = 0, ["U"] = 0, ["Tous Publics"] = 0, ["10"] = 10, ["12"] = 12, ["16"] = 16, ["18"] = 18 },
        ["de"] = new(StringComparer.OrdinalIgnoreCase) { ["0"] = 0, ["6"] = 6, ["12"] = 12, ["16"] = 16, ["18"] = 18 },
        ["gb"] = new(StringComparer.OrdinalIgnoreCase) { ["U"] = 0, ["PG"] = 8, ["12A"] = 12, ["12"] = 12, ["15"] = 15, ["18"] = 18 },
        ["us"] = new(StringComparer.OrdinalIgnoreCase) { ["G"] = 0, ["PG"] = 10, ["PG-13"] = 13, ["R"] = 17, ["NC-17"] = 17, ["TV-14"] = 14, ["TV-MA"] = 17 },
    };

    // Même logique que LocalizationManager.GetRatingScore : un entier est pris tel quel, sinon table du pays.
    private static int? Resolve(string cert, string country)
    {
        if (int.TryParse(cert, out var n))
        {
            return n;
        }

        return Tables.TryGetValue(country, out var t) && t.TryGetValue(cert, out var v) ? v : null;
    }

    private static RatingResult? Compute(Dictionary<string, string> certs, CombineStrategy strategy = CombineStrategy.Median, int min = 2)
        => RatingCalculator.Compute(certs, Resolve, Levels, strategy, min);

    [Fact]
    public void Godfather2_TousPublicsEnFrance_DevientInterditAuxMoinsDe16()
    {
        var r = Compute(new() { ["FR"] = "TP", ["DE"] = "16", ["US"] = "R", ["GB"] = "15" });

        // 0, 15, 16, 17 -> médiane 15,5 -> palier 16
        Assert.NotNull(r);
        Assert.Equal(15.5, r!.RawAge);
        Assert.Equal(16, r.FinalAge);
    }

    [Fact]
    public void IronMan_Reste12()
    {
        var r = Compute(new() { ["FR"] = "12", ["DE"] = "12", ["US"] = "PG-13", ["GB"] = "12A" });

        // 12, 12, 12, 13 -> médiane 12
        Assert.Equal(12, r!.FinalAge);
    }

    [Fact]
    public void ProfilA12_VoitIronMan_MaisPasLeParrain2()
    {
        const int maxProfil = 12;
        var parrain = Compute(new() { ["FR"] = "TP", ["DE"] = "16", ["US"] = "R", ["GB"] = "15" })!;
        var ironMan = Compute(new() { ["FR"] = "12", ["DE"] = "12", ["US"] = "PG-13", ["GB"] = "12A" })!;

        Assert.True(ironMan.FinalAge <= maxProfil);
        Assert.False(parrain.FinalAge <= maxProfil);
    }

    [Fact]
    public void DessinAnime_ResteToutPublic()
    {
        var r = Compute(new() { ["FR"] = "TP", ["DE"] = "0", ["US"] = "G", ["GB"] = "U" });
        Assert.Equal(0, r!.FinalAge);
    }

    [Fact]
    public void Maximum_PrendLePaysLePlusStrict()
    {
        var r = Compute(new() { ["FR"] = "12", ["DE"] = "12", ["US"] = "PG-13", ["GB"] = "12A" }, CombineStrategy.Maximum);
        Assert.Equal(13, r!.FinalAge);
    }

    // Données réelles TMDB relevées dans les journaux d'un serveur.
    [Theory]
    [InlineData("Le Parrain 2", "12", "12", "R", "15", 16)]      // 12,12,15,17 -> 15 -> 16 (médiane simple : 14)
    [InlineData("Iron Man", "12", "12", "PG-13", "12A", 12)]     // 12,12,12,13 -> 12
    [InlineData("1917", "12", "12", "R", "15", 16)]              // 12,12,15,17 -> 15 -> 16
    [InlineData("Harry Potter 1", "TP", "12", "PG", "PG", 10)]   // 0,8,10,12 -> 10
    [InlineData("Borg McEnroe", "TP", "0", "R", "15", 16)]       // 0,0,15,17 -> 15 -> 16 (médiane simple : 9)
    public void MedianeHaute_DonneesReelles(string titre, string fr, string de, string us, string gb, int attendu)
    {
        var r = Compute(new() { ["FR"] = fr, ["DE"] = de, ["US"] = us, ["GB"] = gb }, CombineStrategy.UpperMedian);
        Assert.True(r is not null, titre);
        Assert.Equal(attendu, r!.FinalAge);
    }

    [Fact]
    public void MedianeHaute_DeuxPays_UnLaxisteNeFaitPlusBaisser()
    {
        // « Dieu pardonne, moi pas ! » : DE=16, FR=Tous publics
        var certs = new Dictionary<string, string> { ["DE"] = "16", ["FR"] = "TP" };

        Assert.Equal(9, Compute(certs, CombineStrategy.Median)!.FinalAge);
        Assert.Equal(16, Compute(certs, CombineStrategy.UpperMedian)!.FinalAge);
    }

    [Fact]
    public void MedianeHaute_NombreImpair_IdentiqueALaMediane()
    {
        var certs = new Dictionary<string, string> { ["DE"] = "16", ["GB"] = "15", ["US"] = "PG-13" };
        Assert.Equal(Compute(certs, CombineStrategy.Median)!.FinalAge, Compute(certs, CombineStrategy.UpperMedian)!.FinalAge);
    }

    [Fact]
    public void PasAssezDePays_RetourneNull()
    {
        Assert.Null(Compute(new() { ["FR"] = "12" }, min: 2));
        Assert.NotNull(Compute(new() { ["FR"] = "12" }, min: 1));
    }

    [Fact]
    public void CertificationsInconnuesOuVides_SontIgnorees()
    {
        var r = Compute(new() { ["FR"] = "", ["DE"] = "16", ["US"] = "NR", ["GB"] = "15" });
        Assert.Equal(2, r!.AgesByCountry.Count);
        Assert.Equal(16, r.FinalAge); // médiane 15,5 -> 16
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(7, 9)]
    [InlineData(12, 12)]
    [InlineData(12.5, 13)]
    [InlineData(15, 16)]
    [InlineData(17, 18)]
    [InlineData(21, 21)]
    public void SnapUp_ArrondiAuPalierSuperieur(double age, int expected)
        => Assert.Equal(expected, RatingCalculator.SnapUp(age, Levels));

    [Fact]
    public void ParseMovie_GardeLaCertificationNonVideLaPlusRecente()
    {
        const string json = """
        {"id":240,"results":[
          {"iso_3166_1":"GB","release_dates":[
            {"certification":"X","release_date":"1975-03-01T00:00:00.000Z","type":3},
            {"certification":"15","release_date":"2008-09-22T00:00:00.000Z","type":5},
            {"certification":"","release_date":"2022-03-01T00:00:00.000Z","type":3}]},
          {"iso_3166_1":"US","release_dates":[{"certification":"R","release_date":"1974-12-20T00:00:00.000Z","type":3}]},
          {"iso_3166_1":"FR","release_dates":[{"certification":"","release_date":"1975-08-27T00:00:00.000Z","type":3}]}
        ]}
        """;
        using var doc = JsonDocument.Parse(json);
        var certs = TmdbCertificationClient.ParseMovie(doc.RootElement);

        Assert.Equal("15", certs["GB"]);
        Assert.Equal("R", certs["US"]);
        Assert.False(certs.ContainsKey("FR"));
    }

    [Fact]
    public void ParseSeries_LitContentRatings()
    {
        const string json = """{"results":[{"iso_3166_1":"US","rating":"TV-MA"},{"iso_3166_1":"DE","rating":"16"},{"iso_3166_1":"FR","rating":""}]}""";
        using var doc = JsonDocument.Parse(json);
        var certs = TmdbCertificationClient.ParseSeries(doc.RootElement);

        Assert.Equal(2, certs.Count);
        Assert.Equal("TV-MA", certs["US"]);
    }
}

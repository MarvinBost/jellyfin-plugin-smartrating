using System;
using System.Collections.Generic;
using System.Linq;

namespace Jellyfin.Plugin.SmartRating.Services;

/// <summary>
/// Corrections des tables de classification de Jellyfin, consultées avant elles.
/// </summary>
/// <remarks>
/// Jellyfin 12.2 donne par exemple 15 ans au « PG » australien, 12 ans au « PG » irlandais ou 11 ans au « 7 » espagnol.
/// Ces valeurs viennent des barèmes officiels : âge conseillé, ou âge minimum quand la classification est restrictive.
/// </remarks>
public static class CertificationTable
{
    private static readonly Dictionary<string, Dictionary<string, int>> _overrides = Build(new()
    {
        // Australie : PG et M ne sont que des conseils ; MA 15+ et R 18+ sont restrictifs.
        ["AU"] = new() { ["E"] = 0, ["G"] = 0, ["PG"] = 8, ["M"] = 13, ["MA 15+"] = 15, ["MA15+"] = 15, ["MA"] = 15, ["R 18+"] = 18, ["R18+"] = 18, ["R"] = 18, ["X 18+"] = 18, ["X18+"] = 18 },

        // Irlande.
        ["IE"] = new() { ["G"] = 0, ["PG"] = 8, ["12A"] = 12, ["12PG"] = 12, ["12"] = 12, ["15A"] = 15, ["15PG"] = 15, ["15"] = 15, ["16"] = 16, ["18"] = 18 },

        // Espagne.
        ["ES"] = new() { ["APTA"] = 0, ["A"] = 0, ["AI"] = 0, ["TP"] = 0, ["7"] = 7, ["7I"] = 7, ["12"] = 12, ["13"] = 13, ["16"] = 16, ["18"] = 18 },

        // Canada (classification anglophone).
        ["CA"] = new() { ["G"] = 0, ["PG"] = 8, ["C8"] = 8, ["13+"] = 13, ["14A"] = 14, ["14+"] = 14, ["16+"] = 16, ["18A"] = 18, ["18+"] = 18, ["R"] = 18, ["A"] = 18 },

        // Royaume-Uni.
        ["GB"] = new() { ["U"] = 0, ["UC"] = 0, ["PG"] = 8, ["12"] = 12, ["12A"] = 12, ["15"] = 15, ["18"] = 18, ["R18"] = 18 },

        // Grèce (K en alphabet grec ou latin) et Hong Kong, inconnues de Jellyfin : utiles pour le repli sur tous les pays.
        ["GR"] = new() { ["K"] = 0, ["Κ"] = 0, ["K-12"] = 12, ["Κ-12"] = 12, ["K-13"] = 13, ["Κ-13"] = 13, ["K-15"] = 15, ["Κ-15"] = 15, ["K-16"] = 16, ["Κ-16"] = 16, ["K-17"] = 17, ["Κ-17"] = 17, ["K-18"] = 18, ["Κ-18"] = 18 },
        ["HK"] = new() { ["I"] = 0, ["IIA"] = 10, ["IIB"] = 15, ["III"] = 18 },
    });

    /// <summary>
    /// Cherche une correction pour une classification.
    /// </summary>
    /// <param name="certification">Classification brute (ex. « PG »).</param>
    /// <param name="country">Code pays ISO 3166-1 (ex. « AU »).</param>
    /// <returns>L'âge corrigé, ou null si Jellyfin doit être consulté.</returns>
    public static int? Lookup(string certification, string country)
    {
        var cc = country.Equals("UK", StringComparison.OrdinalIgnoreCase) ? "GB" : country.ToUpperInvariant();
        return _overrides.TryGetValue(cc, out var table) && table.TryGetValue(Normalize(certification), out var age)
            ? age
            : null;
    }

    private static string Normalize(string value) =>
        string.Join(' ', value.Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();

    private static Dictionary<string, Dictionary<string, int>> Build(Dictionary<string, Dictionary<string, int>> source) =>
        source.ToDictionary(
            kv => kv.Key,
            kv => kv.Value.ToDictionary(r => Normalize(r.Key), r => r.Value, StringComparer.Ordinal),
            StringComparer.Ordinal);
}

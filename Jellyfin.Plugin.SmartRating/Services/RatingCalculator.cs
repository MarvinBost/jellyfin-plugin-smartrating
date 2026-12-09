using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Jellyfin.Plugin.SmartRating.Configuration;

namespace Jellyfin.Plugin.SmartRating.Services;

/// <summary>
/// Résultat du calcul pour un élément.
/// </summary>
/// <param name="AgesByCountry">Âge retenu pour chaque pays reconnu.</param>
/// <param name="RawAge">Âge brut calculé (médiane, percentile ou maximum).</param>
/// <param name="FinalAge">Âge arrondi au palier Jellyfin supérieur.</param>
public sealed record RatingResult(IReadOnlyDictionary<string, int> AgesByCountry, double RawAge, int FinalAge)
{
    /// <summary>Gets the value written in the item's custom rating field.</summary>
    public string RatingString => FinalAge.ToString(CultureInfo.InvariantCulture);

    /// <summary>Gets a human readable summary, for the logs.</summary>
    public string Describe() =>
        string.Join(", ", AgesByCountry.Select(kv => $"{kv.Key}={kv.Value}"))
        + $" -> {RawAge.ToString("0.#", CultureInfo.InvariantCulture)} -> {FinalAge}";
}

/// <summary>
/// Logique pure : certifications par pays -> âge final. Aucune dépendance à Jellyfin pour être testable.
/// </summary>
public static class RatingCalculator
{
    /// <summary>
    /// Calcule l'âge final.
    /// </summary>
    /// <param name="certifications">Certification brute par pays (ex. "US" -> "R").</param>
    /// <param name="resolveAge">Convertit (certification, pays) en âge, ou null si inconnue.</param>
    /// <param name="levels">Paliers disponibles dans Jellyfin (ex. 0, 6, 9, 10, 12, 13, 14, 16, 18).</param>
    /// <param name="strategy">Stratégie de combinaison.</param>
    /// <param name="minimumCountries">Nombre minimum de pays reconnus.</param>
    /// <returns>Le résultat, ou null si pas assez de données.</returns>
    public static RatingResult? Compute(
        IReadOnlyDictionary<string, string> certifications,
        Func<string, string, int?> resolveAge,
        IReadOnlyCollection<int> levels,
        CombineStrategy strategy,
        int minimumCountries)
    {
        var ages = new SortedDictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var (country, certification) in certifications)
        {
            if (string.IsNullOrWhiteSpace(certification))
            {
                continue;
            }

            var age = resolveAge(certification.Trim(), country);
            if (age is not null)
            {
                ages[country] = age.Value;
            }
        }

        if (ages.Count == 0 || ages.Count < Math.Max(1, minimumCountries))
        {
            return null;
        }

        var sorted = ages.Values.OrderBy(a => a).ToArray();
        double raw = strategy switch
        {
            CombineStrategy.Maximum => sorted[^1],
            CombineStrategy.UpperMedian => sorted[sorted.Length / 2],
            CombineStrategy.Strict => sorted[(int)Math.Ceiling(0.75 * sorted.Length) - 1],
            _ => Median(sorted)
        };

        return new RatingResult(ages, raw, SnapUp(raw, levels));
    }

    /// <summary>
    /// Médiane ; pour un nombre pair de valeurs, moyenne des deux valeurs centrales.
    /// </summary>
    /// <param name="sorted">Valeurs triées.</param>
    /// <returns>La médiane.</returns>
    public static double Median(IReadOnlyList<int> sorted)
    {
        var mid = sorted.Count / 2;
        return sorted.Count % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2.0;
    }

    /// <summary>
    /// Arrondit au palier immédiatement supérieur ou égal (par prudence).
    /// Au-delà du plus haut palier, l'âge brut arrondi est conservé.
    /// </summary>
    /// <param name="age">Âge brut.</param>
    /// <param name="levels">Paliers disponibles.</param>
    /// <returns>Le palier retenu.</returns>
    public static int SnapUp(double age, IReadOnlyCollection<int> levels)
    {
        foreach (var level in levels.OrderBy(l => l))
        {
            if (level >= age)
            {
                return level;
            }
        }

        return (int)Math.Ceiling(age);
    }
}

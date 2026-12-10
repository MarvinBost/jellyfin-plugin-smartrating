using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Jellyfin.Plugin.SmartRating.Services;

/// <summary>
/// Mot-clé qui a déclenché une règle.
/// </summary>
/// <param name="Keyword">Mot-clé (tel qu'écrit dans la règle).</param>
/// <param name="Age">Âge minimum imposé.</param>
public sealed record KeywordMatch(string Keyword, int Age);

/// <summary>
/// Règles « mot-clé → âge minimum », appliquées aux étiquettes (mots-clés TMDB) des films et séries.
/// Format, une ligne par âge : <c>16: teen sex comedy, nudity, rape</c>.
/// </summary>
public sealed class KeywordRules
{
    /// <summary>
    /// Règles proposées par défaut : uniquement des thèmes clairement adultes.
    /// Calibrées sur une bibliothèque réelle : « suicide » porte aussi des films familiaux (Le Grand Bleu...),
    /// d'où un âge plus bas ; « torture » est retiré, car il est posé sur trop de films tout public (L'Aile ou la Cuisse).
    /// </summary>
    public const string Default =
        "18: pornography, erotic movie, softcore\n"
        + "16: teen sex comedy, sex comedy, nudity, full frontal nudity, sex scene, rape, sexual assault, sexual abuse, incest, gore, drug addiction, heroin, strip club, prostitute, prostitution, erotic thriller\n"
        + "14: sex, drug use, cocaine\n"
        + "12: suicide";

    /// <summary>Règles par défaut de la version 1.4.0, remplacées automatiquement si elles n'ont pas été modifiées.</summary>
    public const string DefaultV14 =
        "18: pornography, erotic movie, softcore\n"
        + "16: teen sex comedy, sex comedy, nudity, full frontal nudity, sex scene, rape, sexual assault, sexual abuse, incest, gore, drug addiction, heroin, strip club, prostitute, prostitution, erotic thriller\n"
        + "14: sex, drug use, cocaine, torture\n"
        + "12: suicide";

    /// <summary>Règles par défaut de la version 1.3.0, remplacées automatiquement si elles n'ont pas été modifiées.</summary>
    public const string DefaultV13 =
        "18: pornography, erotic movie, softcore\n"
        + "16: teen sex comedy, sex comedy, nudity, full frontal nudity, sex scene, rape, sexual assault, incest, torture, gore, drug addiction, heroin, suicide\n"
        + "14: sex, drug use, cocaine";

    private readonly Dictionary<string, int> _ages;

    private KeywordRules(Dictionary<string, int> ages, IReadOnlyList<string> errors)
    {
        _ages = ages;
        Errors = errors;
    }

    /// <summary>Gets the lines that could not be read (shown in the logs).</summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>Gets the number of keywords.</summary>
    public int Count => _ages.Count;

    /// <summary>
    /// Lit les règles. Les lignes vides et celles commençant par # sont ignorées.
    /// Si un mot-clé apparaît sur plusieurs lignes, l'âge le plus élevé l'emporte.
    /// </summary>
    /// <param name="text">Texte des règles.</param>
    /// <returns>Les règles.</returns>
    public static KeywordRules Parse(string? text)
    {
        var ages = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var errors = new List<string>();

        foreach (var raw in (text ?? string.Empty).Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            var colon = line.IndexOf(':', StringComparison.Ordinal);
            if (colon <= 0
                || !int.TryParse(line[..colon].Trim().TrimEnd('+'), NumberStyles.Integer, CultureInfo.InvariantCulture, out var age)
                || age is < 0 or > 99)
            {
                errors.Add(line);
                continue;
            }

            foreach (var keyword in line[(colon + 1)..].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var normalized = Normalize(keyword);
                if (normalized.Length > 0 && (!ages.TryGetValue(normalized, out var existing) || age > existing))
                {
                    ages[normalized] = age;
                }
            }
        }

        return new KeywordRules(ages, errors);
    }

    /// <summary>
    /// Cherche, parmi les étiquettes de l'élément, la règle qui impose l'âge le plus élevé.
    /// La correspondance porte sur l'étiquette entière (sans tenir compte des majuscules ni des espaces en trop).
    /// </summary>
    /// <param name="tags">Étiquettes de l'élément.</param>
    /// <returns>La règle la plus stricte, ou null.</returns>
    public KeywordMatch? Evaluate(IEnumerable<string>? tags)
    {
        KeywordMatch? best = null;
        foreach (var tag in tags ?? [])
        {
            if (_ages.TryGetValue(Normalize(tag), out var age) && (best is null || age > best.Age))
            {
                best = new KeywordMatch(Normalize(tag), age);
            }
        }

        return best;
    }

    private static string Normalize(string value) =>
        string.Join(' ', value.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)).ToLowerInvariant();
}

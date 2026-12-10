using System;
using System.Collections.Generic;
using System.Globalization;

namespace Jellyfin.Plugin.SmartRating.Services;

/// <summary>
/// Libellés affichés sur la fiche, dans la classification du pays de la bibliothèque.
/// </summary>
/// <remarks>
/// Un libellé n'est utilisé que s'il correspond exactement à l'âge calculé ; sinon l'âge est affiché en chiffre,
/// pour que la fiche montre toujours ce que le profil laisse réellement voir.
/// Tous ces libellés sont reconnus par Jellyfin avec le même âge (« -12 » = 12, « Tous publics » = 0, « FSK-16 » = 16).
/// </remarks>
public static class RatingLabels
{
    private static readonly Dictionary<string, Dictionary<int, string>> _labels = new(StringComparer.OrdinalIgnoreCase)
    {
        // Signalétique française : « Tous publics », puis « -10 », « -12 »...
        ["FR"] = new() { [0] = "Tous publics", [10] = "-10", [12] = "-12", [16] = "-16", [18] = "-18" },

        // MPA, sans préfixe de pays comme dans les métadonnées TMDB de Jellyfin.
        ["US"] = new() { [0] = "G", [10] = "PG", [13] = "PG-13" },

        // FSK, au format des métadonnées TMDB de Jellyfin.
        ["DE"] = new() { [0] = "FSK-0", [6] = "FSK-6", [12] = "FSK-12", [16] = "FSK-16", [18] = "FSK-18" },

        // BBFC.
        ["GB"] = new() { [0] = "GB-U", [12] = "GB-12A", [18] = "GB-18" },
    };

    /// <summary>
    /// Donne le texte à afficher pour un âge.
    /// </summary>
    /// <param name="age">Âge calculé.</param>
    /// <param name="country">Code pays de la bibliothèque (ex. « FR »), ou null.</param>
    /// <returns>Le libellé du pays s'il existe pour cet âge, sinon l'âge en chiffre.</returns>
    public static string For(int age, string? country)
    {
        var cc = string.Equals(country, "UK", StringComparison.OrdinalIgnoreCase) ? "GB" : country;
        return cc is not null && _labels.TryGetValue(cc, out var labels) && labels.TryGetValue(age, out var label)
            ? label
            : age.ToString(CultureInfo.InvariantCulture);
    }
}

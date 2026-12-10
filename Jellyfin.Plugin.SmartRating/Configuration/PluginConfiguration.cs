using System.Linq;
using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.SmartRating.Configuration;

/// <summary>
/// Stratégie de combinaison des classifications des différents pays.
/// </summary>
public enum CombineStrategy
{
    /// <summary>Médiane des âges ; avec un nombre pair de pays, moyenne des deux valeurs centrales.</summary>
    Median = 0,

    /// <summary>Âge le plus élevé (le plus prudent).</summary>
    Maximum = 1,

    /// <summary>
    /// Médiane haute : avec un nombre pair de pays, la plus haute des deux valeurs centrales.
    /// Un pays laxiste (ex. « Tous publics ») ne peut plus faire baisser le résultat par la moyenne.
    /// </summary>
    UpperMedian = 2,

    /// <summary>
    /// Stricte : 75e percentile. L'âge retenu est celui qu'au moins un quart des pays jugent nécessaire.
    /// </summary>
    Strict = 3
}

/// <summary>
/// Mode des règles par mots-clés.
/// </summary>
public enum KeywordRulesMode
{
    /// <summary>Règles ignorées.</summary>
    Disabled = 0,

    /// <summary>Simulation : les films qui monteraient sont seulement listés dans les journaux.</summary>
    Simulate = 1,

    /// <summary>Les règles relèvent réellement l'âge.</summary>
    Apply = 2
}

/// <summary>
/// Configuration du plugin.
/// </summary>
public class PluginConfiguration : BasePluginConfiguration
{
    /// <summary>Panel de pays par défaut depuis la 1.4.0.</summary>
    public const string DefaultCountries = "FR,DE,US,GB,NL,IE,AU,BR,ES,CA";

    /// <summary>Version actuelle du format de configuration.</summary>
    public const int CurrentConfigVersion = 3;

    /// <summary>
    /// Gets or sets the configuration format version, used to upgrade the old defaults.
    /// Absent from configurations saved before 1.4.0, hence 0 by default.
    /// </summary>
    public int ConfigVersion { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the plugin updates items automatically when they change.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Gets or sets the TMDB API key (v3) or read access token (v4).
    /// </summary>
    public string TmdbApiKey { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the comma separated list of ISO 3166-1 country codes to use.
    /// </summary>
    public string Countries { get; set; } = DefaultCountries;

    /// <summary>
    /// Gets or sets a value indicating whether every country known to TMDB is used when the selected countries
    /// give fewer ratings than <see cref="MinimumCountries"/>.
    /// </summary>
    public bool FallbackToAllCountries { get; set; } = true;

    /// <summary>
    /// Gets or sets the strategy used to combine the ages.
    /// </summary>
    public CombineStrategy Strategy { get; set; } = CombineStrategy.UpperMedian;

    /// <summary>
    /// Gets or sets the minimum number of countries that must have a rating before a result is written.
    /// </summary>
    public int MinimumCountries { get; set; } = 2;

    /// <summary>
    /// Gets or sets a value indicating whether a custom rating entered by hand in Jellyfin is kept as is.
    /// </summary>
    public bool RespectManualRatings { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether the plugin only logs the ages it would write, without changing anything.
    /// </summary>
    public bool DryRun { get; set; }

    /// <summary>
    /// Gets or sets how the keyword rules are used.
    /// </summary>
    public KeywordRulesMode KeywordMode { get; set; } = KeywordRulesMode.Simulate;

    /// <summary>
    /// Gets or sets the keyword rules: one line per age, e.g. "16: teen sex comedy, nudity".
    /// </summary>
    public string KeywordRules { get; set; } = Services.KeywordRules.Default;

    /// <summary>
    /// Gets or sets a value indicating whether the computed age also replaces the official rating shown on the
    /// item's page. The official rating field is then locked; the original value is restored when the plugin
    /// stops managing the item.
    /// </summary>
    public bool ShowOnDetails { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the age shown on the item's page uses the rating labels of the
    /// library's country (« Tous publics », « -12 », « PG-13 »...) when one matches the age exactly.
    /// </summary>
    public bool UseCountryLabels { get; set; } = true;

    /// <summary>
    /// Gets or sets the ids of the libraries to process. Empty means every library.
    /// </summary>
#pragma warning disable CA1819 // Les tableaux sont requis pour la sérialisation XML de la configuration.
    public string[] LibraryIds { get; set; } = [];
#pragma warning restore CA1819

    /// <summary>
    /// Met à jour une configuration enregistrée par une version précédente : les anciennes valeurs par défaut
    /// sont remplacées par les nouvelles, les valeurs choisies par l'utilisateur sont conservées.
    /// </summary>
    /// <returns>True si la configuration a changé et doit être enregistrée.</returns>
    public bool Upgrade()
    {
        if (ConfigVersion >= CurrentConfigVersion)
        {
            return false;
        }

        if (ConfigVersion < 2)
        {
            var countries = string.Join(',', (Countries ?? string.Empty)
                .Split([',', ';', ' '], System.StringSplitOptions.RemoveEmptyEntries | System.StringSplitOptions.TrimEntries)
                .Select(c => c.ToUpperInvariant()));
            if (countries is "FR,DE,US,GB" or "FR,DE,US,UK")
            {
                Countries = DefaultCountries;
            }

        }

        // Règles par défaut d'une version précédente, jamais modifiées : remplacées par les nouvelles.
        var rules = NormalizeLines(KeywordRules);
        if (string.Equals(rules, NormalizeLines(Services.KeywordRules.DefaultV13), System.StringComparison.Ordinal)
            || string.Equals(rules, NormalizeLines(Services.KeywordRules.DefaultV14), System.StringComparison.Ordinal))
        {
            KeywordRules = Services.KeywordRules.Default;
        }

        ConfigVersion = CurrentConfigVersion;
        return true;
    }

    private static string NormalizeLines(string? text) =>
        string.Join('\n', (text ?? string.Empty).Replace("\r", string.Empty, System.StringComparison.Ordinal).Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0));
}

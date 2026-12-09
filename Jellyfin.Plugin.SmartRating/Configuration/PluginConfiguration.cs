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
    UpperMedian = 2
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
    public string Countries { get; set; } = "FR,DE,US,GB";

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
    /// Gets or sets the ids of the libraries to process. Empty means every library.
    /// </summary>
#pragma warning disable CA1819 // Les tableaux sont requis pour la sérialisation XML de la configuration.
    public string[] LibraryIds { get; set; } = [];
#pragma warning restore CA1819
}

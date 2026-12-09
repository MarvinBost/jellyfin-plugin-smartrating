using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.SmartRating.Configuration;

/// <summary>
/// Stratégie de combinaison des classifications des différents pays.
/// </summary>
public enum CombineStrategy
{
    /// <summary>Médiane des âges (résiste aux pays trop laxistes ou trop stricts).</summary>
    Median = 0,

    /// <summary>Âge le plus élevé (le plus prudent).</summary>
    Maximum = 1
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
    public CombineStrategy Strategy { get; set; } = CombineStrategy.Median;

    /// <summary>
    /// Gets or sets the minimum number of countries that must have a rating before a result is written.
    /// </summary>
    public int MinimumCountries { get; set; } = 2;

    /// <summary>
    /// Gets or sets a value indicating whether a custom rating entered by hand in Jellyfin is kept as is.
    /// </summary>
    public bool RespectManualRatings { get; set; } = true;

    /// <summary>
    /// Gets or sets the ids of the libraries to process. Empty means every library.
    /// </summary>
#pragma warning disable CA1819 // Les tableaux sont requis pour la sérialisation XML de la configuration.
    public string[] LibraryIds { get; set; } = [];
#pragma warning restore CA1819
}

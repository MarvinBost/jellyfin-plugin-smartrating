using System;
using System.Collections.Generic;
using Jellyfin.Plugin.SmartRating.Configuration;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;

namespace Jellyfin.Plugin.SmartRating;

/// <summary>
/// Plugin « Smart Rating » : calcule une classification parentale à partir de plusieurs pays.
/// </summary>
public class Plugin : BasePlugin<PluginConfiguration>, IHasWebPages
{
    /// <summary>
    /// Initializes a new instance of the <see cref="Plugin"/> class.
    /// </summary>
    /// <param name="applicationPaths">Chemins de l'application.</param>
    /// <param name="xmlSerializer">Sérialiseur XML.</param>
    public Plugin(IApplicationPaths applicationPaths, IXmlSerializer xmlSerializer)
        : base(applicationPaths, xmlSerializer)
    {
        Instance = this;

        // Configuration d'une version précédente : remplace les anciennes valeurs par défaut.
        if (Configuration.Upgrade())
        {
            SaveConfiguration();
        }
    }

    /// <inheritdoc />
    public override string Name => "Smart Rating";

    /// <inheritdoc />
    public override string Description => "Classification parentale calculée à partir de plusieurs pays (médiane de 10 pays et mots-clés TMDB).";

    /// <inheritdoc />
    public override Guid Id => Guid.Parse("8f3b6c2e-4d1a-4e7b-9c5f-2a6d8e1b7c34");

    /// <summary>
    /// Gets the current plugin instance.
    /// </summary>
    public static Plugin? Instance { get; private set; }

    /// <inheritdoc />
    public IEnumerable<PluginPageInfo> GetPages()
    {
        return
        [
            new PluginPageInfo
            {
                Name = Name,
                EmbeddedResourcePath = GetType().Namespace + ".Configuration.configPage.html"
            }
        ];
    }
}

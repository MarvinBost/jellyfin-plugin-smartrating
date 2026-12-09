using Jellyfin.Plugin.SmartRating.Services;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.SmartRating;

/// <summary>
/// Enregistre les services du plugin.
/// </summary>
public class PluginServiceRegistrator : IPluginServiceRegistrator
{
    /// <inheritdoc />
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        serviceCollection.AddSingleton<TmdbCertificationClient>();
        serviceCollection.AddSingleton<RatingStateStore>();
        serviceCollection.AddSingleton<SmartRatingService>();
        serviceCollection.AddHostedService<LibraryListener>();
    }
}

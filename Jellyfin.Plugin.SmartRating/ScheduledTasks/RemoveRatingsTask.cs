using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.SmartRating.Services;
using MediaBrowser.Model.Tasks;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.SmartRating.ScheduledTasks;

/// <summary>
/// Retire toutes les classifications écrites par le plugin (à lancer avant de le désinstaller).
/// </summary>
public sealed class RemoveRatingsTask : IScheduledTask
{
    private readonly SmartRatingService _service;
    private readonly ILogger<RemoveRatingsTask> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="RemoveRatingsTask"/> class.
    /// </summary>
    /// <param name="service">Service de calcul.</param>
    /// <param name="logger">Logger.</param>
    public RemoveRatingsTask(SmartRatingService service, ILogger<RemoveRatingsTask> logger)
    {
        _service = service;
        _logger = logger;
    }

    /// <inheritdoc />
    public string Name => "Supprimer les classifications calculées";

    /// <inheritdoc />
    public string Key => "SmartRatingRemove";

    /// <inheritdoc />
    public string Description => "Retire les classifications écrites par Smart Rating (les saisies manuelles sont conservées). À lancer avant de désinstaller le plugin.";

    /// <inheritdoc />
    public string Category => "Smart Rating";

    /// <inheritdoc />
    public async Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken)
    {
        var removed = await _service.RemoveAllAsync(progress, cancellationToken).ConfigureAwait(false);
        _logger.LogInformation("Smart Rating : {Count} classification(s) retirée(s)", removed);
    }

    /// <inheritdoc />
    public IEnumerable<TaskTriggerInfo> GetDefaultTriggers() => [];
}

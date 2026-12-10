using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Data.Enums;
using Jellyfin.Plugin.SmartRating.Services;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Tasks;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.SmartRating.ScheduledTasks;

/// <summary>
/// Recalcule la classification de tous les films et séries.
/// </summary>
public sealed class RecalculateRatingsTask : IScheduledTask
{
    private readonly ILibraryManager _libraryManager;
    private readonly SmartRatingService _service;
    private readonly TmdbCertificationClient _tmdb;
    private readonly ILogger<RecalculateRatingsTask> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="RecalculateRatingsTask"/> class.
    /// </summary>
    /// <param name="libraryManager">Library manager.</param>
    /// <param name="service">Service de calcul.</param>
    /// <param name="tmdb">Client TMDB.</param>
    /// <param name="logger">Logger.</param>
    public RecalculateRatingsTask(ILibraryManager libraryManager, SmartRatingService service, TmdbCertificationClient tmdb, ILogger<RecalculateRatingsTask> logger)
    {
        _libraryManager = libraryManager;
        _service = service;
        _tmdb = tmdb;
        _logger = logger;
    }

    /// <inheritdoc />
    public string Name => "Recalculer les classifications parentales";

    /// <inheritdoc />
    public string Key => "SmartRatingRecalculate";

    /// <inheritdoc />
    public string Description => "Calcule l'âge minimum de chaque film et série à partir des classifications de plusieurs pays (TMDB).";

    /// <inheritdoc />
    public string Category => "Smart Rating";

    /// <inheritdoc />
    public async Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken)
    {
        _tmdb.ClearCache();

        var items = _libraryManager.GetItemList(new InternalItemsQuery
        {
            IncludeItemTypes = [BaseItemKind.Movie, BaseItemKind.Series],
            Recursive = true,
            IsVirtualItem = false
        });

        var counts = new Dictionary<ProcessOutcome, int>();
        for (var i = 0; i < items.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ProcessOutcome outcome;
            try
            {
                outcome = await _service.ProcessAsync(items[i], cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Erreur sur {Name}", items[i].Name);
                continue;
            }

            if (outcome == ProcessOutcome.NotConfigured)
            {
                _logger.LogError("Aucune clé API TMDB configurée : renseignez-la dans la page du plugin Smart Rating");
                return;
            }

            counts[outcome] = counts.GetValueOrDefault(outcome) + 1;
            progress.Report(100.0 * (i + 1) / items.Count);
        }

        var summary = string.Join(", ", counts.Select(kv => $"{kv.Key}={kv.Value}"));
        if (Plugin.Instance?.Configuration.DryRun == true)
        {
            _logger.LogInformation("Smart Rating terminé (simulation, rien n'a été modifié) : {Summary}", summary);
        }
        else
        {
            _logger.LogInformation("Smart Rating terminé : {Summary}", summary);
        }
    }

    /// <inheritdoc />
    public IEnumerable<TaskTriggerInfo> GetDefaultTriggers()
    {
        // Chaque nuit à 3 h (les nouveaux ajouts sont traités au fil de l'eau par LibraryListener).
        yield return new TaskTriggerInfo
        {
            Type = TaskTriggerInfoType.DailyTrigger,
            TimeOfDayTicks = TimeSpan.FromHours(3).Ticks
        };
    }
}

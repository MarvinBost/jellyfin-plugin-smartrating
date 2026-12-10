using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Jellyfin.Plugin.SmartRating.Services;
using MediaBrowser.Controller.Library;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.SmartRating;

/// <summary>
/// Écoute les mises à jour de la bibliothèque et recalcule la classification
/// des films et séries dont les métadonnées viennent d'être actualisées.
/// </summary>
public sealed class LibraryListener : IHostedService, IDisposable
{
    private readonly ILibraryManager _libraryManager;
    private readonly SmartRatingService _service;
    private readonly ILogger<LibraryListener> _logger;
    private readonly Channel<Guid> _queue = Channel.CreateUnbounded<Guid>();
    private readonly ConcurrentDictionary<Guid, byte> _pending = new();
    private readonly CancellationTokenSource _cts = new();
    private Task? _worker;

    /// <summary>
    /// Initializes a new instance of the <see cref="LibraryListener"/> class.
    /// </summary>
    /// <param name="libraryManager">Library manager.</param>
    /// <param name="service">Service de calcul.</param>
    /// <param name="logger">Logger.</param>
    public LibraryListener(ILibraryManager libraryManager, SmartRatingService service, ILogger<LibraryListener> logger)
    {
        _libraryManager = libraryManager;
        _service = service;
        _logger = logger;
    }

    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken)
    {
        _libraryManager.ItemUpdated += OnItemChanged;
        _worker = Task.Run(() => WorkAsync(_cts.Token), CancellationToken.None);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        _libraryManager.ItemUpdated -= OnItemChanged;
        _queue.Writer.TryComplete();
        await _cts.CancelAsync().ConfigureAwait(false);
        if (_worker is not null)
        {
            try
            {
                await _worker.WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // arrêt normal
            }
        }
    }

    /// <inheritdoc />
    public void Dispose() => _cts.Dispose();

    private void OnItemChanged(object? sender, ItemChangeEventArgs e)
    {
        if (Plugin.Instance?.Configuration.Enabled != true || !SmartRatingService.IsSupported(e.Item))
        {
            return;
        }

        // Modification faite par le plugin lui-même : inutile de recalculer.
        if (_service.IsOwnUpdate(e.Item.Id))
        {
            return;
        }

        // Dédoublonnage : un scan déclenche souvent plusieurs événements pour le même élément.
        if (_pending.TryAdd(e.Item.Id, 0))
        {
            _queue.Writer.TryWrite(e.Item.Id);
        }
    }

    private async Task WorkAsync(CancellationToken cancellationToken)
    {
        await foreach (var id in _queue.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
        {
            // Laisse le temps aux autres fournisseurs de métadonnées de terminer.
            await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken).ConfigureAwait(false);
            _pending.TryRemove(id, out _);

            try
            {
                var item = _libraryManager.GetItemById(id);
                if (item is not null)
                {
                    await _service.ProcessAsync(item, cancellationToken).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur lors du calcul de la classification de {Id}", id);
            }
        }
    }
}

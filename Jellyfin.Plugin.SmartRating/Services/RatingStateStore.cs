using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.SmartRating.Services;

/// <summary>
/// Mémorise la valeur que le plugin a écrite pour chaque élément.
/// Permet de distinguer une classification posée par le plugin d'une saisie manuelle.
/// </summary>
public sealed class RatingStateStore
{
    private readonly object _lock = new();
    private readonly ILogger<RatingStateStore> _logger;
    private Dictionary<Guid, string>? _state;

    /// <summary>
    /// Initializes a new instance of the <see cref="RatingStateStore"/> class.
    /// </summary>
    /// <param name="logger">Logger.</param>
    public RatingStateStore(ILogger<RatingStateStore> logger)
    {
        _logger = logger;
    }

    private static string FilePath
    {
        get
        {
            var dir = Plugin.Instance?.DataFolderPath ?? AppContext.BaseDirectory;
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, "written-ratings.json");
        }
    }

    /// <summary>Valeur écrite par le plugin pour cet élément, ou null.</summary>
    /// <param name="itemId">Identifiant de l'élément.</param>
    /// <returns>La valeur.</returns>
    public string? Get(Guid itemId)
    {
        lock (_lock)
        {
            return Load().TryGetValue(itemId, out var v) ? v : null;
        }
    }

    /// <summary>Enregistre (ou supprime si null) la valeur écrite pour cet élément.</summary>
    /// <param name="itemId">Identifiant de l'élément.</param>
    /// <param name="value">Valeur écrite.</param>
    public void Set(Guid itemId, string? value)
    {
        lock (_lock)
        {
            var state = Load();
            if (value is null)
            {
                if (!state.Remove(itemId))
                {
                    return;
                }
            }
            else
            {
                if (state.TryGetValue(itemId, out var existing) && existing == value)
                {
                    return;
                }

                state[itemId] = value;
            }

            Save(state);
        }
    }

    /// <summary>Tous les éléments modifiés par le plugin.</summary>
    /// <returns>Copie de l'état.</returns>
    public Dictionary<Guid, string> GetAll()
    {
        lock (_lock)
        {
            return new Dictionary<Guid, string>(Load());
        }
    }

    private Dictionary<Guid, string> Load()
    {
        if (_state is not null)
        {
            return _state;
        }

        try
        {
            var path = FilePath;
            _state = File.Exists(path)
                ? JsonSerializer.Deserialize<Dictionary<Guid, string>>(File.ReadAllText(path)) ?? new()
                : new();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            _logger.LogError(ex, "Impossible de lire l'état du plugin, il repart de zéro");
            _state = new();
        }

        return _state;
    }

    private void Save(Dictionary<Guid, string> state)
    {
        try
        {
            var path = FilePath;
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(state));
            File.Move(tmp, path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogError(ex, "Impossible d'enregistrer l'état du plugin");
        }
    }
}

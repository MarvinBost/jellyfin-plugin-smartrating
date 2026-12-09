using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using MediaBrowser.Common.Configuration;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.SmartRating.Services;

/// <summary>
/// Mémorise la valeur que le plugin a écrite pour chaque élément.
/// Permet de distinguer une classification posée par le plugin d'une saisie manuelle.
/// </summary>
public sealed class RatingStateStore
{
    private const string LegacyFileName = "written-ratings.json";

    private readonly object _lock = new();
    private readonly ILogger<RatingStateStore> _logger;
    private readonly IApplicationPaths _paths;
    private Dictionary<Guid, string>? _state;

    /// <summary>
    /// Initializes a new instance of the <see cref="RatingStateStore"/> class.
    /// </summary>
    /// <param name="paths">Chemins de l'application.</param>
    /// <param name="logger">Logger.</param>
    public RatingStateStore(IApplicationPaths paths, ILogger<RatingStateStore> logger)
    {
        _paths = paths;
        _logger = logger;
    }

    // plugins/configurations/ ne dépend pas de la version du plugin, contrairement à
    // DataFolderPath (plugins/Jellyfin.Plugin.SmartRating_<version>/) : l'état survit aux mises à jour.
    private string FilePath
    {
        get
        {
            var dir = _paths.PluginConfigurationsPath;
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, "Jellyfin.Plugin.SmartRating.state.json");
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
            if (File.Exists(path))
            {
                _state = JsonSerializer.Deserialize<Dictionary<Guid, string>>(File.ReadAllText(path)) ?? new();
            }
            else
            {
                _state = ImportLegacyState();
                if (_state.Count > 0)
                {
                    Save(_state);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            _logger.LogError(ex, "Impossible de lire l'état du plugin, il repart de zéro");
            _state = new();
        }

        return _state;
    }

    /// <summary>
    /// Reprend l'état de la version 1.0.0, enregistré dans plugins/Jellyfin.Plugin.SmartRating*/written-ratings.json.
    /// En cas de plusieurs dossiers, le fichier le plus récent l'emporte.
    /// </summary>
    private Dictionary<Guid, string> ImportLegacyState()
    {
        var merged = new Dictionary<Guid, string>();
        var pluginsPath = _paths.PluginsPath;
        if (!Directory.Exists(pluginsPath))
        {
            return merged;
        }

        var files = Directory.EnumerateDirectories(pluginsPath, "Jellyfin.Plugin.SmartRating*")
            .Select(d => Path.Combine(d, LegacyFileName))
            .Where(File.Exists)
            .OrderBy(File.GetLastWriteTimeUtc);

        foreach (var file in files)
        {
            try
            {
                var data = JsonSerializer.Deserialize<Dictionary<Guid, string>>(File.ReadAllText(file));
                foreach (var (id, value) in data ?? new())
                {
                    merged[id] = value;
                }

                _logger.LogInformation("État Smart Rating repris depuis {File} ({Count} éléments)", file, data?.Count ?? 0);
            }
            catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
            {
                _logger.LogWarning(ex, "Ancien état illisible : {File}", file);
            }
        }

        return merged;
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

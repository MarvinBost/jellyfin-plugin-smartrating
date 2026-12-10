using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.SmartRating.Configuration;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Globalization;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.SmartRating.Services;

/// <summary>
/// Issue du traitement d'un élément.
/// </summary>
public enum ProcessOutcome
{
    /// <summary>Type non concerné (ni film ni série).</summary>
    NotApplicable,

    /// <summary>Plugin non configuré (pas de clé TMDB).</summary>
    NotConfigured,

    /// <summary>Pas d'identifiant TMDB.</summary>
    NoTmdbId,

    /// <summary>Pas assez de classifications.</summary>
    NoData,

    /// <summary>Classification saisie manuellement, conservée.</summary>
    ManualKept,

    /// <summary>Déjà à jour.</summary>
    Unchanged,

    /// <summary>Classification mise à jour.</summary>
    Updated,

    /// <summary>Mode simulation : la classification aurait été mise à jour.</summary>
    WouldUpdate,

    /// <summary>Bibliothèque non sélectionnée : élément ignoré.</summary>
    Excluded,

    /// <summary>Bibliothèque non sélectionnée : la classification écrite précédemment a été retirée.</summary>
    Removed
}

/// <summary>
/// Calcule et applique la classification d'un film ou d'une série.
/// </summary>
public sealed class SmartRatingService
{
    private readonly ILibraryManager _libraryManager;
    private readonly ILocalizationManager _localization;
    private readonly TmdbCertificationClient _tmdb;
    private readonly RatingStateStore _state;
    private readonly ILogger<SmartRatingService> _logger;
    private static readonly TimeSpan _ownUpdateWindow = TimeSpan.FromSeconds(30);
    private readonly SemaphoreSlim _writeLock = new(1);
    private readonly ConcurrentDictionary<Guid, DateTime> _ownWrites = new();
    private (string Text, KeywordRules Rules)? _keywordRulesCache;

    /// <summary>
    /// Initializes a new instance of the <see cref="SmartRatingService"/> class.
    /// </summary>
    /// <param name="libraryManager">Library manager.</param>
    /// <param name="localization">Localization manager.</param>
    /// <param name="tmdb">Client TMDB.</param>
    /// <param name="state">État du plugin.</param>
    /// <param name="logger">Logger.</param>
    public SmartRatingService(
        ILibraryManager libraryManager,
        ILocalizationManager localization,
        TmdbCertificationClient tmdb,
        RatingStateStore state,
        ILogger<SmartRatingService> logger)
    {
        _libraryManager = libraryManager;
        _localization = localization;
        _tmdb = tmdb;
        _state = state;
        _logger = logger;
    }

    private static PluginConfiguration Config => Plugin.Instance?.Configuration ?? new PluginConfiguration();

    /// <summary>
    /// Indique si l'élément est concerné par le plugin.
    /// </summary>
    /// <param name="item">Élément.</param>
    /// <returns>True pour un film ou une série.</returns>
    public static bool IsSupported(BaseItem item) => item is Movie or Series;

    /// <summary>
    /// Indique si la dernière modification de l'élément vient du plugin lui-même (il y a moins de 30 secondes).
    /// Évite de recalculer un élément juste parce que le plugin vient de l'enregistrer.
    /// </summary>
    /// <param name="id">Identifiant de l'élément.</param>
    /// <returns>True si l'événement de modification a été provoqué par le plugin.</returns>
    public bool IsOwnUpdate(Guid id)
    {
        if (!_ownWrites.TryGetValue(id, out var at))
        {
            return false;
        }

        if (DateTime.UtcNow - at <= _ownUpdateWindow)
        {
            return true;
        }

        _ownWrites.TryRemove(id, out _);
        return false;
    }

    /// <summary>
    /// Traite un élément.
    /// </summary>
    /// <param name="item">Film ou série.</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    /// <returns>Le résultat.</returns>
    public async Task<ProcessOutcome> ProcessAsync(BaseItem item, CancellationToken cancellationToken)
    {
        if (!IsSupported(item))
        {
            return ProcessOutcome.NotApplicable;
        }

        var config = Config;
        var written = _state.Get(item.Id);

        if (!IsInSelectedLibraries(item, config))
        {
            // Bibliothèque désélectionnée : on rend l'élément dans son état d'origine.
            if (written is not null && string.Equals(item.CustomRating, written, StringComparison.Ordinal))
            {
                if (config.DryRun)
                {
                    _logger.LogInformation("{Name} : [simulation] bibliothèque non sélectionnée, la classification calculée serait retirée", item.Name);
                    return ProcessOutcome.Excluded;
                }

                await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
                try
                {
                    _logger.LogInformation("{Name} : bibliothèque non sélectionnée, classification calculée retirée", item.Name);
                    await ApplyAsync(item, null, false, cancellationToken).ConfigureAwait(false);
                    _state.Set(item.Id, null);
                }
                finally
                {
                    _writeLock.Release();
                }

                return ProcessOutcome.Removed;
            }

            return ProcessOutcome.Excluded;
        }

        if (string.IsNullOrWhiteSpace(config.TmdbApiKey))
        {
            return ProcessOutcome.NotConfigured;
        }
        if (config.RespectManualRatings
            && !string.IsNullOrEmpty(item.CustomRating)
            && !string.Equals(item.CustomRating, written, StringComparison.Ordinal))
        {
            _logger.LogDebug("{Name} : classification manuelle « {Rating} » conservée", item.Name, item.CustomRating);

            // La fiche ne doit plus afficher l'âge calculé : on remet la classification officielle d'origine.
            if (_state.GetBackup(item.Id) is not null && !config.DryRun)
            {
                await RestoreOfficialRatingAsync(item, cancellationToken).ConfigureAwait(false);
            }

            return ProcessOutcome.ManualKept;
        }

        var tmdbId = item.GetProviderId(MetadataProvider.Tmdb);
        if (string.IsNullOrEmpty(tmdbId))
        {
            return ProcessOutcome.NoTmdbId;
        }

        var apiKey = config.TmdbApiKey.Trim();
        var all = item is Series
            ? await _tmdb.GetSeriesCertificationsAsync(tmdbId, apiKey, cancellationToken).ConfigureAwait(false)
            : await _tmdb.GetMovieCertificationsAsync(tmdbId, apiKey, cancellationToken).ConfigureAwait(false);
        if (all is null)
        {
            return ProcessOutcome.NoData;
        }

        var countries = ParseCountries(config.Countries);
        var selected = all
            .Where(kv => countries.Contains(kv.Key, StringComparer.OrdinalIgnoreCase))
            .ToDictionary(kv => kv.Key.ToUpperInvariant(), kv => kv.Value);

        var levels = GetLevels();
        var result = RatingCalculator.Compute(selected, ResolveAge, levels, config.Strategy, config.MinimumCountries);
        var found = string.Join(", ", selected.Select(kv => $"{kv.Key}={kv.Value}"));
        var fallback = false;

        // Film peu diffusé : les pays choisis ne suffisent pas, on prend tous ceux que TMDB connaît.
        if (result is null && config.FallbackToAllCountries && all.Count > selected.Count)
        {
            var everywhere = all.ToDictionary(kv => kv.Key.ToUpperInvariant(), kv => kv.Value);
            result = RatingCalculator.Compute(everywhere, ResolveAge, levels, config.Strategy, config.MinimumCountries);
            fallback = result is not null;
            if (!fallback)
            {
                found = string.Join(", ", everywhere.Select(kv => $"{kv.Key}={kv.Value}"));
            }
        }

        // Âge de départ : celui des pays, sinon (pas assez de pays) la classification officielle actuelle.
        // Si la fiche affiche l'âge calculé, la vraie classification officielle est dans la sauvegarde.
        var backup = _state.GetBackup(item.Id);
        var official = backup is not null ? backup.OfficialRating : item.OfficialRating;

        int? baseAge = result?.FinalAge;
        var detail = result is null
            ? $"{found} (pas assez de pays, classification officielle : {official ?? "aucune"})"
            : (fallback ? "tous pays : " : string.Empty) + result.Describe();
        if (baseAge is null && !string.IsNullOrEmpty(official))
        {
            baseAge = _localization.GetRatingScore(official, item.GetPreferredMetadataCountryCode())?.Score;
        }

        // Règles par mots-clés : ne peuvent que relever l'âge.
        var finalAge = baseAge;
        var keywordMatch = config.KeywordMode == KeywordRulesMode.Disabled ? null : GetKeywordRules(config).Evaluate(item.Tags);
        if (keywordMatch is not null && (baseAge is null || keywordMatch.Age > baseAge.Value))
        {
            var raised = RatingCalculator.SnapUp(keywordMatch.Age, levels);
            if (config.KeywordMode == KeywordRulesMode.Apply)
            {
                finalAge = raised;
                detail += $" ; mot-clé « {keywordMatch.Keyword} » -> {raised}";
            }
            else
            {
                _logger.LogInformation(
                    "{Name} : [simulation] le mot-clé « {Keyword} » ferait passer l'âge de {From} à {To}",
                    item.Name,
                    keywordMatch.Keyword,
                    baseAge?.ToString(CultureInfo.InvariantCulture) ?? "aucun",
                    raised);
            }
        }

        // Rien de calculé par les pays et aucun mot-clé appliqué : on garde la classification officielle.
        if (result is null && finalAge == baseAge)
        {
            if (config.DryRun)
            {
                _logger.LogInformation("{Name} : [simulation] pas assez de classifications ({Found}), classification officielle conservée", item.Name, found);
                return ProcessOutcome.NoData;
            }

            _logger.LogInformation("{Name} : pas assez de classifications ({Found})", item.Name, found);

            // Une valeur écrite auparavant (ex. par une règle depuis retirée) ne doit pas rester figée.
            if (written is not null && string.Equals(item.CustomRating, written, StringComparison.Ordinal))
            {
                await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
                try
                {
                    await ApplyAsync(item, null, false, cancellationToken).ConfigureAwait(false);
                    _state.Set(item.Id, null);
                }
                finally
                {
                    _writeLock.Release();
                }

                return ProcessOutcome.Removed;
            }

            return ProcessOutcome.NoData;
        }

        if (finalAge is null)
        {
            return ProcessOutcome.NoData;
        }

        var ratingString = finalAge.Value.ToString(CultureInfo.InvariantCulture);
        if (string.Equals(item.CustomRating, ratingString, StringComparison.Ordinal)
            && !NeedsOfficialSync(item, ratingString, config.ShowOnDetails))
        {
            _state.Set(item.Id, ratingString);
            return ProcessOutcome.Unchanged;
        }

        // Âge actuellement appliqué : celui écrit par le plugin, sinon la classification officielle.
        var previous = !string.IsNullOrEmpty(item.CustomRating) ? item.CustomRating : official ?? "aucune";
        if (config.DryRun)
        {
            if (!string.Equals(previous, ratingString, StringComparison.Ordinal))
            {
                _logger.LogInformation("{Name} : [simulation] {Previous} -> {Rating} ({Detail})", item.Name, previous, ratingString, detail);
                return ProcessOutcome.WouldUpdate;
            }

            return ProcessOutcome.Unchanged;
        }

        await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _logger.LogInformation("{Name} : {Previous} -> {Rating} ({Detail})", item.Name, previous, ratingString, detail);
            await ApplyAsync(item, ratingString, config.ShowOnDetails, cancellationToken).ConfigureAwait(false);
            _state.Set(item.Id, ratingString);
        }
        finally
        {
            _writeLock.Release();
        }

        return ProcessOutcome.Updated;
    }

    /// <summary>
    /// Retire toutes les classifications écrites par le plugin (sauf celles modifiées depuis à la main).
    /// </summary>
    /// <param name="progress">Progression.</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    /// <returns>Nombre d'éléments remis à zéro.</returns>
    public async Task<int> RemoveAllAsync(IProgress<double> progress, CancellationToken cancellationToken)
    {
        var all = _state.GetAll();
        var done = 0;
        var removed = 0;
        foreach (var (id, value) in all)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var item = _libraryManager.GetItemById(id);
            if (item is not null && string.Equals(item.CustomRating, value, StringComparison.Ordinal))
            {
                await ApplyAsync(item, null, false, cancellationToken).ConfigureAwait(false);
                removed++;
            }

            _state.Set(id, null);
            progress.Report(100.0 * ++done / Math.Max(1, all.Count));
        }

        // Classifications officielles encore remplacées (ex. éléments passés en saisie manuelle).
        foreach (var id in _state.GetBackupIds())
        {
            cancellationToken.ThrowIfCancellationRequested();
            var item = _libraryManager.GetItemById(id);
            if (item is null)
            {
                _state.SetBackup(id, null);
                continue;
            }

            await RestoreOfficialRatingAsync(item, cancellationToken).ConfigureAwait(false);
        }

        return removed;
    }

    private bool NeedsOfficialSync(BaseItem item, string rating, bool showOnDetails)
    {
        if (showOnDetails)
        {
            return !string.Equals(item.OfficialRating, DisplayText(item, rating), StringComparison.Ordinal)
                || !(item.LockedFields ?? []).Contains(MetadataField.OfficialRating);
        }

        return _state.GetBackup(item.Id) is not null;
    }

    /// <summary>
    /// Affiche l'âge calculé dans la classification officielle (champ verrouillé), ou rétablit la valeur d'origine.
    /// </summary>
    private void SyncOfficialRating(BaseItem item, string? rating, bool showOnDetails)
    {
        var backup = _state.GetBackup(item.Id);
        var locked = item.LockedFields ?? [];

        if (rating is not null && showOnDetails)
        {
            if (backup is null)
            {
                _state.SetBackup(item.Id, new OfficialRatingBackup(item.OfficialRating, locked.Contains(MetadataField.OfficialRating)));
            }

            item.OfficialRating = DisplayText(item, rating);
            if (!locked.Contains(MetadataField.OfficialRating))
            {
                item.LockedFields = [.. locked, MetadataField.OfficialRating];
            }
        }
        else if (backup is not null)
        {
            item.OfficialRating = backup.OfficialRating;
            if (!backup.WasLocked)
            {
                item.LockedFields = locked.Where(f => f != MetadataField.OfficialRating).ToArray();
            }

            _state.SetBackup(item.Id, null);
        }
    }

    /// <summary>
    /// Texte affiché sur la fiche : libellé du pays de la bibliothèque (« -12 », « PG-13 »...) ou âge en chiffre.
    /// </summary>
    private static string DisplayText(BaseItem item, string rating)
    {
        if (!Config.UseCountryLabels
            || !int.TryParse(rating, NumberStyles.Integer, CultureInfo.InvariantCulture, out var age))
        {
            return rating;
        }

        return RatingLabels.For(age, item.GetPreferredMetadataCountryCode());
    }

    private async Task RestoreOfficialRatingAsync(BaseItem item, CancellationToken cancellationToken)
    {
        await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            SyncOfficialRating(item, null, false);
            item.OnMetadataChanged();
            _ownWrites[item.Id] = DateTime.UtcNow;
            await _libraryManager.UpdateItemAsync(item, item.GetParent(), ItemUpdateType.MetadataEdit, cancellationToken).ConfigureAwait(false);
            _logger.LogInformation("{Name} : classification officielle d'origine rétablie ({Rating})", item.Name, item.OfficialRating ?? "aucune");
        }
        finally
        {
            _writeLock.Release();
        }
    }

    private KeywordRules GetKeywordRules(PluginConfiguration config)
    {
        // Les règles ne sont relues que si le texte de la configuration a changé.
        var text = config.KeywordRules ?? string.Empty;
        var cached = _keywordRulesCache;
        if (cached is not null && string.Equals(cached.Value.Text, text, StringComparison.Ordinal))
        {
            return cached.Value.Rules;
        }

        var rules = KeywordRules.Parse(text);
        foreach (var error in rules.Errors)
        {
            _logger.LogWarning("Règle de mots-clés illisible, ignorée : « {Line} » (format attendu : « 16: mot-clé, autre mot-clé »)", error);
        }

        _keywordRulesCache = (text, rules);
        return rules;
    }

    private bool IsInSelectedLibraries(BaseItem item, PluginConfiguration config)
    {
        var selected = (config.LibraryIds ?? [])
            .Select(id => Guid.TryParse(id, out var g) ? g : Guid.Empty)
            .Where(g => g != Guid.Empty)
            .ToHashSet();

        if (selected.Count == 0)
        {
            return true; // aucune sélection = toutes les bibliothèques
        }

        return _libraryManager.GetCollectionFolders(item).Any(f => selected.Contains(f.Id));
    }

    private static HashSet<string> ParseCountries(string value) =>
        value.Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
             .Select(c => c.Equals("UK", StringComparison.OrdinalIgnoreCase) ? "GB" : c.ToUpperInvariant())
             .ToHashSet(StringComparer.OrdinalIgnoreCase);

    private int? ResolveAge(string certification, string country)
    {
        // Corrections du plugin d'abord (ex. PG australien), puis les tables de Jellyfin (US R = 17, FSK 16 = 16...).
        var corrected = CertificationTable.Lookup(certification, country);
        if (corrected is not null)
        {
            return corrected;
        }

        var score = _localization.GetRatingScore(certification, country.ToLowerInvariant());
        return score?.Score;
    }

    private int[] GetLevels()
    {
        // Paliers proposés dans le profil utilisateur (« Classification parentale maximale »).
        // Les valeurs spéciales (X = 1000...) sont ignorées.
        var levels = _localization.GetParentalRatings()
            .Select(r => r.RatingScore?.Score ?? r.Value ?? -1)
            .Where(s => s is >= 0 and < 100)
            .Distinct()
            .OrderBy(s => s)
            .ToArray();

        return levels.Length > 0 ? levels : [0, 6, 9, 10, 12, 13, 14, 16, 18];
    }

    private async Task ApplyAsync(BaseItem item, string? rating, bool showOnDetails, CancellationToken cancellationToken)
    {
        item.CustomRating = rating;
        SyncOfficialRating(item, rating, showOnDetails);

        // Recalcule InheritedParentalRatingValue, la valeur réellement filtrée en base.
        item.OnMetadataChanged();
        _ownWrites[item.Id] = DateTime.UtcNow;
        await _libraryManager.UpdateItemAsync(item, item.GetParent(), ItemUpdateType.MetadataEdit, cancellationToken).ConfigureAwait(false);

        // Les saisons et épisodes héritent de la classification personnalisée de la série :
        // il faut recalculer et enregistrer leur score pour que le filtrage en base suive.
        if (item is Series series)
        {
            foreach (var child in series.GetRecursiveChildren())
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (child.OnMetadataChanged() != ItemUpdateType.None)
                {
                    await child.UpdateToRepositoryAsync(ItemUpdateType.MetadataEdit, cancellationToken).ConfigureAwait(false);
                }
            }
        }
    }
}

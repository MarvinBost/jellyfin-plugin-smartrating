using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.SmartRating.Services;

/// <summary>
/// Récupère les certifications par pays depuis l'API TMDB.
/// </summary>
public sealed class TmdbCertificationClient : IDisposable
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromHours(12);

    private readonly HttpClient _http;
    private readonly ILogger<TmdbCertificationClient> _logger;
    private readonly ConcurrentDictionary<string, (DateTime Expires, Dictionary<string, string> Data)> _cache = new();
    private readonly SemaphoreSlim _throttle = new(4);

    /// <summary>
    /// Initializes a new instance of the <see cref="TmdbCertificationClient"/> class.
    /// </summary>
    /// <param name="logger">Logger.</param>
    public TmdbCertificationClient(ILogger<TmdbCertificationClient> logger)
    {
        _logger = logger;
        _http = new HttpClient { BaseAddress = new Uri("https://api.themoviedb.org/3/"), Timeout = TimeSpan.FromSeconds(20) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("Jellyfin-SmartRating/1.0");
    }

    /// <summary>
    /// Certifications d'un film (endpoint release_dates).
    /// Pour chaque pays, on garde la certification non vide la plus récente.
    /// </summary>
    /// <param name="tmdbId">Identifiant TMDB.</param>
    /// <param name="apiKey">Clé API.</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    /// <returns>Pays -> certification, ou null en cas d'erreur.</returns>
    public Task<Dictionary<string, string>?> GetMovieCertificationsAsync(string tmdbId, string apiKey, CancellationToken cancellationToken)
        => GetAsync($"movie/{tmdbId}/release_dates", apiKey, ParseMovie, cancellationToken);

    /// <summary>
    /// Certifications d'une série (endpoint content_ratings).
    /// </summary>
    /// <param name="tmdbId">Identifiant TMDB.</param>
    /// <param name="apiKey">Clé API.</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    /// <returns>Pays -> certification, ou null en cas d'erreur.</returns>
    public Task<Dictionary<string, string>?> GetSeriesCertificationsAsync(string tmdbId, string apiKey, CancellationToken cancellationToken)
        => GetAsync($"tv/{tmdbId}/content_ratings", apiKey, ParseSeries, cancellationToken);

    /// <summary>
    /// Vide le cache (utile avant un recalcul complet).
    /// </summary>
    public void ClearCache() => _cache.Clear();

    /// <inheritdoc />
    public void Dispose()
    {
        _http.Dispose();
        _throttle.Dispose();
    }

    internal static Dictionary<string, string> ParseMovie(JsonElement root)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!root.TryGetProperty("results", out var results))
        {
            return result;
        }

        foreach (var country in results.EnumerateArray())
        {
            var code = country.GetProperty("iso_3166_1").GetString();
            if (string.IsNullOrEmpty(code) || !country.TryGetProperty("release_dates", out var dates))
            {
                continue;
            }

            var best = dates.EnumerateArray()
                .Select(d => (
                    Cert: d.TryGetProperty("certification", out var c) ? c.GetString()?.Trim() : null,
                    Date: d.TryGetProperty("release_date", out var rd)
                          && DateTime.TryParse(rd.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dt)
                          ? dt : DateTime.MinValue))
                .Where(x => !string.IsNullOrEmpty(x.Cert))
                .OrderByDescending(x => x.Date)
                .Select(x => x.Cert)
                .FirstOrDefault();

            if (!string.IsNullOrEmpty(best))
            {
                result[code] = best;
            }
        }

        return result;
    }

    internal static Dictionary<string, string> ParseSeries(JsonElement root)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!root.TryGetProperty("results", out var results))
        {
            return result;
        }

        foreach (var country in results.EnumerateArray())
        {
            var code = country.GetProperty("iso_3166_1").GetString();
            var rating = country.TryGetProperty("rating", out var r) ? r.GetString()?.Trim() : null;
            if (!string.IsNullOrEmpty(code) && !string.IsNullOrEmpty(rating))
            {
                result[code] = rating;
            }
        }

        return result;
    }

    private async Task<Dictionary<string, string>?> GetAsync(
        string path,
        string apiKey,
        Func<JsonElement, Dictionary<string, string>> parse,
        CancellationToken cancellationToken)
    {
        if (_cache.TryGetValue(path, out var cached) && cached.Expires > DateTime.UtcNow)
        {
            return cached.Data;
        }

        // Clé v4 (jeton JWT long) -> en-tête Bearer ; clé v3 -> paramètre api_key.
        var isBearer = apiKey.Length > 40;
        using var request = new HttpRequestMessage(HttpMethod.Get, isBearer ? path : $"{path}?api_key={Uri.EscapeDataString(apiKey)}");
        if (isBearer)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        }

        await _throttle.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            using var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken).ConfigureAwait(false);
                return null;
            }

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("TMDB {Path} : HTTP {Status}", path, (int)response.StatusCode);
                return null;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
            var data = parse(doc.RootElement);
            _cache[path] = (DateTime.UtcNow.Add(CacheDuration), data);
            return data;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "Erreur lors de l'appel TMDB {Path}", path);
            return null;
        }
        finally
        {
            _throttle.Release();
        }
    }
}

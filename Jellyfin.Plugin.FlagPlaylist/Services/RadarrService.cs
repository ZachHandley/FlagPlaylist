using Jellyfin.Plugin.FlagPlaylist.Models;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.FlagPlaylist.Services;

/// <summary>
/// Radarr API service for movie management.
/// </summary>
public class RadarrService : ArrServiceBase
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RadarrService"/> class.
    /// </summary>
    public RadarrService(ArrInstanceConfig config, ILogger logger)
        : base(config, logger)
    {
    }

    /// <inheritdoc />
    public override bool CanHandle(BaseItem item) => item is Movie;

    /// <inheritdoc />
    public override async Task<ArrLookupResult?> LookupItemAsync(
        Dictionary<string, string> providerIds,
        string itemType,
        int? seasonNumber,
        int? episodeNumber,
        CancellationToken cancellationToken = default)
    {
        // Try TMDB ID first, then IMDB
        if (providerIds.TryGetValue("Tmdb", out var tmdbId))
        {
            var movies = await GetAsync<List<RadarrMovie>>($"api/v3/movie?tmdbId={tmdbId}", cancellationToken).ConfigureAwait(false);
            var movie = movies?.FirstOrDefault();
            if (movie != null)
            {
                return ToLookupResult(movie);
            }
        }

        if (providerIds.TryGetValue("Imdb", out var imdbId))
        {
            var movies = await GetAsync<List<RadarrMovie>>($"api/v3/movie?imdbId={imdbId}", cancellationToken).ConfigureAwait(false);
            var movie = movies?.FirstOrDefault();
            if (movie != null)
            {
                return ToLookupResult(movie);
            }
        }

        Logger.LogWarning("Could not find movie in Radarr instance {Instance} with providerIds: {ProviderIds}", Config.Name, string.Join(", ", providerIds));
        return null;
    }

    /// <inheritdoc />
    public override async Task<bool> BlacklistAndDeleteAsync(ArrLookupResult lookupResult, bool blacklist, CancellationToken cancellationToken = default)
    {
        if (blacklist)
        {
            // Get history to find download ID for blacklisting
            var history = await GetAsync<ArrHistoryResponse>(
                $"api/v3/history?movieId={lookupResult.ArrId}&eventType=grabbed&sortKey=date&sortDirection=descending",
                cancellationToken).ConfigureAwait(false);

            var downloadId = history?.Records.FirstOrDefault(r => !string.IsNullOrEmpty(r.DownloadId))?.DownloadId;

            if (!string.IsNullOrEmpty(downloadId))
            {
                Logger.LogInformation("Blacklisting download {DownloadId} for movie {Title} on {Instance}", downloadId, lookupResult.Title, Config.Name);
                await PostAsync("api/v3/blocklist", new { downloadId }, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                Logger.LogWarning("No download ID found in history for movie {Title} on {Instance}, skipping blacklist", lookupResult.Title, Config.Name);
            }
        }

        // Delete all movie files
        foreach (var fileId in lookupResult.FileIds)
        {
            Logger.LogInformation("Deleting movie file {FileId} for {Title} on {Instance}", fileId, lookupResult.Title, Config.Name);
            var deleted = await DeleteAsync($"api/v3/moviefile/{fileId}", cancellationToken).ConfigureAwait(false);
            if (!deleted)
            {
                Logger.LogError("Failed to delete movie file {FileId} on {Instance}", fileId, Config.Name);
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc />
    public override async Task<bool> SearchForReplacementAsync(
        ArrLookupResult lookupResult,
        string itemType,
        int? seasonNumber,
        int? episodeNumber,
        CancellationToken cancellationToken = default)
    {
        Logger.LogInformation("Triggering search for movie {Title} (ID: {ArrId}) on {Instance}", lookupResult.Title, lookupResult.ArrId, Config.Name);

        return await PostAsync("api/v3/command", new ArrCommandRequest
        {
            Name = "MoviesSearch",
            MovieIds = new List<int> { lookupResult.ArrId }
        }, cancellationToken).ConfigureAwait(false);
    }

    private static ArrLookupResult ToLookupResult(RadarrMovie movie)
    {
        var result = new ArrLookupResult
        {
            ArrId = movie.Id,
            Title = movie.Title,
            HasFile = movie.HasFile
        };

        if (movie.MovieFile != null)
        {
            result.FileIds.Add(movie.MovieFile.Id);
        }

        return result;
    }
}

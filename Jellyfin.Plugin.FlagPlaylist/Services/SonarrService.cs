using Jellyfin.Plugin.FlagPlaylist.Models;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.FlagPlaylist.Services;

/// <summary>
/// Sonarr API service for TV show/episode management.
/// </summary>
public class SonarrService : ArrServiceBase
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SonarrService"/> class.
    /// </summary>
    public SonarrService(ArrInstanceConfig config, ILogger logger)
        : base(config, logger)
    {
    }

    /// <inheritdoc />
    public override bool CanHandle(BaseItem item) => item is Episode or Series or Season;

    /// <inheritdoc />
    public override async Task<ArrLookupResult?> LookupItemAsync(
        Dictionary<string, string> providerIds,
        string itemType,
        int? seasonNumber,
        int? episodeNumber,
        CancellationToken cancellationToken = default)
    {
        // Look up series by TVDB ID
        if (!providerIds.TryGetValue("Tvdb", out var tvdbId))
        {
            Logger.LogWarning("No TVDB ID found for item lookup on {Instance}", Config.Name);
            return null;
        }

        var allSeries = await GetAsync<List<SonarrSeries>>("api/v3/series", cancellationToken).ConfigureAwait(false);
        var series = allSeries?.FirstOrDefault(s =>
        {
            // Sonarr doesn't have a direct tvdbId query param, so we need to check all series
            // We'll use the lookup endpoint instead
            return false;
        });

        // Use lookup endpoint for TVDB matching
        var lookupResults = await GetAsync<List<SonarrSeries>>($"api/v3/series/lookup?term=tvdb:{tvdbId}", cancellationToken).ConfigureAwait(false);

        if (lookupResults == null || lookupResults.Count == 0)
        {
            Logger.LogWarning("Could not find series with TVDB ID {TvdbId} on {Instance}", tvdbId, Config.Name);
            return null;
        }

        // The lookup returns potential matches - we need to find the one that's actually in the library
        // Get all series and match by title from lookup
        allSeries ??= await GetAsync<List<SonarrSeries>>("api/v3/series", cancellationToken).ConfigureAwait(false);
        if (allSeries == null)
        {
            return null;
        }

        // Match by finding the series in our library
        var lookupTitle = lookupResults[0].Title;
        series = allSeries.FirstOrDefault(s => s.Title.Equals(lookupTitle, StringComparison.OrdinalIgnoreCase))
                 ?? allSeries.FirstOrDefault(s => s.Id == lookupResults[0].Id);

        if (series == null)
        {
            Logger.LogWarning("Series {Title} (TVDB: {TvdbId}) found via lookup but not in Sonarr library on {Instance}", lookupTitle, tvdbId, Config.Name);
            return null;
        }

        // If flagging a specific episode, find it
        if (itemType == nameof(Episode) && seasonNumber.HasValue && episodeNumber.HasValue)
        {
            return await LookupEpisodeAsync(series, seasonNumber.Value, episodeNumber.Value, cancellationToken).ConfigureAwait(false);
        }

        // If flagging a whole series or season, return series-level result
        return new ArrLookupResult
        {
            ArrId = series.Id,
            Title = series.Title,
            HasFile = true
        };
    }

    /// <inheritdoc />
    public override async Task<bool> BlacklistAndDeleteAsync(ArrLookupResult lookupResult, bool blacklist, CancellationToken cancellationToken = default)
    {
        if (blacklist)
        {
            var history = await GetAsync<ArrHistoryResponse>(
                $"api/v3/history?seriesId={lookupResult.ArrId}&eventType=grabbed&sortKey=date&sortDirection=descending",
                cancellationToken).ConfigureAwait(false);

            var downloadId = history?.Records.FirstOrDefault(r => !string.IsNullOrEmpty(r.DownloadId))?.DownloadId;

            if (!string.IsNullOrEmpty(downloadId))
            {
                Logger.LogInformation("Blacklisting download {DownloadId} for {Title} on {Instance}", downloadId, lookupResult.Title, Config.Name);
                await PostAsync("api/v3/blocklist", new { downloadId }, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                Logger.LogWarning("No download ID found in history for {Title} on {Instance}, skipping blacklist", lookupResult.Title, Config.Name);
            }
        }

        // Delete episode file(s)
        foreach (var fileId in lookupResult.FileIds)
        {
            Logger.LogInformation("Deleting episode file {FileId} for {Title} on {Instance}", fileId, lookupResult.Title, Config.Name);
            var deleted = await DeleteAsync($"api/v3/episodefile/{fileId}", cancellationToken).ConfigureAwait(false);
            if (!deleted)
            {
                Logger.LogError("Failed to delete episode file {FileId} on {Instance}", fileId, Config.Name);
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
        // For episodes, search for specific episode. For series, search whole series.
        if (itemType == nameof(Episode) && lookupResult.FileIds.Count > 0)
        {
            // The ArrId for episodes is the episode ID in Sonarr
            Logger.LogInformation("Triggering episode search for {Title} on {Instance}", lookupResult.Title, Config.Name);

            // We stored the episode Sonarr ID in ArrId for episode lookups
            return await PostAsync("api/v3/command", new ArrCommandRequest
            {
                Name = "EpisodeSearch",
                EpisodeIds = new List<int> { lookupResult.ArrId }
            }, cancellationToken).ConfigureAwait(false);
        }

        Logger.LogInformation("Triggering series search for {Title} (ID: {ArrId}) on {Instance}", lookupResult.Title, lookupResult.ArrId, Config.Name);

        return await PostAsync("api/v3/command", new ArrCommandRequest
        {
            Name = "SeriesSearch",
            // SeriesSearch doesn't use episodeIds or movieIds - it uses seriesId in the command body
        }, cancellationToken).ConfigureAwait(false);
    }

    private async Task<ArrLookupResult?> LookupEpisodeAsync(SonarrSeries series, int seasonNumber, int episodeNumber, CancellationToken cancellationToken)
    {
        var episodes = await GetAsync<List<SonarrEpisode>>($"api/v3/episode?seriesId={series.Id}", cancellationToken).ConfigureAwait(false);
        var episode = episodes?.FirstOrDefault(e => e.SeasonNumber == seasonNumber && e.EpisodeNumber == episodeNumber);

        if (episode == null)
        {
            Logger.LogWarning("Could not find S{Season:D2}E{Episode:D2} of {Series} on {Instance}", seasonNumber, episodeNumber, series.Title, Config.Name);
            return null;
        }

        var result = new ArrLookupResult
        {
            ArrId = episode.Id,
            Title = $"{series.Title} S{seasonNumber:D2}E{episodeNumber:D2} - {episode.Title}",
            HasFile = episode.HasFile
        };

        if (episode.EpisodeFileId > 0)
        {
            result.FileIds.Add(episode.EpisodeFileId);
        }

        return result;
    }
}

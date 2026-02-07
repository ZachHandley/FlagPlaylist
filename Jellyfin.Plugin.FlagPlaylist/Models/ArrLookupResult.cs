using System.Text.Json.Serialization;

namespace Jellyfin.Plugin.FlagPlaylist.Models;

/// <summary>
/// Result of looking up an item in a *arr service.
/// </summary>
public class ArrLookupResult
{
    /// <summary>The *arr internal ID for this item.</summary>
    public int ArrId { get; set; }

    /// <summary>The file ID(s) to delete.</summary>
    public List<int> FileIds { get; set; } = new();

    /// <summary>Title as known by the *arr service.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Whether the item has files on disk.</summary>
    public bool HasFile { get; set; }
}

/// <summary>
/// Radarr movie response (subset of fields we need).
/// </summary>
public class RadarrMovie
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("hasFile")]
    public bool HasFile { get; set; }

    [JsonPropertyName("movieFile")]
    public RadarrMovieFile? MovieFile { get; set; }
}

/// <summary>
/// Radarr movie file response.
/// </summary>
public class RadarrMovieFile
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("movieId")]
    public int MovieId { get; set; }

    [JsonPropertyName("path")]
    public string Path { get; set; } = string.Empty;
}

/// <summary>
/// Sonarr series response.
/// </summary>
public class SonarrSeries
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;
}

/// <summary>
/// Sonarr episode response.
/// </summary>
public class SonarrEpisode
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("seasonNumber")]
    public int SeasonNumber { get; set; }

    [JsonPropertyName("episodeNumber")]
    public int EpisodeNumber { get; set; }

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("hasFile")]
    public bool HasFile { get; set; }

    [JsonPropertyName("episodeFileId")]
    public int EpisodeFileId { get; set; }
}

/// <summary>
/// *arr history record for finding download IDs to blacklist.
/// </summary>
public class ArrHistoryRecord
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("downloadId")]
    public string? DownloadId { get; set; }

    [JsonPropertyName("eventType")]
    public string EventType { get; set; } = string.Empty;
}

/// <summary>
/// Wrapper for *arr history API paged response.
/// </summary>
public class ArrHistoryResponse
{
    [JsonPropertyName("records")]
    public List<ArrHistoryRecord> Records { get; set; } = new();
}

/// <summary>
/// *arr command request body.
/// </summary>
public class ArrCommandRequest
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("movieIds")]
    public List<int>? MovieIds { get; set; }

    [JsonPropertyName("episodeIds")]
    public List<int>? EpisodeIds { get; set; }
}

namespace Jellyfin.Plugin.FlagPlaylist.Models;

/// <summary>
/// A media item flagged by a user as broken/corrupt.
/// </summary>
public class FlaggedItem
{
    /// <summary>Unique flag ID.</summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Jellyfin item ID.</summary>
    public Guid ItemId { get; set; }

    /// <summary>Display name of the media item.</summary>
    public string ItemName { get; set; } = string.Empty;

    /// <summary>Item type (Movie, Episode, Series).</summary>
    public string ItemType { get; set; } = string.Empty;

    /// <summary>Series name, if this is an episode.</summary>
    public string? SeriesName { get; set; }

    /// <summary>Season number, if this is an episode.</summary>
    public int? SeasonNumber { get; set; }

    /// <summary>Episode number, if this is an episode.</summary>
    public int? EpisodeNumber { get; set; }

    /// <summary>User ID who flagged this item.</summary>
    public Guid UserId { get; set; }

    /// <summary>Username who flagged this item.</summary>
    public string UserName { get; set; } = string.Empty;

    /// <summary>When the item was flagged.</summary>
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    /// <summary>Current status of the flag.</summary>
    public FlagAction Status { get; set; } = FlagAction.Pending;

    /// <summary>Provider IDs (TMDB, TVDB, IMDB, etc).</summary>
    public Dictionary<string, string> ProviderIds { get; set; } = new();

    /// <summary>When the flag was processed (approved/dismissed/auto-sent).</summary>
    public DateTime? ProcessedTimestamp { get; set; }

    /// <summary>Name of the *arr instance that handled this flag.</summary>
    public string? ArrInstanceName { get; set; }

    /// <summary>Error message if processing failed.</summary>
    public string? ErrorMessage { get; set; }
}

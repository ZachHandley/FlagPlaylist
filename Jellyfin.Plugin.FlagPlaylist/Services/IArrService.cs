using Jellyfin.Plugin.FlagPlaylist.Models;
using MediaBrowser.Controller.Entities;

namespace Jellyfin.Plugin.FlagPlaylist.Services;

/// <summary>
/// Interface for communicating with *arr services (Radarr, Sonarr, etc).
/// </summary>
public interface IArrService : IDisposable
{
    /// <summary>The configuration for this instance.</summary>
    ArrInstanceConfig Config { get; }

    /// <summary>Whether this service can handle the given item type.</summary>
    bool CanHandle(BaseItem item);

    /// <summary>Test the connection to the *arr service.</summary>
    Task<bool> TestConnectionAsync(CancellationToken cancellationToken = default);

    /// <summary>Look up an item in the *arr service by provider IDs.</summary>
    Task<ArrLookupResult?> LookupItemAsync(Dictionary<string, string> providerIds, string itemType, int? seasonNumber, int? episodeNumber, CancellationToken cancellationToken = default);

    /// <summary>Blacklist the release and delete the media file.</summary>
    Task<bool> BlacklistAndDeleteAsync(ArrLookupResult lookupResult, bool blacklist, CancellationToken cancellationToken = default);

    /// <summary>Trigger a search for a replacement download.</summary>
    Task<bool> SearchForReplacementAsync(ArrLookupResult lookupResult, string itemType, int? seasonNumber, int? episodeNumber, CancellationToken cancellationToken = default);
}

using Jellyfin.Data.Enums;
using Jellyfin.Plugin.FlagPlaylist.Models;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Playlists;
using MediaBrowser.Model.Playlists;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.FlagPlaylist.Services;

/// <summary>
/// Background service that monitors flag playlists for newly added items.
/// Creates per-user playlists on startup and polls on a configurable interval.
/// </summary>
public class PlaylistMonitorService : IHostedService, IDisposable
{
    private readonly ILogger<PlaylistMonitorService> _logger;
    private readonly IPlaylistManager _playlistManager;
    private readonly ILibraryManager _libraryManager;
    private readonly IUserManager _userManager;
    private readonly FlagStore _flagStore;
    private readonly ArrOrchestrator _orchestrator;
    private Timer? _timer;

    // Track which items we've already seen in playlists to detect new additions
    private readonly Dictionary<Guid, HashSet<Guid>> _knownPlaylistItems = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="PlaylistMonitorService"/> class.
    /// </summary>
    public PlaylistMonitorService(
        ILogger<PlaylistMonitorService> logger,
        IPlaylistManager playlistManager,
        ILibraryManager libraryManager,
        IUserManager userManager,
        FlagStore flagStore,
        ArrOrchestrator orchestrator)
    {
        _logger = logger;
        _playlistManager = playlistManager;
        _libraryManager = libraryManager;
        _userManager = userManager;
        _flagStore = flagStore;
        _orchestrator = orchestrator;
    }

    /// <inheritdoc />
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("FlagPlaylist monitor service starting");

        var config = Plugin.Instance?.Configuration;
        if (config == null)
        {
            _logger.LogWarning("Plugin configuration not available, monitor will not start");
            return;
        }

        // Create playlists for all users on startup
        await EnsureFlagPlaylistsAsync(cancellationToken).ConfigureAwait(false);

        // Initialize known items so we don't flag everything on first run
        InitializeKnownItems();

        // Start polling timer
        var intervalMs = Math.Max(config.PollIntervalMinutes, 1) * 60 * 1000;
        _timer = new Timer(OnTimerElapsed, null, intervalMs, intervalMs);

        _logger.LogInformation("FlagPlaylist monitor started with {Interval}min polling interval", config.PollIntervalMinutes);
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("FlagPlaylist monitor service stopping");
        _timer?.Change(Timeout.Infinite, 0);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _timer?.Dispose();
        GC.SuppressFinalize(this);
    }

    private async void OnTimerElapsed(object? state)
    {
        try
        {
            await PollPlaylistsAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during playlist polling");
        }
    }

    /// <summary>
    /// Create the flag playlist for every user who doesn't have one yet.
    /// </summary>
    private async Task EnsureFlagPlaylistsAsync(CancellationToken cancellationToken)
    {
        var config = Plugin.Instance?.Configuration;
        if (config == null)
        {
            return;
        }

        var playlistName = config.FlagPlaylistName;
        var users = _userManager.Users.ToList();

        foreach (var user in users)
        {
            try
            {
                var existingPlaylist = FindFlagPlaylist(user.Id, playlistName);
                if (existingPlaylist == null)
                {
                    _logger.LogInformation("Creating flag playlist '{PlaylistName}' for user {UserName}", playlistName, user.Username);

                    await _playlistManager.CreatePlaylist(new PlaylistCreationRequest
                    {
                        Name = playlistName,
                        UserId = user.Id,
                        MediaType = MediaType.Unknown
                    }).ConfigureAwait(false);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to create flag playlist for user {UserName}", user.Username);
            }
        }
    }

    /// <summary>
    /// Initialize the known items set so we don't treat existing playlist items as new flags.
    /// </summary>
    private void InitializeKnownItems()
    {
        var config = Plugin.Instance?.Configuration;
        if (config == null)
        {
            return;
        }

        var users = _userManager.Users.ToList();

        foreach (var user in users)
        {
            var playlist = FindFlagPlaylist(user.Id, config.FlagPlaylistName);
            if (playlist == null)
            {
                continue;
            }

            var items = GetPlaylistItems(playlist);
            _knownPlaylistItems[user.Id] = new HashSet<Guid>(items.Select(i => i.Id));
        }

        _logger.LogDebug("Initialized known items for {Count} users", _knownPlaylistItems.Count);
    }

    /// <summary>
    /// Poll all user playlists and process new items.
    /// </summary>
    private async Task PollPlaylistsAsync(CancellationToken cancellationToken)
    {
        var config = Plugin.Instance?.Configuration;
        if (config == null)
        {
            return;
        }

        // Also ensure new users get playlists
        await EnsureFlagPlaylistsAsync(cancellationToken).ConfigureAwait(false);

        var users = _userManager.Users.ToList();

        foreach (var user in users)
        {
            try
            {
                var playlist = FindFlagPlaylist(user.Id, config.FlagPlaylistName);
                if (playlist == null)
                {
                    continue;
                }

                var currentItems = GetPlaylistItems(playlist);
                var currentItemIds = new HashSet<Guid>(currentItems.Select(i => i.Id));

                if (!_knownPlaylistItems.TryGetValue(user.Id, out var knownIds))
                {
                    knownIds = new HashSet<Guid>();
                    _knownPlaylistItems[user.Id] = knownIds;
                }

                // Find newly added items
                var newItemIds = currentItemIds.Except(knownIds).ToList();

                foreach (var itemId in newItemIds)
                {
                    var item = _libraryManager.GetItemById(itemId);
                    if (item == null)
                    {
                        continue;
                    }

                    // Don't flag the same item twice if it's already pending
                    if (await _flagStore.IsItemFlaggedAsync(itemId).ConfigureAwait(false))
                    {
                        _logger.LogDebug("Item {ItemName} already flagged, skipping", item.Name);
                        knownIds.Add(itemId);
                        continue;
                    }

                    var flaggedItem = CreateFlaggedItem(item, user.Id, user.Username);
                    await _flagStore.AddFlagAsync(flaggedItem).ConfigureAwait(false);

                    _logger.LogInformation("New flag detected: {ItemName} by {UserName}", item.Name, user.Username);

                    if (config.AutoWebhookEnabled)
                    {
                        _ = Task.Run(async () =>
                        {
                            try
                            {
                                await _orchestrator.ProcessFlagAsync(flaggedItem, cancellationToken).ConfigureAwait(false);
                            }
                            catch (Exception ex)
                            {
                                _logger.LogError(ex, "Auto-webhook processing failed for {ItemName}", flaggedItem.ItemName);
                            }
                        }, cancellationToken);
                    }
                }

                // Update known items
                _knownPlaylistItems[user.Id] = currentItemIds;

                // Remove processed items from playlist if configured
                if (config.RemoveFromPlaylistAfterProcessing && newItemIds.Count > 0)
                {
                    await RemoveProcessedItemsFromPlaylistAsync(playlist, newItemIds, cancellationToken).ConfigureAwait(false);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error polling playlist for user {UserName}", user.Username);
            }
        }
    }

    private Playlist? FindFlagPlaylist(Guid userId, string playlistName)
    {
        // Use IPlaylistManager.GetPlaylists to find user's playlists
        var playlists = _playlistManager.GetPlaylists(userId);
        return playlists.FirstOrDefault(p => p.Name.Equals(playlistName, StringComparison.OrdinalIgnoreCase));
    }

    private List<BaseItem> GetPlaylistItems(Playlist playlist)
    {
        // Get playlist children via the library manager with a parent query
        var query = new InternalItemsQuery
        {
            ParentId = playlist.Id,
            Recursive = true
        };

        return _libraryManager.GetItemList(query);
    }

    private static FlaggedItem CreateFlaggedItem(BaseItem item, Guid userId, string userName)
    {
        var flagged = new FlaggedItem
        {
            ItemId = item.Id,
            ItemName = item.Name,
            ItemType = item.GetType().Name,
            UserId = userId,
            UserName = userName,
            ProviderIds = item.ProviderIds?.ToDictionary(kvp => kvp.Key, kvp => kvp.Value) ?? new Dictionary<string, string>()
        };

        // For episodes, capture series info
        if (item is MediaBrowser.Controller.Entities.TV.Episode episode)
        {
            flagged.SeriesName = episode.SeriesName;
            flagged.SeasonNumber = episode.ParentIndexNumber;
            flagged.EpisodeNumber = episode.IndexNumber;

            // If the episode doesn't have TVDB ID, try to get it from the series
            if (!flagged.ProviderIds.ContainsKey("Tvdb") && episode.Series != null)
            {
                var seriesProviderIds = episode.Series.ProviderIds;
                if (seriesProviderIds != null)
                {
                    foreach (var kvp in seriesProviderIds)
                    {
                        if (!flagged.ProviderIds.ContainsKey(kvp.Key))
                        {
                            flagged.ProviderIds[kvp.Key] = kvp.Value;
                        }
                    }
                }
            }
        }

        return flagged;
    }

    private async Task RemoveProcessedItemsFromPlaylistAsync(Playlist playlist, List<Guid> itemIds, CancellationToken cancellationToken)
    {
        try
        {
            var entryIds = itemIds.Select(id => id.ToString("N")).ToList();
            await _playlistManager.RemoveItemFromPlaylistAsync(playlist.Id.ToString("N"), entryIds).ConfigureAwait(false);
            _logger.LogDebug("Removed {Count} processed items from playlist", itemIds.Count);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to remove processed items from playlist (non-critical)");
        }
    }
}

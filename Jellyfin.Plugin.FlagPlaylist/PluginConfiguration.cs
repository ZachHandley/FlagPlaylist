using Jellyfin.Plugin.FlagPlaylist.Models;
using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.FlagPlaylist;

/// <summary>
/// Plugin configuration.
/// </summary>
public class PluginConfiguration : BasePluginConfiguration
{
    /// <summary>Name of the flag playlist created for each user.</summary>
    public string FlagPlaylistName { get; set; } = "Broken Stuff";

    /// <summary>How often to poll playlists for new flagged items (in minutes).</summary>
    public int PollIntervalMinutes { get; set; } = 5;

    /// <summary>Automatically send to *arr services when items are flagged.</summary>
    public bool AutoWebhookEnabled { get; set; }

    /// <summary>Delete the file before triggering a re-search.</summary>
    public bool DeleteBeforeResearch { get; set; } = true;

    /// <summary>Blacklist/blocklist the release before deleting so it won't re-download the same file.</summary>
    public bool BlacklistRelease { get; set; } = true;

    /// <summary>Remove item from user's flag playlist after it has been processed.</summary>
    public bool RemoveFromPlaylistAfterProcessing { get; set; } = true;

    /// <summary>Configured Radarr instances.</summary>
    public List<ArrInstanceConfig> RadarrInstances { get; set; } = new();

    /// <summary>Configured Sonarr instances.</summary>
    public List<ArrInstanceConfig> SonarrInstances { get; set; } = new();
}

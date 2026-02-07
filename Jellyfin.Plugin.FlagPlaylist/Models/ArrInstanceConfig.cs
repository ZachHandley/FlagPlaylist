namespace Jellyfin.Plugin.FlagPlaylist.Models;

/// <summary>
/// Configuration for a single *arr service instance.
/// </summary>
public class ArrInstanceConfig
{
    /// <summary>Unique identifier for this instance.</summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Display name (e.g., "Main Radarr", "Anime Sonarr").</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Base URL including port (e.g., "http://localhost:7878").</summary>
    public string Url { get; set; } = string.Empty;

    /// <summary>API key for authentication.</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Whether this instance is active.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>The type of *arr service (Radarr, Sonarr, etc).</summary>
    public ArrServiceType ServiceType { get; set; }
}

/// <summary>
/// Type of *arr service.
/// </summary>
public enum ArrServiceType
{
    /// <summary>Radarr - movies.</summary>
    Radarr,

    /// <summary>Sonarr - TV shows/episodes.</summary>
    Sonarr
}

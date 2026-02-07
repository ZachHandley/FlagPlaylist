namespace Jellyfin.Plugin.FlagPlaylist.Models;

/// <summary>
/// Status of a flagged item.
/// </summary>
public enum FlagAction
{
    /// <summary>Waiting for admin review or auto-processing.</summary>
    Pending,

    /// <summary>Automatically sent to *arr service via webhook.</summary>
    AutoSent,

    /// <summary>Manually approved by admin, webhook sent.</summary>
    Approved,

    /// <summary>Dismissed by admin (marked as fine).</summary>
    Dismissed,

    /// <summary>Processing failed (arr service unreachable, item not found, etc).</summary>
    Failed
}

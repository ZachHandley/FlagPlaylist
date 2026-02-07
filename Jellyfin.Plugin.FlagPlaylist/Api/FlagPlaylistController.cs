using System.ComponentModel.DataAnnotations;
using Jellyfin.Plugin.FlagPlaylist.Models;
using Jellyfin.Plugin.FlagPlaylist.Services;
using MediaBrowser.Controller.Library;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.FlagPlaylist.Api;

/// <summary>
/// REST API for the FlagPlaylist admin dashboard.
/// </summary>
[ApiController]
[Route("FlagPlaylist")]
[Authorize(Policy = "RequiresElevation")]
public class FlagPlaylistController : ControllerBase
{
    private readonly ILogger<FlagPlaylistController> _logger;
    private readonly FlagStore _flagStore;
    private readonly ArrOrchestrator _orchestrator;

    /// <summary>
    /// Initializes a new instance of the <see cref="FlagPlaylistController"/> class.
    /// </summary>
    public FlagPlaylistController(
        ILogger<FlagPlaylistController> logger,
        FlagStore flagStore,
        ArrOrchestrator orchestrator)
    {
        _logger = logger;
        _flagStore = flagStore;
        _orchestrator = orchestrator;
    }

    /// <summary>
    /// Get all flagged items.
    /// </summary>
    [HttpGet("Flags")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<FlaggedItem>>> GetAllFlags()
    {
        var flags = await _flagStore.GetAllFlagsAsync().ConfigureAwait(false);
        return Ok(flags);
    }

    /// <summary>
    /// Get only pending flagged items.
    /// </summary>
    [HttpGet("Flags/Pending")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<FlaggedItem>>> GetPendingFlags()
    {
        var flags = await _flagStore.GetPendingFlagsAsync().ConfigureAwait(false);
        return Ok(flags);
    }

    /// <summary>
    /// Get a specific flagged item.
    /// </summary>
    [HttpGet("Flags/{flagId}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FlaggedItem>> GetFlag([FromRoute, Required] Guid flagId)
    {
        var flag = await _flagStore.GetFlagAsync(flagId).ConfigureAwait(false);
        if (flag == null)
        {
            return NotFound();
        }

        return Ok(flag);
    }

    /// <summary>
    /// Approve a flagged item - triggers blacklist, delete, and re-search via *arr.
    /// </summary>
    [HttpPost("Flags/{flagId}/Approve")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult> ApproveFlag([FromRoute, Required] Guid flagId)
    {
        var flag = await _flagStore.GetFlagAsync(flagId).ConfigureAwait(false);
        if (flag == null)
        {
            return NotFound();
        }

        _logger.LogInformation("Admin approved flag {FlagId} for {ItemName}", flagId, flag.ItemName);

        var success = await _orchestrator.ProcessFlagAsync(flag).ConfigureAwait(false);
        if (success)
        {
            await _flagStore.UpdateStatusAsync(flagId, FlagAction.Approved, flag.ArrInstanceName).ConfigureAwait(false);
            return Ok(new { message = $"Successfully processed {flag.ItemName}" });
        }

        return StatusCode(500, new { message = $"Failed to process {flag.ItemName}. Check logs for details." });
    }

    /// <summary>
    /// Dismiss a flagged item (mark as fine). Can be re-flagged by another user later.
    /// </summary>
    [HttpPost("Flags/{flagId}/Dismiss")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> DismissFlag([FromRoute, Required] Guid flagId)
    {
        var flag = await _flagStore.GetFlagAsync(flagId).ConfigureAwait(false);
        if (flag == null)
        {
            return NotFound();
        }

        _logger.LogInformation("Admin dismissed flag {FlagId} for {ItemName}", flagId, flag.ItemName);

        await _flagStore.UpdateStatusAsync(flagId, FlagAction.Dismissed).ConfigureAwait(false);
        return Ok(new { message = $"Dismissed flag for {flag.ItemName}" });
    }

    /// <summary>
    /// Delete a flag record entirely.
    /// </summary>
    [HttpDelete("Flags/{flagId}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> DeleteFlag([FromRoute, Required] Guid flagId)
    {
        var removed = await _flagStore.RemoveFlagAsync(flagId).ConfigureAwait(false);
        if (!removed)
        {
            return NotFound();
        }

        return Ok(new { message = "Flag deleted" });
    }

    /// <summary>
    /// Test connectivity to a specific *arr instance.
    /// </summary>
    [HttpGet("Test/{instanceId}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult> TestConnection([FromRoute, Required] Guid instanceId)
    {
        var success = await _orchestrator.TestConnectionAsync(instanceId).ConfigureAwait(false);
        return Ok(new { success, instanceId });
    }

    /// <summary>
    /// Get summary statistics for the dashboard.
    /// </summary>
    [HttpGet("Stats")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult> GetStats()
    {
        var allFlags = await _flagStore.GetAllFlagsAsync().ConfigureAwait(false);

        return Ok(new
        {
            total = allFlags.Count,
            pending = allFlags.Count(f => f.Status == FlagAction.Pending),
            autoSent = allFlags.Count(f => f.Status == FlagAction.AutoSent),
            approved = allFlags.Count(f => f.Status == FlagAction.Approved),
            dismissed = allFlags.Count(f => f.Status == FlagAction.Dismissed),
            failed = allFlags.Count(f => f.Status == FlagAction.Failed)
        });
    }
}

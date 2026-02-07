using System.Text.Json;
using Jellyfin.Plugin.FlagPlaylist.Models;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.FlagPlaylist.Services;

/// <summary>
/// Persists flagged items to JSON file. Thread-safe.
/// </summary>
public class FlagStore
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly ILogger<FlagStore> _logger;
    private readonly string _filePath;
    private List<FlaggedItem> _items = new();
    private bool _loaded;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    /// <summary>
    /// Initializes a new instance of the <see cref="FlagStore"/> class.
    /// </summary>
    public FlagStore(ILogger<FlagStore> logger)
    {
        _logger = logger;

        var plugin = Plugin.Instance;
        var dataPath = plugin != null
            ? Path.Combine(plugin.DataFolderPath)
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "jellyfin", "plugins", "FlagPlaylist");

        Directory.CreateDirectory(dataPath);
        _filePath = Path.Combine(dataPath, "flagged_items.json");
    }

    /// <summary>Add a new flagged item.</summary>
    public async Task<FlaggedItem> AddFlagAsync(FlaggedItem item)
    {
        await _lock.WaitAsync().ConfigureAwait(false);
        try
        {
            await EnsureLoadedAsync().ConfigureAwait(false);
            _items.Add(item);
            await SaveAsync().ConfigureAwait(false);
            _logger.LogInformation("Flagged item added: {ItemName} by {UserName}", item.ItemName, item.UserName);
            return item;
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>Get all flagged items.</summary>
    public async Task<List<FlaggedItem>> GetAllFlagsAsync()
    {
        await _lock.WaitAsync().ConfigureAwait(false);
        try
        {
            await EnsureLoadedAsync().ConfigureAwait(false);
            return _items.ToList();
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>Get only pending flagged items.</summary>
    public async Task<List<FlaggedItem>> GetPendingFlagsAsync()
    {
        await _lock.WaitAsync().ConfigureAwait(false);
        try
        {
            await EnsureLoadedAsync().ConfigureAwait(false);
            return _items.Where(i => i.Status == FlagAction.Pending).ToList();
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>Get a specific flag by ID.</summary>
    public async Task<FlaggedItem?> GetFlagAsync(Guid flagId)
    {
        await _lock.WaitAsync().ConfigureAwait(false);
        try
        {
            await EnsureLoadedAsync().ConfigureAwait(false);
            return _items.FirstOrDefault(i => i.Id == flagId);
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>Check if an item is already flagged (any status except Dismissed).</summary>
    public async Task<bool> IsItemFlaggedAsync(Guid itemId)
    {
        await _lock.WaitAsync().ConfigureAwait(false);
        try
        {
            await EnsureLoadedAsync().ConfigureAwait(false);
            return _items.Any(i => i.ItemId == itemId && i.Status != FlagAction.Dismissed);
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>Update the status of a flagged item.</summary>
    public async Task<bool> UpdateStatusAsync(Guid flagId, FlagAction status, string? arrInstanceName = null, string? errorMessage = null)
    {
        await _lock.WaitAsync().ConfigureAwait(false);
        try
        {
            await EnsureLoadedAsync().ConfigureAwait(false);
            var item = _items.FirstOrDefault(i => i.Id == flagId);
            if (item == null)
            {
                return false;
            }

            item.Status = status;
            item.ProcessedTimestamp = DateTime.UtcNow;
            item.ArrInstanceName = arrInstanceName ?? item.ArrInstanceName;
            item.ErrorMessage = errorMessage;
            await SaveAsync().ConfigureAwait(false);
            _logger.LogInformation("Flag {FlagId} status updated to {Status}", flagId, status);
            return true;
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>Remove a flagged item entirely.</summary>
    public async Task<bool> RemoveFlagAsync(Guid flagId)
    {
        await _lock.WaitAsync().ConfigureAwait(false);
        try
        {
            await EnsureLoadedAsync().ConfigureAwait(false);
            var removed = _items.RemoveAll(i => i.Id == flagId);
            if (removed > 0)
            {
                await SaveAsync().ConfigureAwait(false);
                _logger.LogInformation("Flag {FlagId} removed", flagId);
                return true;
            }

            return false;
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>Get all flags for a specific Jellyfin item.</summary>
    public async Task<List<FlaggedItem>> GetFlagsByItemAsync(Guid itemId)
    {
        await _lock.WaitAsync().ConfigureAwait(false);
        try
        {
            await EnsureLoadedAsync().ConfigureAwait(false);
            return _items.Where(i => i.ItemId == itemId).ToList();
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task EnsureLoadedAsync()
    {
        if (_loaded)
        {
            return;
        }

        if (File.Exists(_filePath))
        {
            try
            {
                var json = await File.ReadAllTextAsync(_filePath).ConfigureAwait(false);
                _items = JsonSerializer.Deserialize<List<FlaggedItem>>(json, JsonOptions) ?? new List<FlaggedItem>();
                _logger.LogInformation("Loaded {Count} flagged items from store", _items.Count);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to load flagged items from {Path}, starting fresh", _filePath);
                _items = new List<FlaggedItem>();
            }
        }

        _loaded = true;
    }

    private async Task SaveAsync()
    {
        try
        {
            var json = JsonSerializer.Serialize(_items, JsonOptions);
            await File.WriteAllTextAsync(_filePath, json).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save flagged items to {Path}", _filePath);
        }
    }
}

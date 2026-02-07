using Jellyfin.Plugin.FlagPlaylist.Models;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.FlagPlaylist.Services;

/// <summary>
/// Routes flagged items to the correct *arr service instances and orchestrates
/// the blacklist → delete → search workflow.
/// </summary>
public class ArrOrchestrator
{
    private readonly ILogger<ArrOrchestrator> _logger;
    private readonly ILoggerFactory _loggerFactory;
    private readonly FlagStore _flagStore;
    private readonly ILibraryManager _libraryManager;

    /// <summary>
    /// Initializes a new instance of the <see cref="ArrOrchestrator"/> class.
    /// </summary>
    public ArrOrchestrator(
        ILogger<ArrOrchestrator> logger,
        ILoggerFactory loggerFactory,
        FlagStore flagStore,
        ILibraryManager libraryManager)
    {
        _logger = logger;
        _loggerFactory = loggerFactory;
        _flagStore = flagStore;
        _libraryManager = libraryManager;
    }

    /// <summary>
    /// Process a flagged item: find it in the appropriate *arr instance,
    /// blacklist the release, delete the file, and trigger a new search.
    /// </summary>
    public async Task<bool> ProcessFlagAsync(FlaggedItem flag, CancellationToken cancellationToken = default)
    {
        var config = Plugin.Instance?.Configuration;
        if (config == null)
        {
            _logger.LogError("Plugin configuration is null");
            await _flagStore.UpdateStatusAsync(flag.Id, FlagAction.Failed, errorMessage: "Plugin configuration unavailable").ConfigureAwait(false);
            return false;
        }

        var item = _libraryManager.GetItemById(flag.ItemId);
        if (item == null)
        {
            _logger.LogWarning("Item {ItemId} ({ItemName}) no longer exists in Jellyfin library", flag.ItemId, flag.ItemName);
            await _flagStore.UpdateStatusAsync(flag.Id, FlagAction.Failed, errorMessage: "Item no longer exists in library").ConfigureAwait(false);
            return false;
        }

        // Build list of all configured services
        var services = CreateServices(config);
        if (services.Count == 0)
        {
            _logger.LogWarning("No *arr instances configured");
            await _flagStore.UpdateStatusAsync(flag.Id, FlagAction.Failed, errorMessage: "No *arr instances configured").ConfigureAwait(false);
            return false;
        }

        try
        {
            // Try each service that can handle this item type
            foreach (var service in services.Where(s => s.CanHandle(item)))
            {
                var lookupResult = await service.LookupItemAsync(
                    flag.ProviderIds,
                    flag.ItemType,
                    flag.SeasonNumber,
                    flag.EpisodeNumber,
                    cancellationToken).ConfigureAwait(false);

                if (lookupResult == null)
                {
                    _logger.LogDebug("Item not found on {Instance}, trying next", service.Config.Name);
                    continue;
                }

                _logger.LogInformation("Found {ItemName} on {Instance} as {ArrTitle} (ID: {ArrId})",
                    flag.ItemName, service.Config.Name, lookupResult.Title, lookupResult.ArrId);

                // Execute the workflow based on config
                bool success = true;

                if (config.DeleteBeforeResearch && lookupResult.HasFile)
                {
                    success = await service.BlacklistAndDeleteAsync(lookupResult, config.BlacklistRelease, cancellationToken).ConfigureAwait(false);
                    if (!success)
                    {
                        _logger.LogError("Failed to delete file for {ItemName} on {Instance}", flag.ItemName, service.Config.Name);
                        await _flagStore.UpdateStatusAsync(flag.Id, FlagAction.Failed, service.Config.Name, "Failed to delete file").ConfigureAwait(false);
                        continue;
                    }
                }

                success = await service.SearchForReplacementAsync(
                    lookupResult,
                    flag.ItemType,
                    flag.SeasonNumber,
                    flag.EpisodeNumber,
                    cancellationToken).ConfigureAwait(false);

                if (success)
                {
                    _logger.LogInformation("Successfully processed flag for {ItemName} via {Instance}", flag.ItemName, service.Config.Name);
                    await _flagStore.UpdateStatusAsync(flag.Id, FlagAction.AutoSent, service.Config.Name).ConfigureAwait(false);
                    return true;
                }

                _logger.LogError("Search command failed for {ItemName} on {Instance}", flag.ItemName, service.Config.Name);
                await _flagStore.UpdateStatusAsync(flag.Id, FlagAction.Failed, service.Config.Name, "Search command failed").ConfigureAwait(false);
            }
        }
        finally
        {
            // Dispose all services
            foreach (var service in services)
            {
                service.Dispose();
            }
        }

        _logger.LogWarning("No *arr instance could handle {ItemName}", flag.ItemName);
        await _flagStore.UpdateStatusAsync(flag.Id, FlagAction.Failed, errorMessage: "Item not found in any configured *arr instance").ConfigureAwait(false);
        return false;
    }

    /// <summary>
    /// Test connectivity to a specific *arr instance.
    /// </summary>
    public async Task<bool> TestConnectionAsync(Guid instanceId, CancellationToken cancellationToken = default)
    {
        var config = Plugin.Instance?.Configuration;
        if (config == null)
        {
            return false;
        }

        var instanceConfig = config.RadarrInstances.Concat(config.SonarrInstances)
            .FirstOrDefault(i => i.Id == instanceId);

        if (instanceConfig == null)
        {
            return false;
        }

        using var service = CreateService(instanceConfig);
        return service != null && await service.TestConnectionAsync(cancellationToken).ConfigureAwait(false);
    }

    private List<IArrService> CreateServices(PluginConfiguration config)
    {
        var services = new List<IArrService>();

        foreach (var instance in config.RadarrInstances.Where(i => i.Enabled))
        {
            var service = CreateService(instance);
            if (service != null)
            {
                services.Add(service);
            }
        }

        foreach (var instance in config.SonarrInstances.Where(i => i.Enabled))
        {
            var service = CreateService(instance);
            if (service != null)
            {
                services.Add(service);
            }
        }

        return services;
    }

    private IArrService? CreateService(ArrInstanceConfig instance)
    {
        return instance.ServiceType switch
        {
            ArrServiceType.Radarr => new RadarrService(instance, _loggerFactory.CreateLogger<RadarrService>()),
            ArrServiceType.Sonarr => new SonarrService(instance, _loggerFactory.CreateLogger<SonarrService>()),
            _ => null
        };
    }
}

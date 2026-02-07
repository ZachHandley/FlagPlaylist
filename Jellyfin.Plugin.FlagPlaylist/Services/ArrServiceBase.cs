using System.Net.Http.Json;
using System.Text.Json;
using Jellyfin.Plugin.FlagPlaylist.Models;
using MediaBrowser.Controller.Entities;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.FlagPlaylist.Services;

/// <summary>
/// Base class for *arr service communication with shared HTTP logic.
/// </summary>
public abstract class ArrServiceBase : IArrService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _httpClient;

    protected ArrServiceBase(ArrInstanceConfig config, ILogger logger)
    {
        Config = config;
        Logger = logger;

        _httpClient = new HttpClient
        {
            BaseAddress = new Uri(config.Url.TrimEnd('/') + "/")
        };
        _httpClient.DefaultRequestHeaders.Add("X-Api-Key", config.ApiKey);
    }

    /// <inheritdoc />
    public ArrInstanceConfig Config { get; }

    /// <summary>Logger instance.</summary>
    protected ILogger Logger { get; }

    /// <inheritdoc />
    public abstract bool CanHandle(BaseItem item);

    /// <inheritdoc />
    public abstract Task<ArrLookupResult?> LookupItemAsync(Dictionary<string, string> providerIds, string itemType, int? seasonNumber, int? episodeNumber, CancellationToken cancellationToken = default);

    /// <inheritdoc />
    public abstract Task<bool> BlacklistAndDeleteAsync(ArrLookupResult lookupResult, bool blacklist, CancellationToken cancellationToken = default);

    /// <inheritdoc />
    public abstract Task<bool> SearchForReplacementAsync(ArrLookupResult lookupResult, string itemType, int? seasonNumber, int? episodeNumber, CancellationToken cancellationToken = default);

    /// <inheritdoc />
    public async Task<bool> TestConnectionAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetAsync("api/v3/system/status", cancellationToken).ConfigureAwait(false);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "Failed to connect to {ServiceType} at {Url}", Config.ServiceType, Config.Url);
            return false;
        }
    }

    /// <summary>Send a GET request and deserialize the JSON response.</summary>
    protected async Task<T?> GetAsync<T>(string endpoint, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetAsync(endpoint, cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<T>(JsonOptions, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "GET {Endpoint} failed on {Instance}", endpoint, Config.Name);
            return default;
        }
    }

    /// <summary>Send a POST request with a JSON body.</summary>
    protected async Task<bool> PostAsync<T>(string endpoint, T body, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync(endpoint, body, JsonOptions, cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            return true;
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "POST {Endpoint} failed on {Instance}", endpoint, Config.Name);
            return false;
        }
    }

    /// <summary>Send a DELETE request.</summary>
    protected async Task<bool> DeleteAsync(string endpoint, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.DeleteAsync(endpoint, cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            return true;
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "DELETE {Endpoint} failed on {Instance}", endpoint, Config.Name);
            return false;
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _httpClient.Dispose();
        GC.SuppressFinalize(this);
    }
}

using System.Reflection;
using Jellyfin.Plugin.FlagPlaylist.Services;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.FlagPlaylist;

/// <summary>
/// FlagPlaylist plugin for Jellyfin.
/// Creates per-user "flag" playlists for reporting broken media,
/// with optional automatic re-fetch via Radarr/Sonarr.
/// </summary>
public class Plugin : BasePlugin<PluginConfiguration>, IHasWebPages, IPluginServiceRegistrator
{
    /// <summary>
    /// Initializes a new instance of the <see cref="Plugin"/> class.
    /// </summary>
    public Plugin(IApplicationPaths applicationPaths, IXmlSerializer xmlSerializer)
        : base(applicationPaths, xmlSerializer)
    {
        Instance = this;
    }

    /// <inheritdoc />
    public override string Name => "FlagPlaylist";

    /// <inheritdoc />
    public override Guid Id => Guid.Parse("b3f7c8d1-4a2e-4f6b-9c1d-8e5a3f7b2c4d");

    /// <inheritdoc />
    public override string Description => "Per-user flag playlists for reporting broken media with Radarr/Sonarr integration.";

    /// <summary>
    /// Gets the current plugin instance.
    /// </summary>
    public static Plugin? Instance { get; private set; }

    /// <inheritdoc />
    public IEnumerable<PluginPageInfo> GetPages()
    {
        return new[]
        {
            new PluginPageInfo
            {
                Name = Name,
                EmbeddedResourcePath = GetType().Namespace + ".Configuration.configPage.html"
            },
            new PluginPageInfo
            {
                Name = Name + " Dashboard",
                DisplayName = "Flagged Media",
                EmbeddedResourcePath = GetType().Namespace + ".Configuration.flagDashboard.html",
                EnableInMainMenu = true,
                MenuSection = "admin",
                MenuIcon = "flag"
            }
        };
    }

    /// <inheritdoc />
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        serviceCollection.AddSingleton<FlagStore>();
        serviceCollection.AddSingleton<ArrOrchestrator>();
        serviceCollection.AddHostedService<PlaylistMonitorService>();
    }
}

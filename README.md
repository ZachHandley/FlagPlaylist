# FlagPlaylist

<p align="center">
  <img src="flagplaylist.png" alt="FlagPlaylist" width="128" />
</p>

A Jellyfin plugin that creates per-user "flag" playlists for reporting broken or corrupt media. Integrates with Radarr and Sonarr to automatically blacklist, delete, and re-fetch flagged content.

## Installation

### From Plugin Repository (Recommended)

1. In Jellyfin, go to **Admin Dashboard → Plugins → Repositories**
2. Click **+** and add:
   - **Name**: `FlagPlaylist`
   - **URL**: `https://zachhandley.github.io/FlagPlaylist/manifest.json`
3. Go to **Catalog**, find **FlagPlaylist** under General, and install it
4. Restart Jellyfin

### Manual Installation

1. Download the latest `.zip` from [Releases](https://github.com/zachhandley/FlagPlaylist/releases)
2. Extract `Jellyfin.Plugin.FlagPlaylist.dll` to your plugins directory:
   - **Linux**: `/var/lib/jellyfin/plugins/FlagPlaylist/`
   - **Docker**: `/config/plugins/FlagPlaylist/`
   - **Windows**: `%LocalAppData%\jellyfin\plugins\FlagPlaylist\`
3. Restart Jellyfin

## How It Works

1. The plugin creates a playlist (default: **"Broken Stuff"**) for each Jellyfin user
2. Users add broken media to their playlist from any Jellyfin client (mobile, web, TV, etc.)
3. The plugin polls playlists on a configurable interval (default: 5 minutes)
4. When new items are detected:
   - **Auto mode**: Automatically sends to Radarr/Sonarr to blacklist the release, delete the file, and search for a replacement
   - **Manual mode**: Items appear in the admin dashboard for review

## Features

- **Cross-platform** - Uses Jellyfin playlists, works from any client
- **Multiple *arr instances** - Supports multiple Radarr and Sonarr instances (e.g., separate Sonarr for anime)
- **Configurable workflow** - Choose to blacklist releases, delete files, or just trigger re-search
- **Admin sidebar dashboard** - Flagged Media appears in the admin sidebar for quick access
- **Per-instance testing** - Test connection to each *arr instance from the config page
- **Extensible architecture** - Designed to support additional *arr services in the future

## Admin Dashboard Actions

| Action | Description |
|--------|-------------|
| **Approve** | Triggers the full workflow: blacklist → delete → re-search via the appropriate *arr service |
| **Dismiss** | Marks the item as fine. Can be re-flagged by another user later |
| **Delete** | Removes the flag record entirely |

## Configuration

In the Jellyfin admin dashboard, go to **Plugins → FlagPlaylist**:

- **Flag Playlist Name** - Name of the playlist created for each user (default: "Broken Stuff")
- **Poll Interval** - How often to check for new flagged items in minutes (default: 5)
- **Auto-send to *arr** - Automatically process flags without admin review
- **Delete before re-search** - Delete the existing file before triggering a new search
- **Blacklist release** - Blocklist the release so the same broken file won't be re-downloaded
- **Radarr/Sonarr Instances** - Add multiple instances with name, URL, API key, and test connectivity

## Building

```bash
dotnet build -c Release
```

The plugin DLL will be at `Jellyfin.Plugin.FlagPlaylist/bin/Release/net8.0/Jellyfin.Plugin.FlagPlaylist.dll`.

## Requirements

- Jellyfin 10.10.x
- .NET 8.0 runtime (included with Jellyfin)
- Radarr and/or Sonarr with API access

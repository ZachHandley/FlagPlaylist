# FlagPlaylist

A Jellyfin plugin that creates per-user "flag" playlists for reporting broken or corrupt media. Integrates with Radarr and Sonarr to automatically blacklist, delete, and re-fetch flagged content.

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
- **Admin dashboard** - View all flagged items, approve/dismiss/delete flags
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

- **Flag Playlist Name** - Name of the playlist created for each user
- **Poll Interval** - How often to check for new flagged items (minutes)
- **Auto-send to *arr** - Automatically process flags without admin review
- **Delete before re-search** - Delete the existing file before triggering a new search
- **Blacklist release** - Add the current release to the blocklist to prevent re-downloading the same file
- **Radarr/Sonarr Instances** - Add multiple instances with URL, API key, and test connectivity

## Building

```bash
cd Jellyfin.Plugin.FlagPlaylist
dotnet build -c Release
```

The plugin DLL will be at `bin/Release/net8.0/Jellyfin.Plugin.FlagPlaylist.dll`.

## Installation

1. Build the plugin or download a release
2. Copy `Jellyfin.Plugin.FlagPlaylist.dll` to your Jellyfin plugins directory:
   - **Linux**: `/var/lib/jellyfin/plugins/FlagPlaylist/`
   - **Docker**: Mount to `/config/plugins/FlagPlaylist/`
   - **Windows**: `%LocalAppData%\jellyfin\plugins\FlagPlaylist\`
3. Restart Jellyfin
4. Configure the plugin in Admin Dashboard → Plugins → FlagPlaylist

## Requirements

- Jellyfin 10.10.x
- .NET 8.0 runtime (included with Jellyfin)
- Radarr and/or Sonarr with API access

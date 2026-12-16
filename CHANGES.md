# Changes from Unity's MR Multiplayer Tabletop template

Upstream: Unity's **Mixed Reality Multiplayer Tabletop** template, package `com.unity.template.mr-multiplayer` **2.0.0** (Unity 6.3 LTS). The first commit of this repository is the template's project, unmodified.

This version runs every table on an authoritative dedicated server deployed by [Edgegap](https://edgegap.com), instead of on one player's device over Unity Relay. Unity Lobby is replaced by the Edgegap Matchmaker (to open a table) and the Edgegap Server Browser (room list, room codes, seats). Vivox voice chat is removed, so the project needs no Unity Gaming Services or Unity Cloud link. The three tabletop games, interactions, avatars and XR setup are Unity's code, unchanged.

Every modified template file starts with a `Modified by Edgegap` comment and marks its changes with `Edgegap:`.

## How a table works now

| Before (template) | Now |
|---|---|
| Create Room: the player's device hosts (`StartHost`) through a Unity Relay allocation, and a Unity Lobby advertises it. | Create Room: the Edgegap Matchmaker (profile `new-table`) starts a dedicated server near the player. The player connects to it and sends the room name, privacy and player limit; the server lists the table in the Edgegap Server Browser with a five-letter room code. |
| Quick Join: Unity Lobby quick join, or create a lobby. | Quick Join: the fullest public table with a free seat from the Server Browser; if there is none, a new public table. |
| Room list and Join by code: Unity Lobby queries. | Room list and Join by code: Server Browser queries (public tables of the same build version; any table by its code). Each join reserves a seat first; the server confirms it. |
| The host leaves: the table ends for everyone. | The server outlives every player. It stops its own deployment 30 s after the last player leaves, or after 120 s if nobody joins. |
| Rename and privacy: host only, through Unity Lobby. | Any player at the table; the server applies them and updates the Server Browser. |
| Vivox voice chat. | Removed (placeholder class kept so the UI still works). |

## Modified

| File | Change |
|---|---|
| `Assets/XRMP/Scripts/Network/NetworkManagers/LobbyManager.cs` | Rewritten on the Edgegap Matchmaker and Server Browser, same public methods. Adds `RoomInfo` (replaces Unity Lobby's `Lobby`). |
| `Assets/XRMP/Scripts/Network/NetworkManagers/XRINetworkGameManager.cs` | Server build: starts the NGO server on the Edgegap port, approves players from their connection payload (version, player limit, duplicate player), owns the room settings as network variables and publishes them. Clients: `StartClient` to the table's address with a connection payload; show the server's disconnect reason. Lobby event subscriptions removed. |
| `Assets/XRMP/Scripts/Network/NetworkManagers/AuthenticationManager.cs` | Unity Authentication removed; each player gets a stable local ID (per editor clone or `PlayerArg:` build argument), used for seat reservations. |
| `Assets/XRMP/Scripts/Network/NetworkManagers/VoiceChatManager.cs` | Vivox removed; no-op class with the same public members. |
| `Assets/XRMP/Scripts/Network/NetworkPlayer/XRINetworkPlayer.cs` | Vivox participant code removed. |
| `Assets/XRMP/XRMultiplayer.asmdef` | Unity Services references replaced by `Edgegap.MRTabletop` and `Unity.Networking.Transport`. |
| `Assets/MRTabletopAssets/Scripts/UI/LobbyList/LobbyUI.cs`, `LobbyListSlotUI.cs` | Room list of `RoomInfo` from the Server Browser; server city shown next to the room name. The Join button is enabled when the table has a free seat (the template had the condition inverted). |
| `Assets/MRTabletopAssets/Scripts/Player/PlayerOptions.cs` | Room options (rename, private) shown to every player: there is no host. |
| `Assets/MRTabletopAssets/Games/Chess/Scripts/Board/ChessBoardUI.cs` | Single-player check (human vs AI) counts players at the table; a client can't read `ConnectedClients`. |
| `Assets/MRTabletopAssets/Scripts/Table/NetworkTableTopManager.cs` | The dedicated server takes no seat, so all four players get one; the spectator seat (table full) no longer indexes the seat buttons at -1. |
| `Assets/MRTabletopAssets/Scripts/Table/TableSeatSystem.cs` | Looks the XR Origin up again when it was missing at `Awake`. |
| `Assets/MRTabletopAssets/Scripts/UI/PlayerList/PlayerListUI.cs` | Player count works without a connected lobby (the server). |
| `Assets/XRMP/Scripts/Network/NetworkManagers/NetworkManagerXRMultiplayer.cs` | Its `Awake` hid `NetworkManager`'s own; it now runs it too (NGO 2.13 creates its logger there). |
| `Assets/XRMP/Scripts/Network/NetworkPlayer/PlayerNameTag.cs`, `Assets/XRMP/Scripts/Helpers/WorldCanvas.cs` | Name tags handle players that have no head transform yet (always the case on the server). |
| `Packages/manifest.json` | Adds the Edgegap Unity plugin (server build, image, upload) and the Edgegap Unity SDK (matchmaker, Server Browser); removes `com.unity.services.authentication`, `core`, `multiplayer`, `vivox`. |

## Added

| File | Purpose |
|---|---|
| `Assets/Edgegap/EdgegapBootstrap.cs` | Adds the Edgegap components at startup, so no scene or prefab changes. Command-line overrides. |
| `Assets/Edgegap/EdgegapSettings.cs`, `Resources/EdgegapSettings.asset` | Matchmaker URL and Auth Token, Server Browser URL and Client Token, ports, timeouts. |
| `Assets/Edgegap/EdgegapMatchmakingClient.cs`, `EdgegapMatchmakingDTOs.cs` | Matchmaker tickets for new tables. |
| `Assets/Edgegap/EdgegapRoomBrowser.cs`, `EdgegapRoomMetadata.cs` | Client: list tables, find by code, reserve seats. |
| `Assets/Edgegap/EdgegapRoomServer.cs` | Server: list the table, confirm reservations, free seats, keep metadata current, unlist before stopping. |
| `Assets/Edgegap/EdgegapServerLifecycle.cs` | Server: reads Edgegap's injected variables and stops its own deployment when the table is empty. |
| `Assets/Edgegap/Editor/EdgegapServerBuildXR.cs` | Turns the Standalone XR loaders off for the length of a Linux server build (OpenXR refuses Linux), then restores them. |
| `Assets/Edgegap/Editor/EdgegapPluginBuild.cs` | Command-line server build through the Edgegap plugin, and a flat Windows test client. |
| `Assets/XRMP/Scripts/Network/Edgegap/EdgegapTestDriver.cs` | Command-line flags that drive desktop test clients (create, quick join, join by code, rename, leave). |
| `edgegap/matchmaker-config.json`, `edgegap/server-browser.json` | Matchmaker and Server Browser configurations. |
| `.dockerignore` | Sends only the server build to Docker. |

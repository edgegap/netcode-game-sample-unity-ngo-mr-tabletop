# MR Multiplayer Tabletop on Edgegap

![Add game servers to Unity's MR Multiplayer Tabletop template with Edgegap](docs/images/card.jpg)

Unity's **Mixed Reality Multiplayer Tabletop** template (chess, slingshot and sandbox games for Meta Quest and other OpenXR headsets), with every table running on an authoritative **dedicated server on [Edgegap](https://edgegap.com)**, close to its players.

- **Create Room** starts a new table server through the **Edgegap Matchmaker**.
- **Quick Join**, the **room list** and **Join by code** use the **Edgegap Server Browser**: each player reserves a seat, then connects straight to the table.
- No player hosts. The table keeps going when its creator leaves, and the server stops itself once the table is empty.
- No Unity Gaming Services or Unity Cloud link needed.

What changed from the template, file by file: [CHANGES.md](CHANGES.md).

## Requirements

- Unity **6000.3** (6.3 LTS) with **Linux Dedicated Server Build Support**, plus **Android Build Support** for Quest.
- Docker Desktop.
- An Edgegap account ([free tier](https://app.edgegap.com/auth/register)).

## Run it on Edgegap

### 1. Server Browser

In the Edgegap dashboard, create a **Server Browser** with [`edgegap/server-browser.json`](edgegap/server-browser.json) and start it. Keep its **URL**, **Server Token** and **Client Token**.

### 2. Server build and app version

1. Open the project. In **Tools > Edgegap Server Hosting**, sign in and create an application.
2. Build and upload the server from that window, or from the command line:

   ```powershell
   & "C:\Program Files\Unity\Hub\Editor\6000.3.11f1\Editor\Unity.exe" -batchmode -nographics -quit -projectPath . -buildTarget Linux64 -standaloneBuildSubtarget Server -executeMethod EdgegapPluginBuild.BuildServer
   ```

   The build turns the Standalone XR loaders off for its duration and restores them afterwards.
3. In the app version, keep port **7777 UDP** named `gameport`, set **Restart policy** to **Never**, and add two variables:

   | Variable | Value |
   |---|---|
   | `SB_BASE_URL` | Server Browser URL |
   | `SB_SERVER_TOKEN` | Server Browser Server Token (mark it secret) |

### 3. Matchmaker

Put your application name and version in [`edgegap/matchmaker-config.json`](edgegap/matchmaker-config.json), then create and start a **Matchmaker** with it in the dashboard. Keep its **URL** and **Auth Token**.

### 4. Client settings

Fill in `Assets/Edgegap/Resources/EdgegapSettings.asset`:

| Field | Value |
|---|---|
| Matchmaker Url, Matchmaker Auth Token | from step 3 |
| Server Browser Url, Server Browser Client Token | from step 1 |

Build for Android (Quest) as usual. Desktop builds can also take them as launch arguments: `-edgegapMatchmakerUrl`, `-edgegapAuthToken`, `-edgegapServerBrowserUrl`, `-edgegapServerBrowserToken`.

## How a table works

1. **Create Room**: the client sends a matchmaker ticket (profile `new-table`). Edgegap starts a server near the player and returns its address.
2. The creator connects with the room name, privacy and player limit. The server takes them, makes a five-letter room code, and lists itself in the Server Browser.
3. Other players find the table in the room list (public tables only), by its code (public or private), or with Quick Join (the fullest public table with a free seat, else a new table). Each reserves a seat before connecting; the server confirms the seat when they arrive and frees it when they leave.
4. Any player at the table can rename it or make it private; the server applies the change for everyone and updates the listing.
5. When the last player leaves, the server unlists itself and stops its deployment after 30 seconds (120 seconds if nobody ever joins).

## Test without a headset

`EdgegapPluginBuild.BuildWindowsClient` builds a flat Windows client. Command-line flags drive it (see [`EdgegapTestDriver.cs`](Assets/XRMP/Scripts/Network/Edgegap/EdgegapTestDriver.cs)), for example:

```powershell
.\Builds\WindowsClient\MRTabletop.exe PlayerArg:a -edgegapCreateRoom "My Table" -edgegapMatchmakerUrl <url> -edgegapAuthToken <token> -edgegapServerBrowserUrl <url> -edgegapServerBrowserToken <token>
```

```powershell
.\Builds\WindowsClient\MRTabletop.exe PlayerArg:b -edgegapJoinCode ABCDE -edgegapServerBrowserUrl <url> -edgegapServerBrowserToken <token>
```

To run a server locally, build the image with the plugin's Dockerfile and connect with `-edgegapConnect 127.0.0.1:7777 -edgegapNewTable`.

## License

Unity's template is under the Unity Companion License; Edgegap's additions are MIT. See [LICENSE.md](LICENSE.md).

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

### Set up with the API

Build the server once (**Tools > Edgegap Server Hosting > Build**, or the command line below), then one script does the rest with [API v3](https://docs.edgegap.com): registry, short-lived push credentials, image, app, Server Browser, app version (with the Server Browser URL and server token), and Matchmaker.

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.3.11f1\Editor\Unity.exe" -batchmode -nographics -quit -projectPath . -buildTarget Linux64 -standaloneBuildSubtarget Server -executeMethod EdgegapPluginBuild.BuildServer
$env:EDGEGAP_API_TOKEN = "token <your API token>"   # dashboard > Account > API tokens
.\scripts\edgegap-setup.ps1
```

On macOS or Linux, run `./scripts/edgegap-setup.sh`. The scripts run `scripts/edgegap-setup.mjs` (Node.js 22 and Docker). The build turns the Standalone XR loaders off for its duration and restores them afterwards.

The script reuses what already exists (use `--name` for another instance name, `--delete` to remove both instances) and prints the **Matchmaker URL and token** and the **Server Browser URL and client token** at the end, without writing them to any file. Free tier: `"tier": "free"`, 3 matchmakers and 3 server browsers per organization.

The same steps with the API directly (`-H "authorization: $EDGEGAP_API_TOKEN"`):

```bash
# registry and short-lived push credentials (use "secret" as the password, then delete the credential)
curl -X POST https://api.edgegap.com/v3/container-registry
curl -X POST https://api.edgegap.com/v3/container-registry/short-lived-credentials -H "content-type: application/json" -d '{"label":"setup"}'
docker build --platform linux/amd64 -t registry.edgegap.com/<project>/mr-tabletop:<tag> -f <plugin Editor/Dockerfile> .
docker login registry.edgegap.com --username <username> --password-stdin   # then: docker push ...
curl -X DELETE https://api.edgegap.com/v3/container-registry/short-lived-credentials/<id>

# app and version (port 7777 UDP "gameport", restart policy never, envs SB_BASE_URL and SB_SERVER_TOKEN)
curl -X POST https://api.edgegap.com/v1/app -H "content-type: application/json" -d '{"name":"mr-tabletop","is_active":true}'
curl -X POST https://api.edgegap.com/v1/app/mr-tabletop/version -H "content-type: application/json" -d @version.json

# Server Browser (edgegap/server-browser.json) and Matchmaker (edgegap/matchmaker-config.json)
curl -X POST https://api.edgegap.com/v3/managed-services/server-browser/instances -H "content-type: application/json" -d '{"name":"mr-tabletop","tier":"free","location":null,"service_version":"1.3.1","config":{...}}'
curl -X POST https://api.edgegap.com/v3/managed-services/matchmaking/instances -H "content-type: application/json" -d '{"name":"mr-tabletop","tier":"free","location":null,"service_version":"3.3.3","config":{...}}'
curl -X POST https://api.edgegap.com/v3/managed-services/<matchmaking|server-browser>/instances/<id>/start
curl https://api.edgegap.com/v3/managed-services/<matchmaking|server-browser>/instances/<id>/access   # URL + tokens
```

Prefer the dashboard? Create the app version, Server Browser ([`edgegap/server-browser.json`](edgegap/server-browser.json)) and Matchmaker ([`edgegap/matchmaker-config.json`](edgegap/matchmaker-config.json)) there and copy the URLs and tokens.

### Client settings

Fill in `Assets/Edgegap/Resources/EdgegapSettings.asset`:

| Field | Value |
|---|---|
| Matchmaker Url, Matchmaker Auth Token | printed by the script |
| Server Browser Url, Server Browser Client Token | printed by the script |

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

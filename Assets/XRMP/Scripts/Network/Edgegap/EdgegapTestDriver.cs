// Edgegap: command-line test driver for desktop clients (no headset needed). Does nothing without its flags.
//   -edgegapConnect <ip>:<port>      join a table server directly (add -edgegapNewTable to be its creator)
//   -edgegapQuickJoin                Quick Join (Server Browser, else a new table through the matchmaker)
//   -edgegapCreateRoom <name>        Create Room (matchmaker); with -edgegapPrivate, -edgegapMaxPlayers <n>
//   -edgegapJoinCode <code>          Join by room code; or -edgegapJoinCodeFile <path> to wait for a code in a file
//   -edgegapJoinFirstListed          join the first table in the room list
//   -edgegapRoomCodeFile <path>      write the table's room code to this file once known
//   -edgegapRename <name>            rename the table 5 s after connecting
//   -edgegapSetPrivate <true|false>  change privacy 8 s after connecting
//   -edgegapLeaveAfter <seconds>     leave the table this long after connecting
//   PlayerArg:<name>                 separate player ID for each local client (AuthenticationManager)
using System.Collections;
using System.IO;
using Edgegap.MRTabletop;
using UnityEngine;

namespace XRMultiplayer
{
    public class EdgegapTestDriver : MonoBehaviour
    {
        const string k_Log = "Edgegap Test | ";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (EdgegapBootstrap.IsServerBuild)
                return;
            string[] flags = { "-edgegapConnect", "-edgegapQuickJoin", "-edgegapCreateRoom", "-edgegapJoinCode",
                "-edgegapJoinCodeFile", "-edgegapJoinFirstListed" };
            foreach (var flag in flags)
            {
                if (EdgegapBootstrap.HasFlag(flag))
                {
                    var go = new GameObject("Edgegap Test Driver");
                    DontDestroyOnLoad(go);
                    go.AddComponent<EdgegapTestDriver>();
                    return;
                }
            }
        }

        IEnumerator Start()
        {
            while (XRINetworkGameManager.Instance == null
                || XRINetworkGameManager.CurrentConnectionState.Value != XRINetworkGameManager.ConnectionState.Authenticated)
                yield return null;

            var game = XRINetworkGameManager.Instance;
            game.connectionFailedAction += reason => Debug.Log($"{k_Log}Connection failed: {reason}");
            XRINetworkGameManager.ConnectedRoomName.Subscribe(name =>
            {
                if (!string.IsNullOrEmpty(name))
                    Debug.Log($"{k_Log}Table '{name}' code {XRINetworkGameManager.ConnectedRoomCode} "
                        + $"private {game.lobbyManager.connectedLobby?.IsPrivate}");
            });

            bool needsMatchmaker = EdgegapBootstrap.HasFlag("-edgegapQuickJoin") || EdgegapBootstrap.HasFlag("-edgegapCreateRoom");
            float waitUntil = Time.realtimeSinceStartup + 15f;
            while (needsMatchmaker && !EdgegapBootstrap.Matchmaker.IsMatchmakerHealthy && Time.realtimeSinceStartup < waitUntil)
                yield return null;

            int.TryParse(EdgegapBootstrap.Arg("-edgegapMaxPlayers"), out int maxPlayers);
            if (maxPlayers <= 0)
                maxPlayers = XRINetworkGameManager.maxPlayers;
            bool isPrivate = EdgegapBootstrap.HasFlag("-edgegapPrivate");

            if (EdgegapBootstrap.Arg("-edgegapConnect") is string address && address.Contains(":"))
            {
                string[] parts = address.Split(':');
                Debug.Log($"{k_Log}Connecting to {address}.");
                var room = game.lobbyManager.JoinAddress(parts[0], ushort.Parse(parts[1]),
                    EdgegapBootstrap.HasFlag("-edgegapNewTable"), EdgegapBootstrap.Arg("-edgegapRoomName"), isPrivate, maxPlayers);
                game.JoinLobbyDirect(room);
            }
            else if (EdgegapBootstrap.HasFlag("-edgegapQuickJoin"))
            {
                Debug.Log($"{k_Log}Quick Join.");
                game.QuickJoinLobby();
            }
            else if (EdgegapBootstrap.Arg("-edgegapCreateRoom") is string roomName)
            {
                Debug.Log($"{k_Log}Create Room '{roomName}', private {isPrivate}, {maxPlayers} players.");
                game.CreateNewLobby(roomName, isPrivate, maxPlayers);
            }
            else if (EdgegapBootstrap.HasFlag("-edgegapJoinFirstListed"))
            {
                var task = LobbyManager.GetLobbiesAsync();
                while (!task.IsCompleted)
                    yield return null;
                Debug.Log($"{k_Log}Room list: {task.Result.Count} table(s).");
                foreach (var r in task.Result)
                    Debug.Log($"{k_Log}  '{r.Name}' {r.PlayerCount}/{r.MaxPlayers} seats free {r.AvailableSlots} ({r.Region})");
                if (task.Result.Count > 0)
                    game.JoinLobbySpecific(task.Result[0]);
            }
            else
            {
                string code = EdgegapBootstrap.Arg("-edgegapJoinCode");
                if (code == null && EdgegapBootstrap.Arg("-edgegapJoinCodeFile") is string codeFile)
                {
                    Debug.Log($"{k_Log}Waiting for a room code in {codeFile}.");
                    while (!File.Exists(codeFile) || string.IsNullOrWhiteSpace(File.ReadAllText(codeFile)))
                        yield return new WaitForSeconds(1f);
                    code = File.ReadAllText(codeFile).Trim();
                }
                Debug.Log($"{k_Log}Join by code {code}.");
                game.JoinLobbyByCode(code);
            }

            while (!XRINetworkGameManager.Connected.Value)
                yield return null;
            Debug.Log($"{k_Log}Connected as client {XRINetworkGameManager.LocalId}.");

            while (string.IsNullOrEmpty(XRINetworkGameManager.ConnectedRoomCode))
                yield return null;
            if (EdgegapBootstrap.Arg("-edgegapRoomCodeFile") is string roomCodeFile)
                File.WriteAllText(roomCodeFile, XRINetworkGameManager.ConnectedRoomCode);

            StartCoroutine(LogPlayers());

            if (EdgegapBootstrap.Arg("-edgegapRename") is string newName)
            {
                yield return new WaitForSeconds(5f);
                Debug.Log($"{k_Log}Renaming the table to '{newName}'.");
                game.lobbyManager.UpdateLobbyName(newName);
            }

            if (bool.TryParse(EdgegapBootstrap.Arg("-edgegapSetPrivate"), out bool makePrivate))
            {
                yield return new WaitForSeconds(3f);
                Debug.Log($"{k_Log}Setting private {makePrivate}.");
                game.lobbyManager.UpdateRoomPrivacy(makePrivate);
            }

            if (float.TryParse(EdgegapBootstrap.Arg("-edgegapLeaveAfter"), out float leaveAfter))
            {
                yield return new WaitForSeconds(leaveAfter);
                Debug.Log($"{k_Log}Leaving the table.");
                game.Disconnect();
            }
        }

        IEnumerator LogPlayers()
        {
            int last = -1;
            while (XRINetworkGameManager.Connected.Value)
            {
                int players = FindObjectsByType<XRINetworkPlayer>(FindObjectsSortMode.None).Length;
                if (players != last)
                {
                    Debug.Log($"{k_Log}{players} player(s) at the table.");
                    last = players;
                }
                yield return new WaitForSeconds(1f);
            }
        }
    }
}

// Adds the Edgegap components at startup, so the template's scenes and prefabs stay untouched.
// - Dedicated server build (Linux Dedicated Server): EdgegapServerLifecycle (self-stop when the table is empty)
//   and EdgegapRoomServer (Server Browser listing). XRINetworkGameManager starts the NGO server.
// - Client build: EdgegapMatchmakingClient (starts a server for a new table) and EdgegapRoomBrowser
//   (room list, room codes, seat reservations), used by LobbyManager.
//
// Command-line overrides (scripted tests, and Edgegap's UNITY_COMMANDLINE_ARGS):
//   -edgegapListenPort <port>          server listen port when ARBITRIUM_PORT_GAMEPORT_INTERNAL is not set
//   -edgegapMatchmakerUrl <url>        -edgegapAuthToken <matchmaker auth token>
//   -edgegapServerBrowserUrl <url>     -edgegapServerBrowserToken <server browser client token>
//   -edgegapQuitAfter <seconds>        quit after this long
// Test flags handled by EdgegapTestDriver (XRMP): -edgegapConnect, -edgegapQuickJoin, -edgegapCreateRoom, ...
using System;
using UnityEngine;

namespace Edgegap.MRTabletop
{
    public static class EdgegapBootstrap
    {
        public static EdgegapSettings Settings { get; private set; }
        public static EdgegapServerLifecycle Server { get; private set; }
        public static EdgegapRoomServer RoomServer { get; private set; }
        public static EdgegapMatchmakingClient Matchmaker { get; private set; }
        public static EdgegapRoomBrowser RoomBrowser { get; private set; }

        public static bool IsServerBuild
        {
            get
            {
#if UNITY_SERVER
                return true;
#else
                return false;
#endif
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Initialize()
        {
            Settings = Resources.Load<EdgegapSettings>(EdgegapSettings.ResourcePath);
            if (Settings == null)
            {
                Debug.LogWarning("Edgegap | No Resources/EdgegapSettings asset, using defaults.");
                Settings = ScriptableObject.CreateInstance<EdgegapSettings>();
            }
            else
            {
                // Work on a copy: command-line overrides must not change the asset in the Editor.
                Settings = UnityEngine.Object.Instantiate(Settings);
            }

            ApplyCommandLine(Settings);

            var go = new GameObject("Edgegap");
            UnityEngine.Object.DontDestroyOnLoad(go);

            if (float.TryParse(Arg("-edgegapQuitAfter"), out float quitAfter))
                go.AddComponent<EdgegapQuitTimer>().Seconds = quitAfter;

            if (IsServerBuild)
            {
                Server = go.AddComponent<EdgegapServerLifecycle>();
                Server.PortName = Settings.PortName;
                Server.FirstPlayerTimeoutSeconds = Settings.FirstPlayerTimeoutSeconds;
                Server.EmptyServerTimeoutSeconds = Settings.EmptyServerTimeoutSeconds;

                RoomServer = go.AddComponent<EdgegapRoomServer>();
                RoomServer.SlotName = Settings.SlotName;
                RoomServer.PortName = Settings.PortName;
                RoomServer.Initialize();
                Server.BeforeStop = RoomServer.Delete;
                return;
            }

            Matchmaker = go.AddComponent<EdgegapMatchmakingClient>();
            Matchmaker.BaseUrl = Settings.MatchmakerUrl;
            Matchmaker.AuthToken = Settings.MatchmakerAuthToken;
            Matchmaker.PortName = Settings.PortName;

            RoomBrowser = new EdgegapRoomBrowser(
                Settings.ServerBrowserUrl, Settings.ServerBrowserClientToken, Settings.SlotName, Settings.PortName);
        }

        /// <summary>Server listen port: the app version's internal port on Edgegap, else the settings or -edgegapListenPort.</summary>
        public static ushort ServerListenPort()
        {
            string internalPort = Environment.GetEnvironmentVariable(
                $"ARBITRIUM_PORT_{Settings.PortName.ToUpperInvariant()}_INTERNAL");
            return ushort.TryParse(internalPort, out ushort p) ? p : Settings.ListenPort;
        }

        static void ApplyCommandLine(EdgegapSettings s)
        {
            if (ushort.TryParse(Arg("-edgegapListenPort"), out ushort listenPort)) s.ListenPort = listenPort;
            if (Arg("-edgegapMatchmakerUrl") is string url) s.MatchmakerUrl = url;
            if (Arg("-edgegapAuthToken") is string token) s.MatchmakerAuthToken = token;
            if (Arg("-edgegapServerBrowserUrl") is string sbUrl) s.ServerBrowserUrl = sbUrl;
            if (Arg("-edgegapServerBrowserToken") is string sbToken) s.ServerBrowserClientToken = sbToken;
            if (float.TryParse(Arg("-edgegapEmptySeconds"), out float empty)) s.EmptyServerTimeoutSeconds = empty;
        }

        public static bool HasFlag(string name) => Array.IndexOf(Environment.GetCommandLineArgs(), name) >= 0;

        public static string Arg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}

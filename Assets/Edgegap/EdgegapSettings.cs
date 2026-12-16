// Edgegap settings, edited on Assets/Edgegap/Resources/EdgegapSettings.asset.
// EdgegapBootstrap reads them at startup; command-line flags override them for tests.
using UnityEngine;

namespace Edgegap.MRTabletop
{
    [CreateAssetMenu(fileName = "EdgegapSettings", menuName = "Edgegap/Settings")]
    public class EdgegapSettings : ScriptableObject
    {
        public const string ResourcePath = "EdgegapSettings";

        [Header("Dedicated Server")]
        [Tooltip("UDP port the server listens on when ARBITRIUM_PORT_GAMEPORT_INTERNAL is not set (local runs). "
            + "On Edgegap the app version's internal port is used.")]
        public ushort ListenPort = 7777;

        [Tooltip("Port name on the Edgegap app version.")]
        public string PortName = "gameport";

        [Tooltip("Stop the Edgegap deployment if nobody connects within this time.")]
        public float FirstPlayerTimeoutSeconds = 120f;

        [Tooltip("Stop the Edgegap deployment once all players have been gone for this long.")]
        public float EmptyServerTimeoutSeconds = 30f;

        [Header("Edgegap Matchmaker (starts a server for each new table)")]
        [Tooltip("Matchmaker API URL from the Edgegap dashboard.")]
        public string MatchmakerUrl = "";

        [Tooltip("Matchmaker Auth Token from the Edgegap dashboard. Safe to ship in clients: it grants no Edgegap account access.")]
        public string MatchmakerAuthToken = "";

        [Tooltip("Matchmaker profile that starts a new table server for one player.")]
        public string NewTableProfile = "new-table";

        [Header("Edgegap Server Browser (room list, room codes, seats)")]
        [Tooltip("Server Browser URL from the Edgegap dashboard.")]
        public string ServerBrowserUrl = "";

        [Tooltip("Server Browser Client Token. Clients list rooms and reserve seats with it. "
            + "Servers get the Server Token from the app version's SB_SERVER_TOKEN variable, never from here.")]
        public string ServerBrowserClientToken = "";

        [Tooltip("Slot name used for every table's seats.")]
        public string SlotName = "table";
    }
}

// Edgegap: rewritten. Unity Lobby + Relay are replaced by Edgegap services, with the same public methods so
// the template's UI keeps working:
// - A new table (Create Room, or Quick Join when no public table has a free seat) asks the Edgegap Matchmaker
//   for a dedicated server ("new-table" profile). The creator's room name, privacy and player limit are sent to
//   that server when connecting; the server then lists itself in the Edgegap Server Browser.
// - The room list, Join by room code and Quick Join read the Edgegap Server Browser, reserve a seat, and
//   connect straight to the table's server (no relay, no host).
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Edgegap.MRTabletop;
using Unity.XR.CoreUtils.Bindings.Variables;
using UnityEngine;

namespace XRMultiplayer
{
    /// <summary>
    /// A table: one Edgegap dedicated server. Replaces Unity Lobby's <c>Lobby</c> in the template.
    /// </summary>
    public class RoomInfo
    {
        /// <summary>Edgegap deployment (request) ID of the table's server.</summary>
        public string Id;
        public string Name;
        /// <summary>Code other players type to join (also works for private tables).</summary>
        public string LobbyCode;
        public bool IsPrivate;
        public int MaxPlayers;
        public int PlayerCount;
        /// <summary>Seats nobody holds or reserved.</summary>
        public int AvailableSlots;
        /// <summary>City of the server.</summary>
        public string Region;
        public string Version;
        /// <summary>Server public IP and external UDP port.</summary>
        public string Address;
        public ushort Port;
        /// <summary>True when this client asked for the table: its settings go to the server on connect.</summary>
        public bool IsNewTable;
    }

    /// <summary>
    /// Finds, creates and joins tables with the Edgegap Matchmaker and Server Browser.
    /// </summary>
    public class LobbyManager : MonoBehaviour
    {
        // Kept for compatibility with code that read Unity Lobby data keys.
        public const string k_RegionKeyIdentifier = "r";

        [Tooltip("Not used with Edgegap: every client only lists tables of its own build version.")]
        public bool allowDifferentScenes = false;

        [Tooltip("Not used with Edgegap.")]
        public bool hideEditorFromLobby = false;

        // Action that gets invoked when you fail to connect to a lobby. Primarily used for noting failure messages.
        public Action<string> OnLobbyFailed;

        /// <summary>The table this client is joining or playing at.</summary>
        public RoomInfo connectedLobby
        {
            get => m_ConnectedLobby;
            set => m_ConnectedLobby = value;
        }
        RoomInfo m_ConnectedLobby;

        /// <summary>
        /// Subscribe to this bindable string for status updates from this class
        /// </summary>
        public static IReadOnlyBindableVariable<string> status
        {
            get => m_Status;
        }
        readonly static BindableVariable<string> m_Status = new("");

        const string k_DebugPrepend = "<color=#EC0CFA>[Lobby Manager]</color> ";

        static EdgegapRoomBrowser Browser => EdgegapBootstrap.RoomBrowser;
        static EdgegapMatchmakingClient Matchmaker => EdgegapBootstrap.Matchmaker;

        /// <summary>
        /// Joins the fullest public table with a free seat; opens a new public table when there is none.
        /// </summary>
        public async Task<RoomInfo> QuickJoinLobby()
        {
            if (Browser != null && Browser.IsConfigured)
            {
                try
                {
                    SetStatus("Looking for a table");
                    foreach (var room in await Browser.ListJoinableRooms())
                    {
                        if (await TryReserve(room, reportFailure: false))
                            return Connected(ToRoomInfo(room));
                    }
                }
                catch (Exception e)
                {
                    Utils.Log($"{k_DebugPrepend}Server Browser unavailable, opening a new table.\n{e.Message}", 1);
                }
            }

            SetStatus("No open table. Opening a new one");
            return await CreateLobby();
        }

        /// <summary>
        /// Joins a listed table, or the table with this room code.
        /// </summary>
        public async Task<RoomInfo> JoinLobby(RoomInfo lobby = null, string roomCode = null)
        {
            try
            {
                if (Browser == null || !Browser.IsConfigured)
                    return Fail("Room list isn't set up: add the Server Browser URL and Client Token to Assets/Edgegap/Resources/EdgegapSettings.");

                EdgegapRoom room;
                if (!string.IsNullOrEmpty(roomCode))
                {
                    SetStatus($"Finding room {roomCode}");
                    room = await Browser.FindByCode(roomCode);
                    if (room == null)
                        return Fail("Room not found. Please check the code.");
                }
                else if (lobby != null)
                {
                    room = new EdgegapRoom
                    {
                        RequestId = lobby.Id, Name = lobby.Name, RoomCode = lobby.LobbyCode, IsPrivate = lobby.IsPrivate,
                        Version = lobby.Version, MaxPlayers = lobby.MaxPlayers, Players = lobby.PlayerCount,
                        JoinableSeats = lobby.AvailableSlots, City = lobby.Region, PublicIp = lobby.Address, Port = lobby.Port,
                    };
                }
                else
                {
                    return await QuickJoinLobby();
                }

                if (room.Version != Application.version)
                    return Fail($"This table runs version {room.Version}, you have {Application.version}.");

                if (!await TryReserve(room, reportFailure: true))
                    return null;

                return Connected(ToRoomInfo(room));
            }
            catch (Exception e)
            {
                Utils.Log($"{k_DebugPrepend}{e}", 1);
                return Fail("Failed to Join Lobby.");
            }
        }

        /// <summary>
        /// Opens a new table: the Edgegap Matchmaker starts a dedicated server near this player.
        /// </summary>
        public Task<RoomInfo> CreateLobby(string roomName = null, bool isPrivate = false, int playerCount = XRINetworkGameManager.maxPlayers)
        {
            var result = new TaskCompletionSource<RoomInfo>();
            if (Matchmaker == null || string.IsNullOrWhiteSpace(Matchmaker.BaseUrl))
            {
                result.SetResult(Fail("Matchmaker isn't set up: add its URL and Auth Token to Assets/Edgegap/Resources/EdgegapSettings."));
                return result.Task;
            }

            string lobbyName = string.IsNullOrEmpty(roomName) ? $"{XRINetworkGameManager.LocalPlayerName.Value}'s Table" : roomName;
            SetStatus("Starting a server for your table");

            Matchmaker.FindMatch(
                EdgegapBootstrap.Settings.NewTableProfile,
                assignment =>
                {
                    Utils.Log($"{k_DebugPrepend}New table '{lobbyName}' on {assignment.PublicIp}:{assignment.Port} ({assignment.RequestId}).");
                    result.TrySetResult(Connected(new RoomInfo
                    {
                        Id = assignment.RequestId,
                        Name = lobbyName,
                        IsPrivate = isPrivate,
                        MaxPlayers = Mathf.Clamp(playerCount, 1, XRINetworkGameManager.maxPlayers),
                        PlayerCount = 0,
                        Version = Application.version,
                        Address = assignment.PublicIp,
                        Port = assignment.Port,
                        IsNewTable = true,
                    }));
                },
                reason => result.TrySetResult(Fail(reason)));

            return result.Task;
        }

        /// <summary>Test and LAN path: join a table server by address, without the Server Browser.</summary>
        public RoomInfo JoinAddress(string address, ushort port, bool asNewTable, string roomName = null, bool isPrivate = false, int playerCount = XRINetworkGameManager.maxPlayers)
        {
            return Connected(new RoomInfo
            {
                Id = $"{address}:{port}",
                Name = string.IsNullOrEmpty(roomName) ? $"{XRINetworkGameManager.LocalPlayerName.Value}'s Table" : roomName,
                IsPrivate = isPrivate,
                MaxPlayers = Mathf.Clamp(playerCount, 1, XRINetworkGameManager.maxPlayers),
                Version = Application.version,
                Address = address,
                Port = port,
                IsNewTable = asNewTable,
            });
        }

        /// <summary>
        /// Asks the table server to rename the table (any seated player may).
        /// </summary>
        public void UpdateLobbyName(string lobbyName)
        {
            if (m_ConnectedLobby == null || XRINetworkGameManager.Instance == null)
            {
                Utils.Log($"{k_DebugPrepend}Not at a table.");
                return;
            }
            XRINetworkGameManager.Instance.RequestRoomSettings(lobbyName, m_ConnectedLobby.IsPrivate);
        }

        /// <summary>
        /// Asks the table server to make the table private (hidden from the list, joinable by code) or public.
        /// </summary>
        public void UpdateRoomPrivacy(bool privateRoom)
        {
            if (m_ConnectedLobby == null || XRINetworkGameManager.Instance == null)
            {
                Utils.Log($"{k_DebugPrepend}Not at a table.");
                return;
            }
            XRINetworkGameManager.Instance.RequestRoomSettings(m_ConnectedLobby.Name, privateRoom);
        }

        /// <summary>
        /// Called when leaving a table or cancelling. The server frees the seat when the connection closes.
        /// </summary>
        public Task<bool> RemovePlayerFromLobby(string playerId)
        {
            if (Matchmaker != null && Matchmaker.IsSearching)
                Matchmaker.CancelMatchmaking();

            bool wasConnected = m_ConnectedLobby != null;
            m_ConnectedLobby = null;
            return Task.FromResult(wasConnected);
        }

        /// <summary>
        /// Public tables of this build version, for the room list.
        /// </summary>
        public static async Task<List<RoomInfo>> GetLobbiesAsync()
        {
            var rooms = new List<RoomInfo>();
            if (Browser == null || !Browser.IsConfigured)
                return rooms;

            try
            {
                foreach (var room in await Browser.ListPublicRooms())
                    rooms.Add(ToRoomInfo(room));
            }
            catch (Exception e)
            {
                Utils.Log($"{k_DebugPrepend}Couldn't list tables.\n{e.Message}", 1);
            }
            return rooms;
        }

        /// <summary>True when the table should be hidden from the list (the server filters most of them already).</summary>
        public static bool CheckForLobbyFilter(RoomInfo lobby) => lobby.IsPrivate;

        /// <summary>True when the table runs another build version.</summary>
        public static bool CheckForIncompatibilityFilter(RoomInfo lobby) => lobby.Version != Application.version;

        public static bool CanJoinLobby(RoomInfo lobby)
        {
            var current = XRINetworkGameManager.Instance.lobbyManager.connectedLobby;
            return current == null || lobby.Id != current.Id;
        }

        async Task<bool> TryReserve(EdgegapRoom room, bool reportFailure)
        {
            SetStatus($"Reserving a seat at {room.Name}");
            string error = await Browser.ReserveSeat(room.RequestId, XRINetworkGameManager.AuthenicationId);
            if (error == null && string.IsNullOrEmpty(room.PublicIp))
                error = await Browser.ResolveConnection(room);
            if (error == null)
                return true;

            Utils.Log($"{k_DebugPrepend}{room.Name}: {error}", 1);
            if (reportFailure)
                Fail(error);
            return false;
        }

        static RoomInfo ToRoomInfo(EdgegapRoom room) => new RoomInfo
        {
            Id = room.RequestId,
            Name = room.Name,
            LobbyCode = room.RoomCode,
            IsPrivate = room.IsPrivate,
            MaxPlayers = room.MaxPlayers,
            PlayerCount = room.Players,
            AvailableSlots = room.JoinableSeats,
            Region = room.City,
            Version = room.Version,
            Address = room.PublicIp,
            Port = room.Port,
        };

        RoomInfo Connected(RoomInfo room)
        {
            m_ConnectedLobby = room;
            SetStatus("Connecting to table");
            return room;
        }

        RoomInfo Fail(string message)
        {
            Utils.Log($"{k_DebugPrepend}{message}", 1);
            OnLobbyFailed?.Invoke(message);
            return null;
        }

        static void SetStatus(string message)
        {
            m_Status.Value = message;
            Utils.Log($"{k_DebugPrepend}{message}");
        }
    }
}

// Client side of the Edgegap Server Browser: list tables, find one by room code, reserve a seat.
// Uses the Server Browser Client Token, which only allows listing and seat reservations.
// Reference: https://docs.edgegap.com/learn/server-browser
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using Edgegap.ServerBrowser;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Networking;

namespace Edgegap.MRTabletop
{
    /// <summary>A table (one Edgegap deployment) as listed by the Server Browser.</summary>
    public class EdgegapRoom
    {
        public string RequestId;
        public string Name;
        public string RoomCode;
        public bool IsPrivate;
        public string Version;
        public int MaxPlayers;
        public int Players;
        public int JoinableSeats;
        public string City;
        public string PublicIp;
        public ushort Port;
    }

    public class EdgegapRoomBrowser
    {
        readonly string m_BaseUrl;
        readonly string m_ClientToken;
        readonly string m_SlotName;
        readonly string m_PortName;

        public bool IsConfigured => !string.IsNullOrWhiteSpace(m_BaseUrl) && !string.IsNullOrWhiteSpace(m_ClientToken);

        public EdgegapRoomBrowser(string baseUrl, string clientToken, string slotName, string portName)
        {
            m_BaseUrl = baseUrl?.Trim().TrimEnd('/');
            m_ClientToken = clientToken?.Trim();
            m_SlotName = slotName;
            m_PortName = portName;
        }

        /// <summary>Public tables for this game version with at least one free seat, most players first.</summary>
        public Task<List<EdgegapRoom>> ListPublicRooms(int limit = 20) =>
            List($"metadata.is_private eq false and metadata.version eq '{Escape(Application.version)}'",
                "total_joinable_seats asc", limit);

        /// <summary>Public tables with a free seat, fullest first (Quick Join fills tables before opening new ones).</summary>
        public Task<List<EdgegapRoom>> ListJoinableRooms(int limit = 10) =>
            List($"metadata.is_private eq false and metadata.version eq '{Escape(Application.version)}' "
                + "and total_joinable_seats ge 1", "total_joinable_seats asc", limit);

        /// <summary>The table with this room code (public or private), or null.</summary>
        public async Task<EdgegapRoom> FindByCode(string roomCode)
        {
            var rooms = await List($"metadata.room_code eq '{Escape(roomCode.ToUpperInvariant())}'", null, 1);
            return rooms.Count > 0 ? rooms[0] : null;
        }

        /// <summary>Reserve one seat at a table before connecting. The server confirms it when the player joins.</summary>
        public async Task<string> ReserveSeat(string requestId, string playerId)
        {
            var body = new ReservationsDTO { Users = new List<ReservationsUserDTO> { new() { UserID = playerId } } };
            var (code, text) = await Send("POST",
                $"{m_BaseUrl}/server-instances/{requestId}/slots/{m_SlotName}/reservations", body.ToString());
            if (code >= 200 && code < 300)
                return null;
            return code == 409 ? "This table is full."
                : code == 404 ? "This table is closed."
                : $"Couldn't reserve a seat ({code}).";
        }

        async Task<List<EdgegapRoom>> List(string filter, string order, int limit)
        {
            var query = new List<string> { $"$filter={Uri.EscapeDataString(filter)}", $"limit={limit}" };
            if (!string.IsNullOrEmpty(order))
                query.Add($"$orderby={Uri.EscapeDataString(order)}");

            var (code, text) = await Send("GET", $"{m_BaseUrl}/server-instances?{string.Join("&", query)}", null);
            if (code < 200 || code >= 300)
                throw new Exception($"Server Browser list failed ({code}): {text}");

            var response = JsonConvert.DeserializeObject<InstanceListResponseDTO<RoomMetadataDTO, TableSlotMetadataDTO>>(text);
            var rooms = new List<EdgegapRoom>();
            foreach (var instance in response?.ServerInstances ?? new())
            {
                if (ToRoom(instance) is EdgegapRoom room)
                    rooms.Add(room);
            }
            return rooms;
        }

        /// <summary>
        /// Fill in the table's address. Lists don't carry connection details: read them from the instance
        /// once the seat is reserved. Returns an error message, or null on success.
        /// </summary>
        public async Task<string> ResolveConnection(EdgegapRoom room)
        {
            var (code, text) = await Send("GET", $"{m_BaseUrl}/server-instances/{room.RequestId}", null);
            if (code == 404)
                return "This table is closed.";
            if (code < 200 || code >= 300)
                return $"Couldn't reach the table ({code}).";

            var instance = JsonConvert.DeserializeObject<InstanceDTO<RoomMetadataDTO, TableSlotMetadataDTO>>(text);
            if (instance?.Server?.Ports == null || !instance.Server.Ports.TryGetValue(m_PortName, out var port)
                || !ushort.TryParse(port.External, out ushort externalPort))
                return "This table has no game port.";

            room.PublicIp = instance.Server.PublicIP;
            room.Port = externalPort;
            return null;
        }

        EdgegapRoom ToRoom(InstanceDTO<RoomMetadataDTO, TableSlotMetadataDTO> instance)
        {
            if (instance == null)
                return null;

            ushort externalPort = 0;
            if (instance.Server?.Ports != null && instance.Server.Ports.TryGetValue(m_PortName, out var port))
                ushort.TryParse(port.External, out externalPort);

            var meta = instance.Metadata ?? new RoomMetadataDTO();
            return new EdgegapRoom
            {
                RequestId = instance.RequestID,
                Name = string.IsNullOrEmpty(meta.Name) ? "Table" : meta.Name,
                RoomCode = meta.RoomCode,
                IsPrivate = meta.IsPrivate ?? false,
                Version = meta.Version,
                MaxPlayers = meta.MaxPlayers ?? 0,
                Players = meta.Players ?? 0,
                JoinableSeats = instance.TotalJoinableSeats,
                City = meta.City,
                PublicIp = instance.Server?.PublicIP,
                Port = externalPort,
            };
        }

        async Task<(long code, string text)> Send(string method, string url, string json)
        {
            using var request = new UnityWebRequest(url, method)
            {
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = 10,
            };
            if (json != null)
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                request.SetRequestHeader("Content-Type", "application/json");
            }
            request.SetRequestHeader("Authorization", m_ClientToken);

            var operation = request.SendWebRequest();
            var done = new TaskCompletionSource<bool>();
            operation.completed += _ => done.TrySetResult(true);
            await done.Task;

            return (request.responseCode, request.downloadHandler?.text);
        }

        static string Escape(string value) => (value ?? "").Replace("'", "''");
    }
}

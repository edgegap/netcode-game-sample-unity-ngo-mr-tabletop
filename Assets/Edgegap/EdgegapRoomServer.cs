// Server side of the Edgegap Server Browser, on each table server.
// - Publishes the table (name, room code, private flag, version, seats) once the first player set it up.
// - Confirms seat reservations as players join, frees seats as they leave, keeps metadata current.
// - Deletes the listing before the server stops.
// The Server Token comes from the app version's SB_SERVER_TOKEN variable (and the URL from SB_BASE_URL).
// Reference: https://docs.edgegap.com/learn/server-browser
using System;
using System.Collections;
using System.Collections.Generic;
using Edgegap.ServerBrowser;
using UnityEngine;

namespace Edgegap.MRTabletop
{
    [DisallowMultipleComponent]
    public class EdgegapRoomServer : MonoBehaviour
    {
        public string SlotName = "table";
        public string PortName = "gameport";

        public bool IsListed => m_Agent?.Instance.Current?.RequestID != null;

        ServerAgent<RoomMetadataDTO, TableSlotMetadataDTO> m_Agent;
        DeploymentEnvironmentDTO m_Env;
        RoomMetadataDTO m_Room;
        bool m_Healthy, m_DiscoverRequested, m_Deleted;
        int m_Players;

        /// <summary>Start talking to the Server Browser. Returns false outside Edgegap or without SB variables.</summary>
        public bool Initialize()
        {
            IDictionary env = Environment.GetEnvironmentVariables();
            string baseUrl = env["SB_BASE_URL"] as string;
            string serverToken = env["SB_SERVER_TOKEN"] as string;
            if (string.IsNullOrEmpty(env["ARBITRIUM_REQUEST_ID"] as string)
                || string.IsNullOrEmpty(baseUrl) || string.IsNullOrEmpty(serverToken))
            {
                Debug.LogWarning("Edgegap Rooms | SB_BASE_URL / SB_SERVER_TOKEN not set (or not on Edgegap): "
                    + "this table won't be listed in the Server Browser.");
                return false;
            }

            m_Env = new DeploymentEnvironmentDTO(env);
            m_Agent = new ServerAgent<RoomMetadataDTO, TableSlotMetadataDTO>(
                this, baseUrl.Trim().TrimEnd('/'), serverToken.Trim(),
                acceptExpiredReservations: true, // a slow headset may connect after its reservation expired
                updateMode: UpdateMode.Greedy);

            m_Agent.Initialize(OnMonitor, OnInstance, OnConfirmations);
            return true;
        }

        /// <summary>Publish or update the table. Called when the creator sets it up and on rename / privacy changes.</summary>
        public void SetRoom(string name, string roomCode, bool isPrivate, int maxPlayers)
        {
            int previousMax = m_Room?.MaxPlayers ?? maxPlayers;
            m_Room = new RoomMetadataDTO
            {
                Name = name,
                RoomCode = roomCode,
                IsPrivate = isPrivate,
                Version = Application.version,
                MaxPlayers = maxPlayers,
                Players = m_Players,
                City = m_Env?.Location?.City,
            };

            if (m_Agent == null)
                return;

            if (!IsListed)
            {
                TryDiscover();
                return;
            }

            m_Agent.UpdateInstance(m_Room);
            if (maxPlayers != previousMax)
                m_Agent.UpdateSlot(new SlotUpdateDTO<TableSlotMetadataDTO>(SlotName, maxPlayers - previousMax));
        }

        /// <summary>A player connected: confirm their reservation (or take a seat for them if they had none).</summary>
        public void PlayerJoined(string playerId)
        {
            m_Players++;
            if (m_Agent == null || !IsListed)
                return;
            m_Agent.ConfirmReservation(playerId);
            UpdatePlayerCount();
        }

        /// <summary>A player left: give their seat back.</summary>
        public void PlayerLeft()
        {
            m_Players = Math.Max(0, m_Players - 1);
            if (m_Agent == null || !IsListed)
                return;
            m_Agent.UpdateSlot(new SlotUpdateDTO<TableSlotMetadataDTO>(SlotName, 1));
            UpdatePlayerCount();
        }

        /// <summary>Remove the table from the list (before stopping).</summary>
        public void Delete()
        {
            if (m_Deleted || m_Agent == null || !IsListed)
                return;
            m_Deleted = true;
            m_Agent.DeleteInstance();
        }

        void OnApplicationQuit() => Delete();

        void UpdatePlayerCount()
        {
            if (m_Room == null)
                return;
            m_Room.Players = m_Players;
            m_Agent.UpdateInstance(m_Room);
        }

        void TryDiscover()
        {
            if (!m_Healthy || m_Room == null || m_DiscoverRequested || m_Deleted)
                return;
            m_DiscoverRequested = true;

            int maxPlayers = m_Room.MaxPlayers ?? 4;
            m_Agent.DiscoverInstance(new InstanceDTO<RoomMetadataDTO, TableSlotMetadataDTO>
            {
                RequestID = m_Env.RequestID,
                Metadata = m_Room,
                Server = new DeploymentDTO
                {
                    Fqdn = m_Env.Fqdn,
                    PublicIP = m_Env.PublicIP,
                    Ports = m_Env.PortMapping,
                    Location = m_Env.Location,
                },
                Slots = new List<SlotDTO<TableSlotMetadataDTO>>
                {
                    // Players already at the table (the creator) hold seats without a reservation.
                    new() { Name = SlotName, AvailableSeats = (uint)Math.Max(0, maxPlayers - m_Players) },
                },
            });
        }

        void OnMonitor(Observable<MonitorResponseDTO> monitor, ObservableActionType action, string message)
        {
            if (action == ObservableActionType.Update && message == "healthy")
            {
                m_Healthy = true;
                TryDiscover();
            }
            else if (action == ObservableActionType.Error || message == "unhealthy")
            {
                Debug.LogWarning("Edgegap Rooms | Server Browser unavailable; the table stays playable but unlisted.");
            }
        }

        void OnInstance(Observable<InstanceDTO<RoomMetadataDTO, TableSlotMetadataDTO>> instance,
            ObservableActionType action, string message)
        {
            if (message == "discovered")
                Debug.Log($"Edgegap Rooms | Listed table '{m_Room?.Name}' code {m_Room?.RoomCode} "
                    + $"(private: {m_Room?.IsPrivate}).");
            else if (action == ObservableActionType.Error && message.StartsWith("discovery failed"))
                m_DiscoverRequested = false; // retried on the next SetRoom
        }

        void OnConfirmations(Observable<ConfirmReservationsResponseDTO> confirmations,
            ObservableActionType action, string message)
        {
            if (action != ObservableActionType.Update || message != "confirmed")
                return;

            // Players who joined without a reservation (a matchmaker-assigned creator, a direct test connection)
            // still take a seat: the agent only removes seats for accepted and expired reservations.
            int unknown = confirmations.Current?.UnknownIDs?.Count ?? 0;
            if (unknown > 0)
                m_Agent.UpdateSlot(new SlotUpdateDTO<TableSlotMetadataDTO>(SlotName, -unknown));
        }
    }
}

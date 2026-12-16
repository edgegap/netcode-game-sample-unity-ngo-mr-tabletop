// Modified by Edgegap: Vivox voice chat removed, so the project needs no Unity Gaming Services or Unity Cloud link.
// This class keeps the template's public members (used by the player options and lobby UI, and wired in scenes)
// and does nothing. To add voice back, run a voice service keyed by the table's server (the Edgegap deployment
// ID in XRINetworkGameManager.Instance.lobbyManager.connectedLobby.Id) and drive it from here.
using System.Collections.Generic;
using Unity.XR.CoreUtils.Bindings.Variables;
using UnityEngine;

namespace XRMultiplayer
{
    /// <summary>Distance falloff models, kept from the Vivox API for the template's settings UI.</summary>
    public enum AudioFadeModel
    {
        InverseByDistance = 0,
        LinearByDistance = 1,
        ExponentialByDistance = 2,
    }

    /// <summary>
    /// Voice chat placeholder (Vivox removed). Microphone permission and mute state still work locally.
    /// </summary>
    public class VoiceChatManager : MonoBehaviour
    {
        public static BindableVariable<bool> s_HasMicrophonePermission = new(false);

        /// <summary>Kept for compatibility; always empty.</summary>
        public static Dictionary<string, XRINetworkPlayer> m_PlayersDictionary = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_HasMicrophonePermission = new BindableVariable<bool>(false);
            m_PlayersDictionary = new Dictionary<string, XRINetworkPlayer>();
        }

        public IReadOnlyBindableVariable<bool> selfMuted => m_SelfMuted;
        readonly BindableVariable<bool> m_SelfMuted = new(false);

        public IReadOnlyBindableVariable<string> connectionStatus => m_ConnectionStatus;
        readonly BindableVariable<string> m_ConnectionStatus = new("Not included in this sample");

        [Header("Voice Chat Properties (unused)")]
        [SerializeField] int m_AudibleDistance = 32;
        [SerializeField] int m_ConversationalDistance = 7;
        [SerializeField] float m_AudioFadeIntensity = 1.0f;
        [SerializeField] AudioFadeModel m_AudioFadeModel = AudioFadeModel.LinearByDistance;

        public int AudibleDistance { get => m_AudibleDistance; set => m_AudibleDistance = value; }
        public int ConversationalDistance { get => m_ConversationalDistance; set => m_ConversationalDistance = value; }
        public float AudioFadeIntensity { get => m_AudioFadeIntensity; set => m_AudioFadeIntensity = value; }
        public AudioFadeModel AudioFadeModel { get => m_AudioFadeModel; set => m_AudioFadeModel = value; }

        public void EnableVoiceChat() { }
        public void Reconnect() { }
        public void LogOut() { }
        public void Disconnect() { }
        public void Set3DAudio(Transform localPlayerHeadTransform) { }
        public void SetInputVolume(float volume) { }
        public void SetOutputVolume(float volume) { }

        public void ToggleSelfMute(bool setManual = false, bool mutedOverrideValue = false)
        {
            m_SelfMuted.Value = setManual ? mutedOverrideValue : !m_SelfMuted.Value;
        }
    }
}

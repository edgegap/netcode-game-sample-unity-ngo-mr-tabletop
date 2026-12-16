using System;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;

#if HAS_MPPM
using UnityEngine.XR.Interaction.Toolkit.UI;
#endif

#if UNITY_EDITOR

#if HAS_PARRELSYNC
using ParrelSync;
#endif

#endif

namespace XRMultiplayer
{
    public class AuthenticationManager : MonoBehaviour
    {
        const string k_DebugPrepend = "<color=#938FFF>[Authentication Manager]</color> ";

        /// <summary>
        /// The argument ID to search for in the command line args.
        /// </summary>
        const string k_playerArgID = "PlayerArg";

        /// <summary>
        /// Determines if the AuthenticationManager should use command line args to determine the player ID when launching a build.
        /// </summary>
        [SerializeField] bool m_UseCommandLineArgs = true;

#if HAS_MPPM

        const string k_MppmEditorName = "-name";
        const string k_MppmCloneProcess = "--virtual-project-clone";

        bool m_IsVirtualPlayer;

        /// <summary>
        /// The XRUIInputModule that is used to control the XRUI -- Cache this value and it with the MPPM virtual players.
        /// </summary>
        public XRUIInputModule inputModule
        {
            get
            {
                if (m_InputModule == null)
                {
                    m_InputModule = FindAnyObjectByType<XRUIInputModule>();
                }
                return m_InputModule;
            }
        }

        XRUIInputModule m_InputModule;
#endif

        // Edgegap: Unity Authentication (UGS) removed. Players get a local, stable ID instead: it identifies them
        // to the Edgegap Server Browser (seat reservations) and to the table server (connection payload).
        static bool s_Authenticated;
        const string k_PlayerIdPrefsKey = "edgegap_player_id";

        /// <summary>
        /// Creates (once) and loads this player's ID. Editor clones and builds started with PlayerArg:&lt;name&gt;
        /// get their own ID, so several local players can join the same table.
        /// </summary>
        public virtual Task<bool> Authenticate()
        {
            string profile = "Player";
#if UNITY_EDITOR
            profile = "Editor";
#if HAS_MPPM
            profile += CheckMPPM();
#elif HAS_PARRELSYNC
            profile += CheckParrelSync();
#endif
#endif
            if (!Application.isEditor && m_UseCommandLineArgs)
            {
                profile += GetPlayerIDArg();
            }
            profile = SanitizeString(profile);

            string key = $"{k_PlayerIdPrefsKey}_{profile}";
            string id = PlayerPrefs.GetString(key, "");
            if (string.IsNullOrEmpty(id))
            {
                id = $"{profile}-{Guid.NewGuid():N}".ToLowerInvariant();
                PlayerPrefs.SetString(key, id);
                PlayerPrefs.Save();
            }

            XRINetworkGameManager.AuthenicationId = id;
            s_Authenticated = true;
            Utils.Log($"{k_DebugPrepend}Player ID {id}");
            return Task.FromResult(true);
        }

        public static bool IsAuthenticated() => s_Authenticated;

        static string GetPlayerIDArg()
        {
            string playerID = "";
            string[] args = Environment.GetCommandLineArgs();
            foreach (string arg in args)
            {
                if (arg.ToLower().Contains(k_playerArgID.ToLower()))
                {
                    var splitArgs = arg.Split(':');
                    if (splitArgs.Length > 0)
                    {
                        playerID += splitArgs[1];
                    }
                }
            }
            return playerID;
        }

        static string SanitizeString(string playerId)
        {
            if (string.IsNullOrEmpty(playerId))
            {
                return string.Empty;
            }

            // Define the regular expression pattern to match characters that are NOT alphanumeric, dash, or underscore.
            // \w matches [a-zA-Z0-9_] (alphanumeric and underscore)
            // \- matches the literal hyphen
            // The caret ^ inside the character set [] negates the set, matching anything NOT in the set.
            string pattern = @"[^\w-]";
            return Regex.Replace(playerId, pattern, "");
        }

#if UNITY_EDITOR
#if HAS_MPPM
        string CheckMPPM()
        {
            Utils.Log($"{k_DebugPrepend}MPPM Found");
            string mppmString = "";

            var arguments = Environment.GetCommandLineArgs();
            for (int i = 0; i < arguments.Length; ++i)
            {
                if (arguments[i] == k_MppmCloneProcess)
                {
                    m_IsVirtualPlayer = true;
                    inputModule.enableMouseInput = false;
                    inputModule.enableTouchInput = false;
                }
                if (arguments[i] == k_MppmEditorName && (i + 1) < arguments.Length)
                {
                    mppmString += arguments[i + 1];
                }
            }

            if (m_IsVirtualPlayer && string.IsNullOrEmpty(mppmString))
            {
                Utils.LogWarning("An MPPM virtual player was detected, but the Player Name was not set. This may cause authentication failures when trying to connect.");
            }

            return mppmString;
        }

        // This prevents the XRUIInputModule from throwing errors when MPPM is active but focus on the editor has not happened yet.
        void OnApplicationFocus(bool focus)
        {
            // Check to make sure it's an MPPM Virtual Player.
            if (focus && m_IsVirtualPlayer)
            {
                inputModule.enableMouseInput = true;
                inputModule.enableTouchInput = true;
            }
        }
#endif

#if HAS_PARRELSYNC
        string CheckParrelSync()
        {
            Utils.Log($"{k_DebugPrepend}ParrelSync Found");
            string pSyncString = "";
            if (ClonesManager.IsClone()) pSyncString += ClonesManager.GetArgument();
            return pSyncString;
        }
#endif
#endif
    }
}

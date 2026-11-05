#if !(UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX || STEAMWORKS_WIN || STEAMWORKS_LIN_OSX)
#define DISABLESTEAMWORKS
#endif
#if (STEAMWORKS_NET_PACKAGE || STEAMWORKS_NET) && !DISABLESTEAMWORKS
using System;
using System.IO;
using Steamworks;
using UnityEngine;

namespace PurrLobby.Providers
{
    // The callback pump must survive the lobby scene so Steam transport keeps working in-game.
    internal sealed class SteamApiRuntime : MonoBehaviour
    {
        private static SteamApiRuntime _instance;
        private bool _initialized;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _instance = null;

        internal static void EnsureInitialized()
        {
            if (_instance && _instance._initialized)
                return;

            if (!Packsize.Test() || !DllCheck.Test())
                throw new InvalidOperationException("Steamworks.NET native libraries do not match this build.");

            // Shortcuts can launch with a different working directory. Use the adjacent
            // test App ID without changing the working directory for the rest of the game.
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SteamAppId")))
            {
                var gameDirectory = Directory.GetParent(Application.dataPath).FullName;
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
                gameDirectory = Directory.GetParent(gameDirectory).FullName;
#endif
                var appIdPath = Path.Combine(gameDirectory, "steam_appid.txt");
                if (File.Exists(appIdPath))
                {
                    var appId = File.ReadAllText(appIdPath).Trim();
                    if (!uint.TryParse(appId, out var id) || id == 0)
                        throw new InvalidOperationException("steam_appid.txt must contain a valid numeric Steam App ID.");
                    Environment.SetEnvironmentVariable("SteamAppId", appId);
                }
            }

            if (!SteamAPI.Init())
                throw new InvalidOperationException("Could not connect to Steam. Open Steam and sign in, then try again. " +
                    "Direct-launch test builds need steam_appid.txt beside the executable.");

            var pump = new GameObject("Steam API Runtime");
            DontDestroyOnLoad(pump);
            _instance = pump.AddComponent<SteamApiRuntime>();
            _instance._initialized = true;
        }

        private void Update()
        {
            if (_initialized)
                SteamAPI.RunCallbacks();
        }

        private void OnDestroy()
        {
            if (_instance != this)
                return;
            _instance = null;
            if (_initialized)
            {
                _initialized = false;
                SteamAPI.Shutdown();
            }
        }
    }
}
#endif

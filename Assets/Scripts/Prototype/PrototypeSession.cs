using System;
using PurrLobby;
using PurrNet;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NoJaywalking.Prototype
{
    public static class PrototypeSession
    {
        public static bool Practice;
        public static bool LocalHost;
        public static bool LocalClient;
        public static string DisplayName = "Player";
        public static string Error;
        public static bool ReturningToMenu { get; private set; }
        public static bool HasFlag(string flag) => Array.IndexOf(Environment.GetCommandLineArgs(), flag) >= 0;
        public static bool TestMode
        {
            get
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                return HasFlag("-prototype-test");
#else
                return false;
#endif
            }
        }

        public static void ReturnToMenu()
        {
            if (ReturningToMenu)
            {
                return;
            }
            ReturningToMenu = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            var manager = NetworkManager.main;
            if (manager)
            {
                manager.StopClient();
                manager.StopServer();
                UnityEngine.Object.Destroy(manager.gameObject);
            }
            var holder = UnityEngine.Object.FindFirstObjectByType<LobbyDataHolder>();
            if (holder && holder.CurrentLobby.IsValid)
            {
                try
                {
                    if (ulong.TryParse(holder.CurrentLobby.LobbyId, out var id))
                    {
                        Steamworks.SteamMatchmaking.LeaveLobby(new Steamworks.CSteamID(id));
                    }
                }
                catch (Exception) { /* Steam may have already disconnected. */ }
                holder.SetCurrentLobby(default);
            }
            Practice = LocalHost = LocalClient = false;
            SceneManager.LoadScene("LobbySample");
            ReturningToMenu = false;
        }
    }
}

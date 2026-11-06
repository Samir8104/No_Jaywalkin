using PurrLobby;
using PurrLobby.Providers;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NoJaywalking.Prototype
{
    public sealed class LobbySampleMenu : MonoBehaviour
    {
        public LobbyManager lobbyManager;
        public ViewManager views;
        private static bool _handledLaunchArguments;
        private bool _loading;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetLaunchArguments() => _handledLaunchArguments = false;

        private void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Application.runInBackground = true;
            var provider = lobbyManager.CurrentProvider as SteamLobbyProvider;
            PrototypeSession.DisplayName = provider && provider.IsSteamClientAvailable
                ? Steamworks.SteamFriends.GetPersonaName() : "You";
            if (!string.IsNullOrEmpty(PrototypeSession.Error))
            {
                views.ShowError(PrototypeSession.Error);
                PrototypeSession.Error = null;
            }
            if (_handledLaunchArguments)
            {
                return;
            }
            _handledLaunchArguments = true;
            if (PrototypeSession.HasFlag("-practice"))
            {
                StartSingleplayer();
            }
            else if (PrototypeSession.HasFlag("-local-host") || PrototypeSession.HasFlag("-local-client"))
            {
                PrototypeSession.Practice = false;
                PrototypeSession.LocalHost = PrototypeSession.HasFlag("-local-host");
                PrototypeSession.LocalClient = !PrototypeSession.LocalHost;
                PrototypeSession.DisplayName = PrototypeSession.LocalHost ? "Local Host" : "Local Friend";
                SceneManager.LoadScene("ParkingLot");
            }
        }

        public void StartSingleplayer()
        {
            if (_loading)
            {
                return;
            }
            _loading = true;
            if (lobbyManager.CurrentLobby.IsValid)
            {
                lobbyManager.LeaveLobby();
            }
            PrototypeSession.Practice = true;
            PrototypeSession.LocalHost = PrototypeSession.LocalClient = false;
            PrototypeSession.Error = null;
            SceneManager.LoadScene("ParkingLot");
        }
    }
}

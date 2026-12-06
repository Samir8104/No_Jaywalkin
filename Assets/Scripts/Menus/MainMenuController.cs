using PurrLobby;
using PurrLobby.Providers;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NoJaywalking
{
    public sealed class MainMenuController : MonoBehaviour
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
            GameSessionManager.DisplayName = provider && provider.IsSteamClientAvailable
                ? Steamworks.SteamFriends.GetPersonaName() : "You";
            if (!string.IsNullOrEmpty(GameSessionManager.Error))
            {
                views.ShowError(GameSessionManager.Error);
                GameSessionManager.Error = null;
            }
            if (_handledLaunchArguments)
            {
                return;
            }
            _handledLaunchArguments = true;
            if (GameSessionManager.HasFlag("-practice"))
            {
                StartSingleplayer();
            }
            else if (GameSessionManager.HasFlag("-local-host") || GameSessionManager.HasFlag("-local-client"))
            {
                GameSessionManager.Practice = false;
                GameSessionManager.LocalHost = GameSessionManager.HasFlag("-local-host");
                GameSessionManager.LocalClient = !GameSessionManager.LocalHost;
                GameSessionManager.DisplayName = GameSessionManager.LocalHost ? "Local Host" : "Local Friend";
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
            GameSessionManager.Practice = true;
            GameSessionManager.LocalHost = GameSessionManager.LocalClient = false;
            GameSessionManager.Error = null;
            SceneManager.LoadScene("ParkingLot");
        }
    }
}

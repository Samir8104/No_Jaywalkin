using System.Collections;
using PurrLobby;
using PurrNet;
using PurrNet.Steam;
using PurrNet.Transports;
using Steamworks;
using UnityEngine;

namespace NoJaywalking
{
    public sealed class MatchConnectionManager : MonoBehaviour
    {
        public NetworkManager manager;
        public SteamTransport steamTransport;
        public UDPTransport localTransport;
        public GameManager match;
        private bool _connected;
        private float _started;

        private IEnumerator Start()
        {
            Application.runInBackground = true;
            if (GameSessionManager.Practice)
            {
                match.StartPractice();
                yield break;
            }
            manager.onClientConnectionState += ConnectionChanged;
            _started = Time.unscaledTime;
            yield return null;
            if (GameSessionManager.LocalHost || GameSessionManager.LocalClient)
            {
                manager.transport = localTransport;
                localTransport.address = "127.0.0.1";
                localTransport.serverPort = 52741;
                if (GameSessionManager.LocalHost)
                {
                    manager.StartHost();
                }
                else
                {
                    manager.StartClient();
                }
                yield break;
            }
            var holder = FindFirstObjectByType<LobbyDataHolder>();
            if (!holder || !holder.CurrentLobby.IsValid || !ulong.TryParse(holder.CurrentLobby.LobbyId, out var id))
            {
                // Pressing Play in the arena is also a valid offline launch.
                GameSessionManager.Practice = true;
                GameSessionManager.Error = null;
                match.StartPractice();
                yield break;
            }
            var host = SteamMatchmaking.GetLobbyOwner(new CSteamID(id));
            manager.transport = steamTransport;
            steamTransport.address = host.m_SteamID.ToString();
            steamTransport.peerToPeer = true;
            steamTransport.dedicatedServer = false;
            if (host == SteamUser.GetSteamID())
            {
                manager.StartHost();
            }
            else
            {
                // Give the lobby owner time to load the arena and open its listener.
                yield return new WaitForSecondsRealtime(1);
                manager.StartClient();
            }
        }

        private void Update()
        {
            if (!GameSessionManager.Practice && _started > 0 && Time.unscaledTime - _started > 25 &&
                (!_connected || match.LocalSlot < 0))
            {
                GameSessionManager.Error = _connected
                    ? "Connected to the host, but the match did not register your player. Check that everyone has the same build."
                    : "Could not connect to the host. Try joining the lobby again.";
                Debug.LogError($"PROTOTYPE_CONNECTION_FAILED connected={_connected} matchSpawned={match.isSpawned} localSlot={match.LocalSlot}");
                GameSessionManager.ReturnToMenu();
            }
        }

        private void ConnectionChanged(ConnectionState state)
        {
            Debug.Log($"PROTOTYPE_CONNECTION state={state}");
            if (state == ConnectionState.Connected)
            {
                _connected = true;
            }
            if (_connected && state == ConnectionState.Disconnected && !GameSessionManager.ReturningToMenu)
            {
                GameSessionManager.Error = "The host disconnected. Create or join another lobby.";
                GameSessionManager.ReturnToMenu();
            }
        }

        private void OnDestroy()
        {
            if (manager)
            {
                manager.onClientConnectionState -= ConnectionChanged;
            }
        }
    }
}

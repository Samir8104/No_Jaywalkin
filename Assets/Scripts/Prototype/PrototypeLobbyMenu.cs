using System;
using System.Collections.Generic;
using PurrLobby;
using Steamworks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NoJaywalking.Prototype
{
    public sealed class PrototypeLobbyMenu : MonoBehaviour
    {
        public LobbyManager lobbyManager;
        private int _page;
        private bool _busy, _loading, _help;
        private string _code = "", _status = "", _name = "Steam unavailable";
        private Lobby _room;
        private List<Lobby> _rooms = new();
        private Vector2 _scroll;

        private void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            lobbyManager.OnRoomUpdated.AddListener(RoomChanged);
            lobbyManager.OnRoomJoined.AddListener(RoomChanged);
            lobbyManager.OnRoomLeft.AddListener(() => { _room = default; _page = 0; _busy = false; });
            lobbyManager.OnRoomJoinFailed.AddListener(Failed);
            lobbyManager.OnError.AddListener(Failed);
            lobbyManager.OnRoomSearchResults.AddListener(rooms => { _rooms = rooms; _busy = false; });
            _status = PrototypeSession.Error ?? "";
            PrototypeSession.Error = null;
            try { _name = SteamFriends.GetPersonaName(); PrototypeSession.DisplayName = _name; }
            catch (Exception) { PrototypeSession.DisplayName = "You"; }
            if (PrototypeSession.HasFlag("-practice"))
            {
                Practice();
            }
            else if (PrototypeSession.HasFlag("-local-host") || PrototypeSession.HasFlag("-local-client"))
            {
                PrototypeSession.LocalHost = PrototypeSession.HasFlag("-local-host");
                PrototypeSession.LocalClient = !PrototypeSession.LocalHost;
                PrototypeSession.DisplayName = PrototypeSession.LocalHost ? "Local Host" : "Local Friend";
                SceneManager.LoadScene("ParkingLot");
            }
        }

        private void Failed(string message)
        {
            _busy = false;
            _status = message.Contains("Could not connect to Steam")
                ? "Steam is unavailable. Open Steam to play online."
                : message.Length > 140 ? "Connection failed. Please try again." : message;
        }

        private void RoomChanged(Lobby room)
        {
            if (!room.IsValid)
            {
                return;
            }
            _room = room;
            _page = 2;
            _busy = false;
            if (room.Properties != null && room.Properties.TryGetValue("NJStarted", out var started) && started == "1")
            {
                LoadArena();
            }
        }

        private void LoadArena()
        {
            if (_loading)
            {
                return;
            }
            _loading = true;
            PrototypeSession.Practice = false;
            SceneManager.LoadScene("ParkingLot");
        }

        private void Practice()
        {
            if (_room.IsValid)
            {
                lobbyManager.LeaveLobby();
            }
            PrototypeSession.Practice = true;
            SceneManager.LoadScene("ParkingLot");
        }

        private async void StartMatch()
        {
            if (_busy || !_room.IsOwner || _room.Members.Count < 2 || !_room.Members.TrueForAll(member => member.IsReady))
            {
                return;
            }
            _busy = true;
            try
            {
                SteamMatchmaking.SetLobbyJoinable(new CSteamID(ulong.Parse(_room.LobbyId)), false);
                await lobbyManager.CurrentProvider.SetLobbyStartedAsync();
                await lobbyManager.CurrentProvider.SetLobbyDataAsync("NJStarted", "1");
                LoadArena();
            }
            catch (Exception exception) { Failed(exception.Message); }
        }

        private void OnGUI() => DrawUi();
        public void DrawUi()
        {
            var previous = PrototypeGui.Begin();
            PrototypeGui.Box(new Rect(56,78,376,552),PrototypeGui.Ink);
            PrototypeGui.Label(new Rect(88,111,312,45),"No Jaywalking",32,null,true);
            PrototypeGui.Label(new Rect(89,166,310,24),_page == 2 ? "Lobby" : _page == 1 ? "Join a game" : "Multiplayer",15,PrototypeGui.Muted);
            PrototypeGui.Enabled = !_busy && !_loading;
            if (_page == 0)
            {
                Home();
            }
            else if (_page == 1)
            {
                Browser();
            }
            else
            {
                Lobby();
            }
            PrototypeGui.Enabled = true;
            PrototypeGui.Label(new Rect(88,587,312,22),_busy ? "Connecting..." : _name,13,PrototypeGui.Muted);
            if (!string.IsNullOrEmpty(_status))
            {
                PrototypeGui.Box(new Rect(56,643,540,55),PrototypeGui.Ink);
                PrototypeGui.Label(new Rect(72,656,507,36),_status,13);
            }
            if (_help)
            {
                PrototypeGui.Box(new Rect(456,172,350,370),PrototypeGui.Ink);
                PrototypeGui.Label(new Rect(483,198,290,31),"How to play",23,null,true);
                PrototypeGui.Label(new Rect(483,245,296,247),
                    "Three rounds, two halves each.\nRed drives first. Blue drives second.\n\nPedestrians\nWASD to walk, mouse to look, Space to jump. Use payphones with E.\n\nDrivers\nWASD to drive, Space to handbrake, Shift to boost. Hold R to reset a flipped car.",15,PrototypeGui.Muted);
                if (PrototypeGui.Button(new Rect(483,489,296,32),"Close"))
                {
                    _help = false;
                }
            }
            PrototypeGui.End(previous);
        }

        private void Home()
        {
            if (PrototypeGui.Button(new Rect(88,224,312,46),"Host game",new Color(.22f,.42f,.70f)))
            {
                _busy = true;
                _status = "";
                lobbyManager.CreateRoom(8,new Dictionary<string,string> { { "NJPrototype", "1" }, { "NJStarted", "0" } });
            }
            if (PrototypeGui.Button(new Rect(88,283,312,46),"Join game"))
            {
                _page = 1;
                Search();
            }
            if (PrototypeGui.Button(new Rect(88,342,312,46),"Practice"))
            {
                Practice();
            }
            PrototypeGui.Label(new Rect(89,409,310,47),"Play with 2 to 8 friends on Steam, or practice with bots.",15,PrototypeGui.Muted);
            if (PrototypeGui.Button(new Rect(88,502,312,38),"How to play",new Color(.13f,.16f,.21f)))
            {
                _help = !_help;
            }
        }

        private void Search()
        {
            _busy = true; _status = "";
            lobbyManager.SearchLobbies(12,new Dictionary<string,string> { { "NJPrototype", "1" } });
        }

        private void Browser()
        {
            PrototypeGui.Label(new Rect(88,209,312,23),"Lobby code",14,PrototypeGui.Muted);
            _code = GUI.TextField(new Rect(88,240,224,38),_code,24,new GUIStyle(GUI.skin.textField)
                { fontSize = 17, padding = new RectOffset(8,8,7,7) });
            if (PrototypeGui.Button(new Rect(324,240,76,38),"Join"))
            {
                if (!ulong.TryParse(_code.Trim(),out _))
                {
                    _status = "Enter the numeric code shared by the host.";
                    return;
                }
                _busy = true;
                _status = "";
                lobbyManager.JoinLobby(_code.Trim());
            }
            _scroll = GUI.BeginScrollView(new Rect(88,305,312,176),_scroll,new Rect(0,0,290,Mathf.Max(166,_rooms.Count*51)));
            for (var i = 0; i < _rooms.Count; i++)
            {
                var room = _rooms[i];
                if (PrototypeGui.Button(new Rect(0,i*51,288,42),room.Name + "  " + room.Members.Count + "/" + room.MaxPlayers))
                {
                    _busy = true;
                    lobbyManager.JoinLobby(room.LobbyId);
                }
            }
            if (_rooms.Count == 0)
            {
                PrototypeGui.Label(new Rect(0,12,284,54),"No open lobbies. Try a code or host a game.",15,PrototypeGui.Muted);
            }
            GUI.EndScrollView();
            if (PrototypeGui.Button(new Rect(88,510,150,38),"Back"))
            {
                _page = 0;
            }
            if (PrototypeGui.Button(new Rect(250,510,150,38),"Refresh"))
            {
                Search();
            }
        }

        private void Lobby()
        {
            if (!_room.IsValid)
            {
                return;
            }
            PrototypeGui.Label(new Rect(88,210,215,20),_room.LobbyId,14,PrototypeGui.Muted);
            if (PrototypeGui.Button(new Rect(320,202,80,34),"Copy"))
            {
                GUIUtility.systemCopyBuffer = _room.LobbyId;
            }
            for (var i = 0; i < _room.Members.Count && i < 8; i++)
            {
                var member = _room.Members[i];
                PrototypeGui.Label(new Rect(88,253+i*26,229,23),member.DisplayName,16);
                PrototypeGui.Label(new Rect(318,253+i*26,82,23),member.IsReady ? "Ready" : "Waiting",13,
                    member.IsReady ? new Color(.46f,.79f,.57f) : PrototypeGui.Muted,false,TextAnchor.MiddleRight);
            }
            if (PrototypeGui.Button(new Rect(88,473,150,39),"Toggle ready"))
            {
                lobbyManager.ToggleLocalReady();
            }
            if (_room.IsOwner)
            {
                PrototypeGui.Enabled = !_busy && _room.Members.Count >= 2 && _room.Members.TrueForAll(member => member.IsReady);
                if (PrototypeGui.Button(new Rect(250,473,150,39),"Start",new Color(.22f,.42f,.70f)))
                {
                    StartMatch();
                }
                PrototypeGui.Enabled = !_busy;
            }
            else
            {
                PrototypeGui.Label(new Rect(254,476,146,39),"Waiting for host",13,PrototypeGui.Muted);
            }
            if (PrototypeGui.Button(new Rect(88,525,312,34),"Leave lobby"))
            {
                _busy = true;
                lobbyManager.LeaveLobby();
            }
        }
    }
}

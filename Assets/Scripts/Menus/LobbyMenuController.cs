using System;
using System.Linq;
using TMPro;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using System.Collections.Generic;
using PurrLobby;
using Steamworks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NoJaywalking
{
    public sealed class LobbyMenuController : MonoBehaviour
    {
        public LobbyManager lobbyManager;
        private int _page;
        private int _selectedPage = -1;
        private bool _helpWasOpen;
        private bool _busy, _loading, _help;
        private string _status = "", _name = "Steam unavailable";
        private Lobby _room;
        private List<Lobby> _rooms = new();
        [Header("Editable Canvas objects")]
        public GameObject homePage, browserPage, roomPage, helpPanel, statusPanel;
        public CanvasGroup pageControls;
        public TMP_Text pageTitle, accountText, statusText, roomCode, waitingForHost, emptyRooms;
        public TMP_InputField codeInput;
        public Button startButton;
        public Button[] roomButtons;
        public TMP_Text[] roomLabels, memberNames, memberReady;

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
            _status = GameSessionManager.Error ?? "";
            GameSessionManager.Error = null;
            try { _name = SteamFriends.GetPersonaName(); GameSessionManager.DisplayName = _name; }
            catch (Exception) { GameSessionManager.DisplayName = "You"; }
            if (GameSessionManager.HasFlag("-practice"))
            {
                Practice();
            }
            else if (GameSessionManager.HasFlag("-local-host") || GameSessionManager.HasFlag("-local-client"))
            {
                GameSessionManager.LocalHost = GameSessionManager.HasFlag("-local-host");
                GameSessionManager.LocalClient = !GameSessionManager.LocalHost;
                GameSessionManager.DisplayName = GameSessionManager.LocalHost ? "Local Host" : "Local Friend";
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
            GameSessionManager.Practice = false;
            SceneManager.LoadScene("ParkingLot");
        }

        public void Practice()
        {
            if (_room.IsValid)
            {
                lobbyManager.LeaveLobby();
            }
            GameSessionManager.Practice = true;
            SceneManager.LoadScene("ParkingLot");
        }

        public async void StartMatch()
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

        private void LateUpdate()
        {
            DrawUi();
        }

        public void DrawUi()
        {
            homePage.SetActive(_page == 0);
            browserPage.SetActive(_page == 1);
            roomPage.SetActive(_page == 2);
            helpPanel.SetActive(_help);
            statusPanel.SetActive(!string.IsNullOrEmpty(_status));
            statusText.text = _status;
            pageTitle.text = _page == 2 ? "Lobby" : _page == 1 ? "Join a game" : "Multiplayer";
            accountText.text = _busy ? "Connecting..." : _name;
            pageControls.interactable = !_busy && !_loading;
            for (var i = 0; i < roomButtons.Length; i++)
            {
                roomButtons[i].gameObject.SetActive(i < _rooms.Count);
                if (i < _rooms.Count)
                {
                    var room = _rooms[i];
                    roomLabels[i].text = $"{room.Name}  {room.Members.Count}/{room.MaxPlayers}";
                }
            }
            emptyRooms.gameObject.SetActive(_rooms.Count == 0);
            if (EventSystem.current && (_selectedPage != _page || _helpWasOpen != _help))
            {
                var page = _help ? helpPanel : _page == 0 ? homePage : _page == 1 ? browserPage : roomPage;
                var first = page.GetComponentsInChildren<Selectable>().FirstOrDefault(selectable => selectable.IsInteractable());
                EventSystem.current.SetSelectedGameObject(first ? first.gameObject : null);
            }
            _selectedPage = _page;
            _helpWasOpen = _help;
            if (!_room.IsValid)
            {
                return;
            }
            roomCode.text = _room.LobbyId;
            for (var i = 0; i < memberNames.Length; i++)
            {
                memberNames[i].gameObject.SetActive(i < _room.Members.Count);
                memberReady[i].gameObject.SetActive(i < _room.Members.Count);
                if (i < _room.Members.Count)
                {
                    var member = _room.Members[i];
                    memberNames[i].text = member.DisplayName;
                    memberReady[i].text = member.IsReady ? "Ready" : "Waiting";
                    memberReady[i].color = member.IsReady ? new Color(.46f, .79f, .57f) : GameUiStyle.Muted;
                }
            }
            startButton.gameObject.SetActive(_room.IsOwner);
            waitingForHost.gameObject.SetActive(!_room.IsOwner);
            startButton.interactable = _room.Members.Count >= 2 && _room.Members.TrueForAll(member => member.IsReady);
        }

        public void Host()
        {
            _busy = true;
            _status = "";
            lobbyManager.CreateRoom(8, new Dictionary<string, string> { { "NJPrototype", "1" }, { "NJStarted", "0" } });
        }

        public void Browse()
        {
            _page = 1;
            Search();
        }

        public void Back()
        {
            _page = 0;
        }

        public void ToggleHelp()
        {
            _help = !_help;
        }

        public void Search()
        {
            _busy = true;
            _status = "";
            lobbyManager.SearchLobbies(12, new Dictionary<string, string> { { "NJPrototype", "1" } });
        }

        public void JoinCode()
        {
            var code = codeInput.text.Trim();
            if (!ulong.TryParse(code, out _))
            {
                _status = "Enter the numeric code shared by the host.";
                return;
            }
            _busy = true;
            _status = "";
            lobbyManager.JoinLobby(code);
        }

        public void JoinRoom(int index)
        {
            if (index < 0 || index >= _rooms.Count)
            {
                return;
            }
            _busy = true;
            lobbyManager.JoinLobby(_rooms[index].LobbyId);
        }

        public void CopyCode()
        {
            GUIUtility.systemCopyBuffer = _room.LobbyId;
        }

        public void ToggleReady()
        {
            lobbyManager.ToggleLocalReady();
        }

        public void LeaveLobby()
        {
            _busy = true;
            lobbyManager.LeaveLobby();
        }
    }
}

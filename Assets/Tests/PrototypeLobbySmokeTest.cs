#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NoJaywalking.Prototype;
using PurrLobby;
using UnityEngine;

public sealed class PrototypeLobbySmokeTest : MonoBehaviour
{
    private LobbyManager _manager;
    private string _error;
    private bool _left;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Register()
    {
        if (PrototypeSession.HasFlag("-prototype-lobby-test"))
            new GameObject("Standalone lobby checks").AddComponent<PrototypeLobbySmokeTest>();
    }

    private IEnumerator Start()
    {
        Application.runInBackground = true;
        _manager = FindFirstObjectByType<LobbyManager>();
        if (!_manager) { Fail("No lobby manager in the menu."); yield break; }
        _manager.OnError.AddListener(message => _error = message);
        _manager.OnRoomJoinFailed.AddListener(message => _error = message);
        _manager.OnRoomLeft.AddListener(() => _left = true);
        yield return new WaitForSecondsRealtime(1);
        Capture("prototype-menu.png");
        _manager.CreateRoom(8, new Dictionary<string,string> { { "NJPrototype", "1" }, { "NJStarted", "0" } });
        var deadline = Time.realtimeSinceStartup + 22;
        while (!_manager.CurrentLobby.IsValid && _error == null && Time.realtimeSinceStartup < deadline) yield return null;
        var room = _manager.CurrentLobby;
        if (!room.IsValid) { Fail(_error ?? "Creating a lobby timed out."); yield break; }
        if (!room.IsOwner || room.Members.Count != 1 || string.IsNullOrWhiteSpace(room.Members[0].DisplayName) ||
            !room.Properties.TryGetValue("NJPrototype", out var kind) || kind != "1")
        { Fail("Lobby owner, Steam persona, or metadata was missing."); yield break; }
        _manager.ToggleLocalReady();
        deadline = Time.realtimeSinceStartup + 10;
        while (!_manager.CurrentLobby.Members[0].IsReady && Time.realtimeSinceStartup < deadline) yield return null;
        if (!_manager.CurrentLobby.Members[0].IsReady) { Fail("Ready state did not update."); yield break; }
        Capture("prototype-lobby.png");
        yield return new WaitForSecondsRealtime(.5f);
        _manager.LeaveLobby();
        deadline = Time.realtimeSinceStartup + 5;
        while (!_left && Time.realtimeSinceStartup < deadline) yield return null;
        if (!_left || _manager.CurrentLobby.IsValid) { Fail("Leaving the lobby did not clear its state."); yield break; }
        Debug.Log("PROTOTYPE_LOBBY_PASS: Steam account, create, metadata, ready, and leave.");
        Application.Quit(0);
    }

    private static void Capture(string filename)
    {
        if (PrototypeSession.HasFlag("-prototype-preview"))
            ScreenCapture.CaptureScreenshot(Path.Combine(Directory.GetParent(Application.dataPath).FullName,filename));
    }

    private void Fail(string reason)
    {
        if (_manager && _manager.CurrentLobby.IsValid) _manager.LeaveLobby();
        Debug.LogError("PROTOTYPE_LOBBY_FAIL: " + reason);
        Application.Quit(1);
    }
}
#endif

#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NoJaywalking;
using PurrLobby;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class MainMenuSmokeTest : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Register()
    {
        if (!GameSessionManager.HasFlag("-prototype-menu-test")) return;
        var test = new GameObject("Lobby menu checks");
        DontDestroyOnLoad(test);
        test.AddComponent<MainMenuSmokeTest>();
    }

    private IEnumerator Start()
    {
        var checks = new Stack<IEnumerator>();
        checks.Push(Checks());
        while (checks.Count > 0)
        {
            object current;
            try
            {
                var next = checks.Peek();
                if (!next.MoveNext()) { checks.Pop(); continue; }
                current = next.Current;
                if (current is IEnumerator nested) { checks.Push(nested); continue; }
            }
            catch (Exception exception)
            {
                Debug.LogError("LOBBY_SAMPLE_MENU_FAIL: " + exception);
                Application.Quit(1);
                yield break;
            }
            yield return current;
        }
        Debug.Log("LOBBY_SAMPLE_MENU_PASS: default LobbySample scene, matching button artwork/font, clickable offline bots button, three moving bots, return to lobby menu, repeat launch.");
        Application.Quit(0);
    }

    private IEnumerator Checks()
    {
        yield return new WaitForSecondsRealtime(1);
        Require(SceneManager.GetActiveScene().name == "LobbySample","The build did not open LobbySample.");
        var main = FindFirstObjectByType<MainMenuView>();
        var browse = main.transform.Find("Browse").GetComponent<Button>();
        var singleplayer = main.transform.Find("Singleplayer").GetComponent<Button>();
        Require(singleplayer.onClick.GetPersistentEventCount() == 1 && singleplayer.onClick.GetPersistentTarget(0) is MainMenuController &&
            singleplayer.onClick.GetPersistentMethodName(0) == nameof(MainMenuController.StartSingleplayer),
            "Singleplayer button was not connected to the game.");
        Require(singleplayer.image.sprite == browse.image.sprite && singleplayer.image.type == browse.image.type && singleplayer.colors == browse.colors,
            "Singleplayer button did not reuse the lobby's artwork and interaction colors.");
        var label = singleplayer.GetComponentInChildren<TMP_Text>();
        Require(label.text == "Singleplayer" && label.font == browse.GetComponentInChildren<TMP_Text>().font,
            "Singleplayer button did not use the lobby font.");
        Canvas.ForceUpdateCanvases();
        var center = ((RectTransform)singleplayer.transform).TransformPoint(((RectTransform)singleplayer.transform).rect.center);
        var pointer = new PointerEventData(EventSystem.current) {position = RectTransformUtility.WorldToScreenPoint(null,center)};
        var hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(pointer,hits);
        Require(hits.Count > 0 && hits[0].gameObject.GetComponentInParent<Button>() == singleplayer,
            "An overlay or another menu item blocked the singleplayer button.");
        var views = FindFirstObjectByType<ViewManager>();
        var error = typeof(ViewManager).GetField("_errorMessage",System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(views) as string;
        Require(string.IsNullOrEmpty(error),"Steam initialization put a popup over the offline menu.");
        GameUiPreview.SaveLobby("prototype-lobby-menu-preview.png");
        singleplayer.onClick.Invoke();
        yield return CheckBots();
        GameSessionManager.ReturnToMenu();
        yield return new WaitForSecondsRealtime(1);
        Require(SceneManager.GetActiveScene().name == "LobbySample" && !GameSessionManager.Practice && !GameSessionManager.LocalHost && !GameSessionManager.LocalClient,
            "Leaving singleplayer did not return to a clean LobbySample menu.");
        main = FindFirstObjectByType<MainMenuView>();
        Require(main.GetComponentsInChildren<Button>().Count(b => b.name == "Singleplayer") == 1,"Returning duplicated the bots button.");
        main.transform.Find("Singleplayer").GetComponent<Button>().onClick.Invoke();
        yield return CheckBots();
    }

    private IEnumerator CheckBots()
    {
        var deadline = Time.realtimeSinceStartup + 15;
        GameManager match = null;
        while (Time.realtimeSinceStartup < deadline)
        {
            match = FindFirstObjectByType<GameManager>();
            if (match && match.LocalPawn && match.Frame.phase == MatchPhase.Playing) break;
            yield return null;
        }
        Require(match && match.LocalPawn && GameSessionManager.Practice && match.Authority,"Singleplayer did not start a local match.");
        var bots = match.Pawns.Where(p => p && p.State.bot).ToArray();
        Require(bots.Length == 3 && match.Pawns.Count(p => p && !p.State.bot) == 1,"Singleplayer needs the player and three bots.");
        var positions = bots.Select(p => p.transform.position).ToArray();
        yield return new WaitForSecondsRealtime(2);
        Require(bots.Where((bot,index) => Vector3.Distance(bot.transform.position,positions[index]) > .5f).Any(),"Bots did not move after the countdown.");
    }

    private static void Require(bool condition,string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
#endif

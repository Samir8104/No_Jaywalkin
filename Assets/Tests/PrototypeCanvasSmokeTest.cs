#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NoJaywalking.Prototype;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class PrototypeCanvasSmokeTest : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        if (!PrototypeSession.HasFlag("-prototype-canvas-test"))
        {
            return;
        }
        SceneManager.sceneLoaded += Loaded;
    }

    private static void Loaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "ParkingLot")
        {
            return;
        }
        SceneManager.sceneLoaded -= Loaded;
        new GameObject("Canvas smoke test").AddComponent<PrototypeCanvasSmokeTest>();
    }

    private IEnumerator Start()
    {
        var checks = Checks();
        while (true)
        {
            object current;
            try
            {
                if (!checks.MoveNext())
                {
                    break;
                }
                current = checks.Current;
            }
            catch (Exception exception)
            {
                Debug.LogError("PROTOTYPE_CANVAS_FAIL " + exception);
                Application.Quit(1);
                yield break;
            }
            yield return current;
        }
        Debug.Log("PROTOTYPE_CANVAS_PASS: saved Canvas, score/timer, prompts, speedometer, pause/resume, gamepad submit, results/rematch and previews.");
        Application.Quit(0);
    }

    private IEnumerator Checks()
    {
        var match = FindFirstObjectByType<PrototypeMatch>();
        var deadline = Time.realtimeSinceStartup + 30;
        while ((!match.LocalPawn || match.Frame.phase != MatchPhase.Playing) && Time.realtimeSinceStartup < deadline)
        {
            match.Resume();
            yield return null;
        }
        Require(match.LocalPawn && match.Frame.phase == MatchPhase.Playing, "Practice did not start.");
        match.enabled = false;
        match.Resume();
        var hud = FindFirstObjectByType<PrototypeHud>();
        Require(hud.GetComponent<Canvas>() && hud.GetComponent<Canvas>().renderMode == RenderMode.ScreenSpaceOverlay,
            "HUD must be a saved Canvas.");
        Require(EventSystem.current.currentInputModule is InputSystemUIInputModule, "Canvas must use the new Input System.");
        foreach (var behaviour in new[] { typeof(PrototypeHud), typeof(PrototypeLobbyMenu), typeof(NoJaywalking.Vehicles.CarPlaygroundDriver) })
        {
            Require(behaviour.GetMethod("OnGUI", BindingFlags.NonPublic | BindingFlags.Instance) == null, behaviour.Name + " still draws IMGUI.");
        }
        var frameProperty = typeof(PrototypeMatch).GetProperty("Frame");
        var slotProperty = typeof(PrototypeMatch).GetProperty("LocalSlot");
        var pausedProperty = typeof(PrototypeMatch).GetProperty("Paused");
        var driver = match.Pawns.First(p => p && p.State.role == PlayerRole.Driver);
        var pedestrian = match.Pawns.First(p => p && p.State.role == PlayerRole.Pedestrian);
        var frame = match.Frame;
        frame.phase = MatchPhase.Playing;
        frame.secondsLeft = frame.roundDuration - 20;
        frame.redScore = 12;
        frame.blueScore = 7;
        frameProperty.SetValue(match, frame);
        slotProperty.SetValue(match, driver.State.slot);
        hud.DrawUi();
        Require(hud.teams[0].score.text == "12" && hud.teams[1].score.text == "7", "Scores did not update.");
        Require(hud.timer.text == PrototypeHud.FormatTime(match.DisplaySecondsLeft), "Timer did not update.");
        Require(hud.speedometer.gameObject.activeInHierarchy, "Driver speedometer missing.");
        PrototypeUiPreview.Save(match.gameCamera, hud.DrawUi, "canvas-driver.png");
        slotProperty.SetValue(match, pedestrian.State.slot);
        pedestrian.Teleport(match.objectives[2].position + new Vector3(0, .05f, -1.9f), Quaternion.identity);
        hud.DrawUi();
        Require(!hud.speedometer.gameObject.activeSelf && hud.promptPanel.activeInHierarchy && hud.crosshair.activeInHierarchy,
            "Pedestrian prompt/crosshair missing or speedometer remained visible.");
        PrototypeUiPreview.Save(match.gameCamera, hud.DrawUi, "canvas-pedestrian.png");
        pausedProperty.SetValue(match, true);
        hud.DrawUi();
        Require(hud.pausePanel.activeInHierarchy && EventSystem.current.currentSelectedGameObject == hud.resumeButton.gameObject,
            "Pause did not select Resume for controller navigation.");
        PrototypeUiPreview.Save(match.gameCamera, hud.DrawUi, "canvas-pause.png");
        var gamepad = InputSystem.AddDevice<Gamepad>();
        try
        {
            InputSystem.QueueStateEvent(gamepad, new GamepadState().WithButton(GamepadButton.South));
            yield return null;
            yield return null;
            Require(!match.Paused, "Gamepad submit did not activate the saved Resume button listener.");
        }
        finally
        {
            InputSystem.RemoveDevice(gamepad);
        }
        frame.phase = MatchPhase.RoundOver;
        frame.half = MatchRules.Halves;
        frame.roundWinner = 1;
        frameProperty.SetValue(match, frame);
        hud.DrawUi();
        Require(hud.resultsPanel.activeInHierarchy && hud.winnerText.text == "Blue win" && !hud.menuButton.gameObject.activeSelf,
            "Half/round results were incorrect.");
        frame.phase = MatchPhase.Finished;
        frameProperty.SetValue(match, frame);
        hud.DrawUi();
        Require(hud.rematchButton.gameObject.activeInHierarchy && hud.menuButton.gameObject.activeInHierarchy,
            "Host final result buttons missing.");
        PrototypeUiPreview.Save(match.gameCamera, hud.DrawUi, "canvas-results.png");
        hud.rematchButton.onClick.Invoke();
        Require(match.Frame.phase == MatchPhase.Countdown, "Saved Play Again button listener did not restart the match.");
        yield return null;
        PrototypeUiPreview.Save(match.gameCamera, hud.DrawUi, "canvas-countdown.png");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new Exception(message);
        }
    }
}
#endif

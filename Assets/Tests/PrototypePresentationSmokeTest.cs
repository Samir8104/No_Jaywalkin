#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NoJaywalking.Prototype;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class PrototypePresentationSmokeTest : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        if (!PrototypeSession.HasFlag("-prototype-presentation-test")) return;
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name == "ParkingLot") new GameObject("Presentation checks").AddComponent<PrototypePresentationSmokeTest>();
        };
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
                Debug.LogError("PROTOTYPE_PRESENTATION_FAIL: " + exception);
                Application.Quit(1);
                yield break;
            }
            yield return current;
        }
        Debug.Log("PROTOTYPE_PRESENTATION_PASS: native resolution, scene-authored lighting, clean HUD, mph speedometer at 0/45/90 mph, opening countdown only, role/survivor icons, fifteen-second lockout, beacon flashing, colored winners without a panel.");
        Application.Quit(0);
    }

    private IEnumerator Checks()
    {
        var match = FindFirstObjectByType<PrototypeMatch>();
        while (!match.LocalPawn) yield return null;
        yield return new WaitForSecondsRealtime(1);
        Require(Screen.width == Screen.currentResolution.width && Screen.height == Screen.currentResolution.height,
            $"Build did not use native resolution: {Screen.width}x{Screen.height}, display={Screen.currentResolution}");
        Debug.Log($"PRESENTATION_DISPLAY {Screen.width}x{Screen.height} mode={Screen.fullScreenMode}");
        var hud = FindFirstObjectByType<PrototypeHud>();
        typeof(PrototypeMatch).GetProperty("Paused").SetValue(match, false);
        var initial = PrototypeGui.Capture(hud.DrawUi);
        Require(initial.Any(i => i.size == 80 && int.TryParse(i.text, out _)), "Opening countdown was missing.");
        CheckAmbient(match.gameCamera);
        Time.timeScale = 3;
        var target = match.Pawns.First(p => p && p.State.role == PlayerRole.Pedestrian);
        foreach (var pawn in match.Pawns)
        {
            if (!pawn) continue;
            pawn.State.bot = false;
            pawn.Input = default;
            if (pawn.State.role == PlayerRole.Driver)
            {
                pawn.Teleport(new Vector3(0, .9f, pawn.State.slot * 5), Quaternion.identity);
                pawn.car.Body.constraints = RigidbodyConstraints.FreezeAll;
            }
        }
        target.Teleport(match.objectives[2].position + new Vector3(0,.15f,-1.9f), Quaternion.identity);
        while (match.Frame.phase != MatchPhase.Playing)
        {
            KeepInputs(match, target);
            yield return null;
        }
        var beacons = FindObjectsByType<PrototypeObjectiveBeacon>(FindObjectsSortMode.None);
        Require(beacons.Length == 4, "Every objective needs a beacon.");
        var lit = new bool[4];
        var dim = new bool[4];
        while (match.Frame.roundDuration - match.Frame.secondsLeft < 15)
        {
            KeepInputs(match, target);
            Require(match.CompletedObjectives == 0 && target.State.objectiveProgress == 0 && !match.ObjectivesUnlocked,
                "Holding E progressed an objective before fifteen seconds.");
            for (var i = 0; i < beacons.Length; i++)
            {
                lit[i] |= beacons[i].Lit;
                dim[i] |= !beacons[i].Lit;
                var intensity = beacons[i].GetComponentInChildren<Light>().intensity;
                Require(beacons[i].Lit ? intensity > 0 : intensity == 0, "A beacon did not change its actual light output.");
            }
            yield return null;
        }
        Require(lit.All(value => value) && dim.All(value => value), "An objective beacon did not flash.");
        var timeout = Time.time + 5;
        while (match.CompletedObjectives == 0 && Time.time < timeout)
        {
            KeepInputs(match, target);
            yield return null;
        }
        Require(match.CompletedObjectives > 0 && match.ObjectivesUnlocked, "Objectives did not unlock and accept E after fifteen seconds.");
        Debug.Log($"PRESENTATION_OBJECTIVE firstCompletionAt={match.Frame.roundDuration-match.Frame.secondsLeft:F2}s");
        match.enabled = false;
        typeof(PrototypeMatch).GetProperty("Paused").SetValue(match, false);
        var other = match.Pawns.First(p => p && p != target && p.State.role == PlayerRole.Pedestrian);
        other.Knockout(Vector3.up * 3);
        var playing = PrototypeGui.Capture(hud.DrawUi);
        var survivors = playing.Where(i => i.texture && i.rect.y == 53).ToArray();
        Require(survivors.Length == 2 && survivors.Count(i => i.texture.name == "Person filled") == 1 &&
            survivors.Count(i => i.texture.name == "Person outline") == 1, "Death did not unfill its survivor icon.");
        Require(playing.Any(i => i.texture && i.texture.name == "Car filled") && playing.Any(i => i.texture && i.texture.name == "Person filled"), "Team role icons were missing.");
        Require(!playing.Any(i => i.text != null && i.text.Contains("Available in")), "An obsolete objective clock remained on the HUD.");
        Require(!playing.Any(i => i.text != null && (i.text.Contains("Esc") || i.text.Contains(" / Driver") || i.text.Contains(" / Pedestrian") || i.text.Contains("km/h"))),
            "An old badge or speed unit remained on the HUD.");
        Require(playing.Count(i => i.size == 32 && i.font == PrototypeGui.NumberFont &&
            (i.color == MatchRules.TeamColor(0) || i.color == MatchRules.TeamColor(1))) == 2,
            "Scores should use the number font and their own team's color.");
        Require(playing.Any(i => i.texture == Texture2D.whiteTexture && i.rect.width == 56 && i.rect.height <= 1.5f),
            "The boost meter should be a thin unsliced line.");
        var dial = playing.Single(i => i.texture && i.texture.name == "Speedometer face").rect;
        foreach (var display in new[] {Matrix4x4.identity,Matrix4x4.Scale(Vector3.one*2),
            Matrix4x4.TRS(new Vector3(280,0,0),Quaternion.identity,Vector3.one*1.5f)})
        {
            foreach (var angle in new[] {135f,256.5f,378f})
            {
                var transformed = PrototypeGui.ImageMatrix(dial,angle,display);
                Require(Vector3.Distance(transformed.MultiplyPoint3x4(dial.center),display.MultiplyPoint3x4(dial.center)) < .01f,
                    "Display scaling moved the speedometer needle away from the hub.");
            }
        }
        match.gameCamera.transform.position = match.objectives[2].position + new Vector3(5,3,-7);
        match.gameCamera.transform.LookAt(match.objectives[2].position + Vector3.up * 1.5f);
        PrototypeUiPreview.Save(match.gameCamera, hud.DrawUi, "prototype-hud-preview.png");
        var driver = match.LocalPawn;
        // Freeze physics for exact speed fixtures, keeping the host snapshot deliberately stale.
        Physics.simulationMode = SimulationMode.Script;
        driver.car.Body.constraints = RigidbodyConstraints.None;
        driver.State.velocity = Vector3.zero;
        driver.car.Body.linearVelocity = Vector3.forward * 20.1168f;
        yield return new WaitForSecondsRealtime(.6f);
        var cruising = PrototypeGui.Capture(hud.DrawUi);
        Require(cruising.Any(i => i.text == "45") && cruising.Any(i => i.text == "mph"),
            $"20.1168 m/s did not display as 45 mph: body={driver.car.Speed}, HUD={hud.SpeedMph}");
        Require(cruising.Any(i => i.texture && i.texture.name == "Speedometer needle" && Mathf.Abs(i.rotation-256.5f) < 1),
            "The speedometer needle did not reach 45 mph.");
        PrototypeUiPreview.Save(match.gameCamera, hud.DrawUi, "prototype-speedometer-preview.png");
        driver.car.Body.linearVelocity = Vector3.forward * 40.2336f;
        yield return new WaitForSecondsRealtime(.6f);
        var fast = PrototypeGui.Capture(hud.DrawUi);
        Require(fast.Any(i => i.text == "90") && fast.Any(i => i.texture && i.texture.name == "Speedometer needle" && Mathf.Abs(i.rotation-378) < 1),
            "The speedometer did not reach 90 mph.");
        driver.car.Body.linearVelocity = Vector3.zero;
        yield return new WaitForSecondsRealtime(.6f);
        var stopped = PrototypeGui.Capture(hud.DrawUi);
        Require(stopped.Any(i => i.text == "0") && stopped.Any(i => i.texture && i.texture.name == "Speedometer needle" && Mathf.Abs(i.rotation-135) < 1),
            "The speedometer did not return to zero.");
        typeof(PrototypeMatch).GetProperty("LocalSlot").SetValue(match, target.State.slot);
        Require(!PrototypeGui.Capture(hud.DrawUi).Any(i => i.text == "mph"), "Pedestrians should not see a speedometer.");
        PrototypeUiPreview.Save(match.gameCamera, hud.DrawUi, "prototype-pedestrian-hud-preview.png");
        var frame = match.Frame;
        frame.phase = MatchPhase.RoundOver;
        for (var team = 0; team < 2; team++)
        {
            frame.half = 2;
            frame.roundWinner = team;
            typeof(PrototypeMatch).GetProperty("Frame").SetValue(match, frame);
            var result = PrototypeGui.Capture(hud.DrawUi);
            var winner = result.Single(i => i.text == MatchRules.TeamName(team) + " win");
            Require(winner.size >= 60 && winner.color == MatchRules.TeamColor(team), "Winner text did not use the team's color and large type.");
            Require(!result.Any(i => i.text == null && !i.texture && i.rect.Contains(new Vector2(640,320))), "A background panel remained behind the winner.");
            Require(!result.Any(i => i.text != null && (i.text.Contains(" in ") || i.text.Contains(":"))), "A swap timer remained on screen.");
            PrototypeUiPreview.Save(match.gameCamera, hud.DrawUi, "prototype-" + MatchRules.TeamName(team).ToLowerInvariant() + "-win-preview.png");
        }
    }

    private static void KeepInputs(PrototypeMatch match, PrototypePawn target)
    {
        foreach (var pawn in match.Pawns) if (pawn) pawn.LastInputTime = Time.unscaledTime;
        target.Input = new DriveCommand { interact = true };
    }

    private static void CheckAmbient(Camera camera)
    {
        var sun = RenderSettings.sun;
        var wasEnabled = sun.enabled;
        var oldPosition = camera.transform.position;
        var oldRotation = camera.transform.rotation;
        var previousTarget = camera.targetTexture;
        var previousActive = RenderTexture.active;
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.transform.position = new Vector3(0,1,6);
        cube.transform.localScale = Vector3.one * 2;
        cube.GetComponent<Renderer>().sharedMaterial = GameObject.Find("Parking surface").GetComponent<Renderer>().sharedMaterial;
        var properties = new MaterialPropertyBlock();
        properties.SetColor("_BaseColor", Color.white);
        cube.GetComponent<Renderer>().SetPropertyBlock(properties);
        var texture = new RenderTexture(128,128,24);
        var pixels = new Texture2D(128,128,TextureFormat.RGB24,false);
        try
        {
            sun.enabled = false;
            camera.transform.position = new Vector3(0,1,1);
            camera.transform.LookAt(cube.transform.position);
            camera.targetTexture = texture;
            camera.Render();
            RenderTexture.active = texture;
            pixels.ReadPixels(new Rect(0,0,128,128),0,0); pixels.Apply();
            var color = pixels.GetPixel(64,64);
            Require(color.grayscale > .05f && color.grayscale < RenderSettings.ambientLight.grayscale+.2f,
                "Shaded-surface brightness did not reflect the scene's ambient setting: " + color);
            Debug.Log("PRESENTATION_SHADOW brightness=" + color.grayscale);
        }
        finally
        {
            sun.enabled = wasEnabled;
            cube.SetActive(false); Destroy(cube);
            camera.targetTexture = previousTarget;
            camera.transform.SetPositionAndRotation(oldPosition,oldRotation);
            RenderTexture.active = previousActive;
            texture.Release(); Destroy(texture); Destroy(pixels);
        }
    }

    private static void Require(bool condition,string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
#endif

#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NoJaywalking.Prototype;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class PrototypePayphoneSmokeTest : MonoBehaviour
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        var run = PrototypeSession.HasFlag("-prototype-payphone-test");
#if UNITY_EDITOR
        run |= UnityEditor.SessionState.GetBool("NoJaywalking.PayphoneTest",false);
        UnityEditor.SessionState.EraseBool("NoJaywalking.PayphoneTest");
#endif
        if (!run) return;
        PrototypeSession.Practice = true;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene,LoadSceneMode mode)
    {
        if (scene.name != "ParkingLot") return;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        new GameObject("Payphone presentation checks").AddComponent<PrototypePayphoneSmokeTest>();
    }

    private IEnumerator Start()
    {
        var checks = Checks();
        while (true)
        {
            object current;
            try
            {
                if (!checks.MoveNext()) break;
                current = checks.Current;
            }
            catch (Exception exception)
            {
                Debug.LogError("PROTOTYPE_PAYPHONE_FAIL: " + exception);
                Finish(1);
                yield break;
            }
            yield return current;
        }
        Debug.Log("PROTOTYPE_PAYPHONE_PASS: four textured payphones, colliders, no crossing text, flashing beacons, real objective scoring, +1/+2 team indicators, pop/rise/fade, rapid awards, expiry, and reset.");
        Finish(0);
    }

    private IEnumerator Checks()
    {
        var match = FindFirstObjectByType<PrototypeMatch>();
        while (!match.LocalPawn) yield return null;
        match.enabled = false;
        typeof(PrototypeMatch).GetProperty("Paused").SetValue(match,false);
        var hud = FindFirstObjectByType<PrototypeHud>();
        var track = typeof(PrototypeHud).GetMethod("TrackScoreGains",Private);
        var started = (float[])typeof(PrototypeHud).GetField("_scoreGainStarted",Private).GetValue(hud);
        var frameProperty = typeof(PrototypeMatch).GetProperty("Frame");
        var frame = match.Frame;
        frame.phase = MatchPhase.Playing;
        frame.secondsLeft = frame.roundDuration-20.5f;
        frame.redScore = frame.blueScore = 0;
        frame.notice = "";
        frameProperty.SetValue(match,frame);
        track.Invoke(hud,null);
        Require(match.objectives.Length == 4,"Four objectives required.");
        foreach (var objective in match.objectives)
        {
            var model = objective.Find("StreetPayPhone01_1");
            Require(model && model.GetComponentsInChildren<Collider>().Length == 3,"Payphone or collision meshes missing.");
            Require(model.GetComponent<Renderer>().sharedMaterial.GetTexture("_BaseMap"),"Base color missing.");
            Require(!objective.GetComponentsInChildren<TextMesh>(true).Any(),"Crossing lettering remains.");
        }
        var beacons = FindObjectsByType<PrototypeObjectiveBeacon>(FindObjectsSortMode.None);
        Require(beacons.Length == 4,"Every objective must keep its beacon.");
        foreach (var beacon in beacons)
        {
            typeof(PrototypeObjectiveBeacon).GetMethod("Update",Private).Invoke(beacon,null);
            Require(beacon.Lit && beacon.GetComponentInChildren<Light>().intensity>0,"Beacon does not light.");
        }
        frame.secondsLeft = frame.roundDuration-20.95f;
        frameProperty.SetValue(match,frame);
        foreach (var beacon in beacons)
        {
            typeof(PrototypeObjectiveBeacon).GetMethod("Update",Private).Invoke(beacon,null);
            Require(!beacon.Lit && beacon.GetComponentInChildren<Light>().intensity==0,"Beacon does not flash off.");
        }
        var pedestrian = match.Pawns.First(p=>p && p.State.role==PlayerRole.Pedestrian);
        pedestrian.Teleport(match.objectives[2].position+new Vector3(0,.05f,-1.9f),Quaternion.identity);
        var input = pedestrian.Input;
        input.interact = true;
        pedestrian.Input = input;
        typeof(PrototypeMatch).GetMethod("UpdateObjective",Private).Invoke(match,new object[] {pedestrian,3.1f});
        Require(match.CompletedObjectives==1 && match.Frame.blueScore==1,"Using a payphone did not award its point.");
        track.Invoke(hud,null);
        var first = PrototypeGui.Capture(hud.DrawUi).Single(i=>i.text=="+1");
        Require(first.rect.y>=41 && first.color==MatchRules.TeamColor(1),"Gain is not below the correct score.");
        // Sample known animation times so shader warmup or an unfocused editor
        // cannot skip the entire short animation between test frames.
        started[1] = Time.unscaledTime-.15f;
        var pop = PrototypeGui.Capture(hud.DrawUi).Single(i=>i.text=="+1");
        Require(pop.size>first.size,"Gain did not pop.");
        started[1] = Time.unscaledTime-.8f;
        var fading = PrototypeGui.Capture(hud.DrawUi).Single(i=>i.text=="+1");
        Require(fading.rect.y<pop.rect.y && fading.color.a>0 && fading.color.a<.8f,"Gain did not rise and fade.");
        typeof(PrototypeMatch).GetMethod("Award",Private).Invoke(match,new object[] {0,2});
        typeof(PrototypeMatch).GetMethod("Award",Private).Invoke(match,new object[] {1,1});
        track.Invoke(hud,null);
        var gains = PrototypeGui.Capture(hud.DrawUi).Where(i=>i.text!=null && i.text.StartsWith("+")).ToArray();
        Require(gains.Length==2 && gains.Any(i=>i.text=="+2" && i.rect.x<600) && gains.Any(i=>i.text=="+1" && i.color.a==1),"Rapid or simultaneous scoring is incorrect.");
        var camera = match.gameCamera;
        camera.GetComponent<NoJaywalking.Vehicles.CarFollowCamera>().enabled = false;
        camera.transform.position = match.objectives[2].position+new Vector3(2.5f,2.2f,-4);
        camera.transform.LookAt(match.objectives[2].position+Vector3.up*1.3f);
        PrototypeUiPreview.Save(camera,hud.DrawUi,"Temp/payphone-score-preview.png");
        started[0] = started[1] = Time.unscaledTime-1.3f;
        Require(!PrototypeGui.Capture(hud.DrawUi).Any(i=>i.text!=null && i.text.StartsWith("+")),"Gains did not disappear.");
        typeof(PrototypeMatch).GetMethod("Award",Private).Invoke(match,new object[] {0,1});
        track.Invoke(hud,null);
        frame = match.Frame; frame.redScore=frame.blueScore=0;
        frameProperty.SetValue(match,frame); track.Invoke(hud,null);
        Require(!PrototypeGui.Capture(hud.DrawUi).Any(i=>i.text!=null && i.text.StartsWith("+")),"Score reset left a stale gain.");
    }

    private static void Require(bool condition,string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static void Finish(int exitCode)
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit(exitCode);
#endif
    }
}
#endif

#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Reflection;
using NoJaywalking.Prototype;
using UnityEngine;
using UnityEngine.SceneManagement;

// Regression coverage for wheels nested under an imported, scaled model.
public sealed class PrototypeWheelReplicationSmokeTest : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        if (PrototypeSession.HasFlag("-prototype-wheel-test"))
        {
            SceneManager.sceneLoaded += Loaded;
        }
    }

    private static void Loaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "ParkingLot")
        {
            SceneManager.sceneLoaded -= Loaded;
            new GameObject("Wheel replication checks").AddComponent<PrototypeWheelReplicationSmokeTest>();
        }
    }

    private IEnumerator Start()
    {
        var match = FindFirstObjectByType<PrototypeMatch>();
        var deadline = Time.unscaledTime + 20;
        while (!match.LocalPawn && Time.unscaledTime < deadline)
        {
            yield return null;
        }
        try
        {
            Run(match);
            Debug.Log("PROTOTYPE_WHEELS_PASS: imported wheel hierarchy, world positions/rotations, root parents and round teleports.");
            Application.Quit(0);
        }
        catch (Exception exception)
        {
            Debug.LogError("PROTOTYPE_WHEELS_FAIL " + exception);
            Application.Quit(1);
        }
    }

    public static void Run(PrototypeMatch match)
    {
        Require(match && match.LocalPawn, "Match did not start.");
        if (PrototypePresentation.IsSteamDeck)
        {
            var pc = Array.IndexOf(QualitySettings.names, "PC");
            Require(QualitySettings.renderPipeline == QualitySettings.GetRenderPipelineAssetAt(pc),
                "Deck should use the PC render pipeline.");
            var pipeline = QualitySettings.renderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            Require(pipeline && Mathf.Approximately(pipeline.renderScale, 1), "Deck should render at full resolution.");
            var cameraData = match.gameCamera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            Require(cameraData.antialiasing == UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing &&
                cameraData.antialiasingQuality == UnityEngine.Rendering.Universal.AntialiasingQuality.High,
                "Deck should use PC antialiasing quality.");
            Debug.Log("DECK_PC_VISUAL_QUALITY_PASS");
        }
        match.enabled = false;
        match.Resume();
        var host = CreatePawn(match, true);
        var client = CreatePawn(match, false);
        host.BeginRound(1, 1, PlayerRole.Driver, new Vector3(150, 8, 150), Quaternion.Euler(0, 37, 0));
        Physics.SyncTransforms();
        var frame = host.Capture(1);
        frame.position += Vector3.right * 12;
        client.BeginRound(1, 1, PlayerRole.Driver, frame.position, frame.rotation);
        for (var i = 0; i < client.car.wheels.Length; i++)
        {
            var visual = client.car.wheels[i].visual;
            Debug.Log($"WHEEL_HIERARCHY index={i} parent={visual.parent.name} parentScale={visual.parent.lossyScale} carLocalPose={WheelPosition(frame, i)}");
        }
        var update = typeof(PrototypePawn).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
        client.Receive(frame);
        for (var i = 0; i < 40; i++)
        {
            update.Invoke(client, null);
        }
        CheckPose(client, frame, "Imported hierarchy");
        frame.tick++;
        frame.round++;
        frame.position += new Vector3(11, 3, -17);
        frame.rotation = Quaternion.Euler(12, 123, -7);
        client.Receive(frame);
        CheckPose(client, frame, "Round teleport before interpolation");
        for (var i = 0; i < client.car.wheels.Length; i++)
        {
            client.car.wheels[i].visual.SetParent(client.car.transform, true);
        }
        frame.tick++;
        frame.round++;
        frame.position += new Vector3(-3, 2, 5);
        frame.rotation = Quaternion.Euler(-4, 221, 9);
        client.Receive(frame);
        update.Invoke(client, null);
        CheckPose(client, frame, "Root wheel parents");
        Debug.Log("WHEEL_POSE_CHECKS_PASS");
        var camera = match.gameCamera;
        camera.transform.position = client.car.transform.position + new Vector3(-7, 2.5f, -6);
        camera.transform.LookAt(client.car.transform.position + Vector3.up * .25f);
        var hud = FindFirstObjectByType<PrototypeHud>();
        if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
        {
            PrototypeUiPreview.Save(camera, hud.DrawUi, "wheel-replication-preview.png", 1280, 800);
        }
        Destroy(host.gameObject);
        Destroy(client.gameObject);
    }

    private static PrototypePawn CreatePawn(PrototypeMatch match, bool authority)
    {
        var pawn = Instantiate(match.pedestrianPrefab).GetComponent<PrototypePawn>();
        pawn.Initialize(match, authority, match.carPrefab);
        pawn.State = new PawnFrame { active = true, team = 0, playerName = "Wheel fixture", objective = -1 };
        return pawn;
    }

    private static void CheckPose(PrototypePawn pawn, PawnFrame frame, string stage)
    {
        for (var i = 0; i < pawn.car.wheels.Length; i++)
        {
            var visual = pawn.car.wheels[i].visual;
            var position = pawn.car.transform.TransformPoint(WheelPosition(frame, i));
            var rotation = pawn.car.transform.rotation * WheelRotation(frame, i);
            var error = Vector3.Distance(visual.position, position);
            Require(error < .005f, $"{stage}: wheel {i} is misplaced by {error:F3} metres.");
            Require(Quaternion.Angle(visual.rotation, rotation) < .05f, $"{stage}: wheel {i} rotation is wrong.");
            var mesh = visual.GetComponentInChildren<MeshFilter>();
            var renderer = visual.GetComponentInChildren<Renderer>();
            Require(mesh && mesh.sharedMesh && renderer && renderer.enabled && renderer.gameObject.activeInHierarchy,
                $"{stage}: wheel {i} mesh or renderer missing/disabled.");
        }
        Debug.Log("WHEEL_POSE " + stage + " passed");
    }

    private static Vector3 WheelPosition(PawnFrame frame, int wheel) => wheel switch
    {
        0 => frame.wheel0, 1 => frame.wheel1, 2 => frame.wheel2, _ => frame.wheel3
    };

    private static Quaternion WheelRotation(PawnFrame frame, int wheel) => wheel switch
    {
        0 => frame.spin0, 1 => frame.spin1, 2 => frame.spin2, _ => frame.spin3
    };

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new Exception(message);
        }
    }
}
#endif

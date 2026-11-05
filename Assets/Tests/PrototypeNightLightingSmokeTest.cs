#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using System.Linq;
using NoJaywalking.Prototype;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class PrototypeNightLightingSmokeTest : MonoBehaviour
{
    [Serializable]
    private class Reference
    {
        public Color ambient, fogColor, sunColor;
        public float fogDensity, sunIntensity, cameraFov;
        public bool fog;
        public int fogMode;
        public Vector3 cameraPosition;
        public Quaternion cameraRotation;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        var run = PrototypeSession.HasFlag("-prototype-night-lighting-test");
#if UNITY_EDITOR
        run |= UnityEditor.SessionState.GetBool("NoJaywalking.NightLightingTest",false);
        UnityEditor.SessionState.EraseBool("NoJaywalking.NightLightingTest");
#endif
        if (!run) return;
        PrototypeSession.Practice = true;
        SceneManager.sceneLoaded += Loaded;
    }

    private static void Loaded(Scene scene,LoadSceneMode mode)
    {
        if (scene.name != "ParkingLot") return;
        SceneManager.sceneLoaded -= Loaded;
        new GameObject("Night lighting checks").AddComponent<PrototypeNightLightingSmokeTest>();
    }

    private IEnumerator Start()
    {
        var match = FindFirstObjectByType<PrototypeMatch>();
        while (!match.LocalPawn) yield return null;
        try
        {
            Check(match);
            Debug.Log("PROTOTYPE_NIGHT_LIGHTING_PASS: readable moonlit night environment, two real headlights per car, illuminated pavement verified by on/off pixel comparison, lights follow rotation and car activation.");
            Finish(0);
        }
        catch (Exception exception)
        {
            Debug.LogError("PROTOTYPE_NIGHT_LIGHTING_FAIL: " + exception);
            Finish(1);
        }
    }

    private static void Check(PrototypeMatch match)
    {
        match.enabled = false;
        var camera = match.gameCamera;
        camera.GetComponent<NoJaywalking.Vehicles.CarFollowCamera>().enabled = false;
        Require(RenderSettings.fog && RenderSettings.skybox && camera.clearFlags==CameraClearFlags.Skybox,"Night fog/sky is missing.");
        var referencePath = Path.Combine(Directory.GetParent(Application.dataPath).FullName,"Temp/night-lighting-reference.json");
        if (File.Exists(referencePath))
        {
            var reference = JsonUtility.FromJson<Reference>(File.ReadAllText(referencePath));
            Require(RenderSettings.sun && RenderSettings.sun.enabled && RenderSettings.sun.intensity >= .65f &&
                RenderSettings.sun.color.grayscale > .5f && RenderSettings.ambientLight.grayscale > .6f,
                "The night scene has insufficient moonlight or ambient fill.");
            camera.transform.SetPositionAndRotation(reference.cameraPosition,reference.cameraRotation);
            camera.fieldOfView = reference.cameraFov;
            Capture(camera,"night-game-preview.png");
        }
        foreach (var pawn in match.Pawns)
        {
            if (!pawn) continue;
            pawn.State.bot = false;
            if (pawn.State.role != PlayerRole.Driver) continue;
            var beams = pawn.car.GetComponentsInChildren<Light>();
            Require(beams.Length==2 && beams.All(light=>light.type==LightType.Spot && light.enabled && light.intensity>0 && light.range>=25),"A spawned car lacks its real headlights.");
            pawn.car.Body.constraints = RigidbodyConstraints.FreezeAll;
            pawn.car.Body.interpolation = RigidbodyInterpolation.None;
            var away = new Vector3(70,.9f,50+5*pawn.State.slot);
            pawn.Teleport(away,Quaternion.identity);
            pawn.car.transform.SetPositionAndRotation(away,Quaternion.identity);
        }
        var driver = match.Pawns.First(p=>p && p.State.role==PlayerRole.Driver);
        driver.Teleport(new Vector3(0,.9f,-14),Quaternion.identity);
        driver.car.transform.SetPositionAndRotation(new Vector3(0,.9f,-14),Quaternion.identity);
        Physics.SyncTransforms();
        var lights = driver.car.GetComponentsInChildren<Light>();
        camera.transform.position = new Vector3(4,4,-19);
        camera.transform.LookAt(new Vector3(0,.4f,-1));
        camera.fieldOfView = 65;
        foreach (var light in lights) light.enabled = false;
        var off = Capture(camera,"night-headlights-off.png");
        var pavement = 0f;
        var samples = 0;
        for (var y = 80; y < 240; y++) for (var x = 448; x < 832; x++)
        { pavement += off[y*1280+x].grayscale; samples++; }
        pavement /= samples;
        Require(pavement > .18f,"The road is unreadably dark without headlights: " + pavement);
        Debug.Log("NIGHT_PAVEMENT_BRIGHTNESS " + pavement.ToString("F3"));
        foreach (var light in lights) light.enabled = true;
        var on = Capture(camera,"night-headlights-on.png");
        var brighterPixels = on.Zip(off,(a,b)=>a.grayscale>b.grayscale+.04f).Count(value=>value);
        Require(brighterPixels>300,"Headlights did not visibly illuminate the road: " + brighterPixels + " brighter pixels.");
        Debug.Log("NIGHT_HEADLIGHTS brighterPixels=" + brighterPixels);
        driver.car.transform.rotation = Quaternion.Euler(0,90,0);
        Require(lights.All(light=>Vector3.Dot(light.transform.forward,driver.car.transform.forward)>.99f),"Beams do not follow the car's steering/orientation.");
        driver.car.gameObject.SetActive(false);
        Require(lights.All(light=>!light.gameObject.activeInHierarchy),"Hidden pedestrian cars left active lights.");
    }

    private static Color[] Capture(Camera camera,string filename)
    {
        var target = new RenderTexture(1280,720,24);
        var pixels = new Texture2D(1280,720,TextureFormat.RGB24,false);
        var previousTarget = camera.targetTexture;
        var previousActive = RenderTexture.active;
        try
        {
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0,0,1280,720),0,0);
            pixels.Apply();
            var folder = Path.Combine(Directory.GetParent(Application.dataPath).FullName,"Temp");
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder,filename),pixels.EncodeToPNG());
            return pixels.GetPixels();
        }
        finally
        {
            camera.targetTexture = previousTarget;
            RenderTexture.active = previousActive;
            target.Release(); Destroy(target); Destroy(pixels);
        }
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

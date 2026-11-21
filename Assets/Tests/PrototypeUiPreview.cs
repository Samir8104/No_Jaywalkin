#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using NoJaywalking.Prototype;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public sealed class PrototypeUiPreview : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Register()
    {
        if (!PrototypeSession.HasFlag("-prototype-ui-preview")) return;
        new GameObject("UI preview").AddComponent<PrototypeUiPreview>();
    }

    private IEnumerator Start()
    {
        yield return new WaitForSecondsRealtime(1);
        var menu = FindFirstObjectByType<PrototypeLobbyMenu>();
        if (menu) Save(Camera.main,menu.DrawUi,"prototype-menu-preview.png");
        else SaveLobby("prototype-menu-preview.png");
        PrototypeSession.Practice = true;
        DontDestroyOnLoad(gameObject);
        SceneManager.LoadScene("ParkingLot");
        yield return new WaitForSecondsRealtime(7);
        var match = FindFirstObjectByType<PrototypeMatch>();
        Save(match.gameCamera,FindFirstObjectByType<PrototypeHud>().DrawUi,"prototype-hud-preview.png");
        Debug.Log("PROTOTYPE_UI_PREVIEW_PASS");
        Application.Quit(0);
    }

    internal static void Save(Camera gameCamera,Action draw,string filename,int width = 1280,int height = 720)
    {
        draw();
        var component = draw.Target as Component;
        SaveCanvas(gameCamera, component.GetComponent<Canvas>(), filename, width, height);
    }
    internal static void SaveLobby(string filename)
    {
        SaveCanvas(Camera.main, FindFirstObjectByType<Canvas>(), filename);
    }

    private static void SaveCanvas(Camera camera, Canvas canvas, string filename,int width = 1280,int height = 720)
    {

        var oldMode = canvas.renderMode;
        var oldCamera = canvas.worldCamera;
        var oldDistance = canvas.planeDistance;
        var oldTarget = camera.targetTexture;
        var oldActive = RenderTexture.active;
        var target = new RenderTexture(width,height,24,RenderTextureFormat.ARGB32);
        var pixels = new Texture2D(width,height,TextureFormat.RGB24,false);
        try
        {
            camera.targetTexture = target;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = camera.nearClipPlane + .01f;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0,0,width,height),0,0); pixels.Apply();
            File.WriteAllBytes(Path.Combine(Directory.GetParent(Application.dataPath).FullName,filename),pixels.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = oldTarget;
            canvas.renderMode = oldMode;
            canvas.worldCamera = oldCamera;
            canvas.planeDistance = oldDistance;
            RenderTexture.active = oldActive;
            Canvas.ForceUpdateCanvases();
            target.Release(); Destroy(target); Destroy(pixels);
        }
    }
}
#endif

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

    internal static void Save(Camera gameCamera,Action draw,string filename)
    {
        var items = PrototypeGui.Capture(draw);
        var root = new GameObject("Offscreen UI canvas",typeof(RectTransform),typeof(Canvas));
        root.layer = 31;
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        root.GetComponent<RectTransform>().sizeDelta = new Vector2(1280,720);
        root.transform.position = new Vector3(1000,1000,1000);
        var corners = new Texture2D(32,32,TextureFormat.RGBA32,false);
        for (var y = 0; y < 32; y++) for (var x = 0; x < 32; x++)
        {
            var d = new Vector2(Mathf.Max(0,Mathf.Abs(x-15.5f)-5.5f),Mathf.Max(0,Mathf.Abs(y-15.5f)-5.5f)).magnitude;
            corners.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(10.5f-d)));
        }
        corners.Apply();
        var sprite = Sprite.Create(corners,new Rect(0,0,32,32),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect,new Vector4(12,12,12,12));
        foreach (var item in items)
        {
            var element = new GameObject("UI element",typeof(RectTransform),typeof(CanvasRenderer));
            element.layer = 31;
            var rect = element.GetComponent<RectTransform>();
            rect.SetParent(root.transform,false);
            rect.anchorMin = rect.anchorMax = new Vector2(0,1);
            rect.pivot = new Vector2(0,1);
            rect.anchoredPosition = new Vector2(item.rect.x,-item.rect.y);
            rect.sizeDelta = item.rect.size;
            if (item.texture)
            {
                rect.pivot = new Vector2(.5f,.5f);
                rect.anchoredPosition = new Vector2(item.rect.center.x,-item.rect.center.y);
                rect.localRotation = Quaternion.Euler(0,0,-item.rotation);
                var image = element.AddComponent<RawImage>();
                image.texture = item.texture; image.color = item.color;
            }
            else if (item.text == null)
            {
                var image = element.AddComponent<UnityEngine.UI.Image>();
                image.sprite = sprite; image.type = UnityEngine.UI.Image.Type.Sliced; image.color = item.color;
            }
            else
            {
                var text = element.AddComponent<Text>();
                text.font = item.font ? item.font : PrototypeGui.UiFont;
                text.text = item.text; text.fontSize = item.size; text.fontStyle = item.bold ? FontStyle.Bold : FontStyle.Normal;
                text.color = item.color; text.alignment = item.alignment;
                text.horizontalOverflow = HorizontalWrapMode.Wrap; text.verticalOverflow = VerticalWrapMode.Overflow;
            }
        }
        Canvas.ForceUpdateCanvases();
        var uiCamera = new GameObject("Offscreen UI camera").AddComponent<Camera>();
        uiCamera.transform.position = root.transform.position + Vector3.back*100;
        uiCamera.orthographic = true; uiCamera.orthographicSize = 360; uiCamera.aspect = 1280f/720;
        uiCamera.nearClipPlane = .1f; uiCamera.farClipPlane = 200;
        uiCamera.cullingMask = 1 << 31;
        uiCamera.clearFlags = CameraClearFlags.SolidColor; uiCamera.backgroundColor = Color.clear;
        var target = new RenderTexture(1280,720,24,RenderTextureFormat.ARGB32);
        var pixels = new Texture2D(1280,720,TextureFormat.RGBA32,false);
        var previousActive = RenderTexture.active;
        var previousTarget = gameCamera.targetTexture;
        try
        {
            gameCamera.targetTexture = target;
            gameCamera.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0,0,1280,720),0,0); pixels.Apply();
            var world = pixels.GetPixels();
            uiCamera.targetTexture = target;
            uiCamera.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0,0,1280,720),0,0); pixels.Apply();
            var overlay = pixels.GetPixels();
            for (var i = 0; i < world.Length; i++)
            {
                // UI is rendered over transparent black, so its RGB is already premultiplied.
                var a = overlay[i].a;
                world[i] = new Color(overlay[i].r+world[i].r*(1-a),overlay[i].g+world[i].g*(1-a),overlay[i].b+world[i].b*(1-a),1);
            }
            pixels.SetPixels(world); pixels.Apply();
            File.WriteAllBytes(Path.Combine(Directory.GetParent(Application.dataPath).FullName,filename),pixels.EncodeToPNG());
        }
        finally
        {
            gameCamera.targetTexture = previousTarget;
            RenderTexture.active = previousActive;
            target.Release(); Destroy(target); Destroy(pixels); Destroy(root); Destroy(uiCamera.gameObject); Destroy(sprite); Destroy(corners);
        }
    }

    internal static void SaveLobby(string filename)
    {
        var camera = Camera.main;
        var canvas = FindFirstObjectByType<Canvas>();
        var oldMode = canvas.renderMode;
        var oldCamera = canvas.worldCamera;
        var oldDistance = canvas.planeDistance;
        var oldTarget = camera.targetTexture;
        var oldActive = RenderTexture.active;
        var target = new RenderTexture(1280,720,24,RenderTextureFormat.ARGB32);
        var pixels = new Texture2D(1280,720,TextureFormat.RGB24,false);
        try
        {
            camera.targetTexture = target;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 10;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0,0,1280,720),0,0); pixels.Apply();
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

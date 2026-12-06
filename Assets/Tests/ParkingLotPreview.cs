#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.IO;
using UnityEngine;

internal static class ParkingLotPreview
{
    // An offscreen render also works when test players have hidden windows.
    internal static void Save(Camera camera, string filename, Vector3 position, Vector3 target)
    {
        var oldPosition = camera.transform.position;
        var oldRotation = camera.transform.rotation;
        var previousTarget = camera.targetTexture;
        var previousActive = RenderTexture.active;
        var previousFov = camera.fieldOfView;
        var texture = new RenderTexture(1280,720,24);
        var pixels = new Texture2D(1280,720,TextureFormat.RGB24,false);
        try
        {
            camera.transform.position = position;
            camera.transform.LookAt(target);
            camera.fieldOfView = 65;
            camera.targetTexture = texture;
            camera.Render();
            RenderTexture.active = texture;
            pixels.ReadPixels(new Rect(0,0,1280,720),0,0);
            pixels.Apply();
            File.WriteAllBytes(Path.Combine(Directory.GetParent(Application.dataPath).FullName,filename),pixels.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = previousTarget;
            RenderTexture.active = previousActive;
            camera.fieldOfView = previousFov;
            camera.transform.SetPositionAndRotation(oldPosition,oldRotation);
            texture.Release();
            Object.Destroy(texture);
            Object.Destroy(pixels);
        }
    }
}
#endif

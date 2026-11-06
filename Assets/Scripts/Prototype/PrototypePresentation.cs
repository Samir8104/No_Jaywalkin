using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace NoJaywalking.Prototype
{
    public static class PrototypePresentation
    {
        private static bool _displayConfigured;
        public static readonly Color NightFill = new Color(.62f, .68f, .76f);
        public static readonly Color MoonColor = new Color(.82f, .88f, 1);
        public static readonly Color NightFog = new Color(.37f, .43f, .53f);
        public const float MoonIntensity = .75f;
        public const float NightFogDensity = .008f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            _displayConfigured = false;
            SceneManager.sceneLoaded -= SceneLoaded;
            SceneManager.sceneLoaded += SceneLoaded;
        }

        private static void SceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "LobbySample" && scene.name != "PrototypeMenu" && scene.name != "ParkingLot")
            {
                return;
            }
            if (!_displayConfigured)
            {
                _displayConfigured = true;
#if !UNITY_EDITOR
                var pc = Array.IndexOf(QualitySettings.names, "PC");
                if (pc >= 0)
                {
                    QualitySettings.SetQualityLevel(pc, true);
                }
                if (QualitySettings.renderPipeline is UniversalRenderPipelineAsset pipeline)
                {
                    pipeline.renderScale = 1;
                }
                var args = Environment.GetCommandLineArgs();
                // Explicit test/window arguments still work. Normal launches replace stale low-resolution preferences.
                if (!Application.isBatchMode && Array.IndexOf(args, "-screen-width") < 0 &&
                    Array.IndexOf(args, "-screen-height") < 0 && Array.IndexOf(args, "-screen-fullscreen") < 0)
                {
                    var display = Screen.currentResolution;
                    Screen.SetResolution(display.width, display.height, FullScreenMode.FullScreenWindow);
                }
#endif
            }
            if (scene.name != "LobbySample")
            {
                ApplyScene(scene);
            }
        }

        private static void ApplyNightLighting(Scene scene)
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = NightFill;
            RenderSettings.fogColor = NightFog;
            RenderSettings.fogDensity = NightFogDensity;
            Light moon = null;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var light in root.GetComponentsInChildren<Light>(true))
                    if (light.type == LightType.Directional && light.gameObject.activeInHierarchy)
                    {
                        moon = light;
                        break;
                    }
            if (!moon)
            {
                var lighting = new GameObject("Moonlight");
                SceneManager.MoveGameObjectToScene(lighting,scene);
                moon = lighting.AddComponent<Light>();
                moon.type = LightType.Directional;
                moon.transform.rotation = Quaternion.Euler(50,-35,0);
            }
            moon.enabled = true;
            moon.color = MoonColor;
            moon.intensity = MoonIntensity;
            moon.shadows = LightShadows.Soft;
            moon.shadowStrength = .45f;
#if UNITY_EDITOR
            moon.lightmapBakeType = LightmapBakeType.Realtime;
#endif
            RenderSettings.sun = moon;
        }

        public static void ApplyScene(Scene scene)
        {
            if (scene.name == "ParkingLot" || scene.name == "PrototypeMenu")
            {
                ApplyNightLighting(scene);
            }
            // Supply the same ambient probe in the editor and player, including unbaked scenes.
            if (RenderSettings.ambientMode == AmbientMode.Flat)
            {
                var probe = new SphericalHarmonicsL2();
                probe.AddAmbientLight(RenderSettings.ambientLight.linear);
                RenderSettings.ambientProbe = probe;
            }
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var camera in root.GetComponentsInChildren<Camera>(true))
                {
                    camera.allowDynamicResolution = false;
                    if (RenderSettings.skybox)
                    {
                        camera.clearFlags = CameraClearFlags.Skybox;
                    }
                    var data = camera.GetUniversalAdditionalCameraData();
                    data.renderPostProcessing = true;
                    data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                    data.antialiasingQuality = AntialiasingQuality.High;
                }
            }
        }
    }
}

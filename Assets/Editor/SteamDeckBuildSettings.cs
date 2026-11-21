using System;
using NoJaywalking.Prototype;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// The Deck keeps its display/frame pacing settings and now shares PC visual quality.
public sealed class SteamDeckBuildSettings : IPreprocessBuildWithReport
{
    public const string PipelinePath = "Assets/Settings/SteamDeck_RPAsset.asset";
    public const string RendererPath = "Assets/Settings/SteamDeck_Renderer.asset";
    public int callbackOrder => -100;

    [MenuItem("Tools/No Jaywalking/Build Windows for PC and Steam Deck")]
    public static void BuildWindows()
    {
        Configure();
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { LobbySampleMenuBuilder.ScenePath, PrototypeBuilder.ArenaPath },
            locationPathName = "Builds/SteamDeckProton/No Jaywalking.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        });
        if (report.summary.result != BuildResult.Succeeded)
        {
            throw new BuildFailedException("Windows/Proton build failed: " + report.summary.result);
        }
        Debug.Log("STEAM_DECK_WINDOWS_BUILD_PASS");
    }

    [MenuItem("Tools/No Jaywalking/Configure Steam Deck Graphics")]
    public static void Configure()
    {
        var quality = new SerializedObject(Unsupported.GetSerializedAssetInterfaceSingleton("QualitySettings"));
        var levels = quality.FindProperty("m_QualitySettings");
        var pcIndex = Array.IndexOf(QualitySettings.names, "PC");
        if (pcIndex < 0)
        {
            throw new BuildFailedException("The PC quality level is missing.");
        }
        var index = Array.IndexOf(QualitySettings.names, PrototypePresentation.DeckQuality);
        if (index < 0)
        {
            index = levels.arraySize;
            levels.InsertArrayElementAtIndex(index);
        }
        var pc = levels.GetArrayElementAtIndex(pcIndex);
        var deck = levels.GetArrayElementAtIndex(index);
        deck.FindPropertyRelative("name").stringValue = PrototypePresentation.DeckQuality;
        deck.FindPropertyRelative("customRenderPipeline").objectReferenceValue =
            pc.FindPropertyRelative("customRenderPipeline").objectReferenceValue;
        deck.FindPropertyRelative("lodBias").floatValue = pc.FindPropertyRelative("lodBias").floatValue;
        quality.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
        Debug.Log("STEAM_DECK_GRAPHICS_CONFIGURED");
    }

    public void OnPreprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.StandaloneWindows64 && report.summary.platform != BuildTarget.StandaloneLinux64)
        {
            return;
        }
        var index = Array.IndexOf(QualitySettings.names, PrototypePresentation.DeckQuality);
        if (index < 0 || !QualitySettings.GetRenderPipelineAssetAt(index))
        {
            throw new BuildFailedException("Configure Steam Deck Graphics from Tools > No Jaywalking before building.");
        }
    }
}

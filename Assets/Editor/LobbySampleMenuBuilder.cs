using System.Linq;
using System.Collections.Generic;
using NoJaywalking.Prototype;
using PurrLobby;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class LobbySampleMenuBuilder
{
    public const string ScenePath = "Assets/Scenes/LobbySample.unity";

    [MenuItem("Tools/No Jaywalking/Configure Lobby Sample Menu")]
    public static void ConfigureMenu()
    {
        var previous = SceneManager.GetActiveScene();
        var scene = SceneManager.GetSceneByPath(ScenePath);
        var opened = !scene.isLoaded;
        if (opened)
        {
            scene = EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Additive);
        }
        try
        {
            SceneManager.SetActiveScene(scene);
            T Find<T>() where T : Component => scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<T>(true)).First();
            var manager = Find<LobbyManager>();
            var views = Find<ViewManager>();
            var main = Find<MainMenuView>().transform;
            var menu = manager.GetComponent<LobbySampleMenu>();
            if (!menu)
            {
                menu = manager.gameObject.AddComponent<LobbySampleMenu>();
            }
            menu.lobbyManager = manager;
            menu.views = views;
            var settings = new SerializedObject(views);
            settings.FindProperty("showErrorsOnlyAfterLobbyAction").boolValue = true;
            settings.ApplyModifiedPropertiesWithoutUndo();
            manager.createRoomArgs.maxPlayers = MatchRules.MaxPlayers;
            manager.createRoomArgs.roomProperties.FromDictionary(new Dictionary<string,string> {{"NJPrototype","1"}});
            manager.searchRoomArgs.FromDictionary(new Dictionary<string,string> {{"NJPrototype","1"}});
            var switcher = new SerializedObject(Find<SceneSwitcher>());
            switcher.FindProperty("nextScene").stringValue = "ParkingLot";
            // This scene already has a persistent OnAllReady -> SwitchScene listener.
            switcher.FindProperty("subscribeToOnAllReady").boolValue = false;
            switcher.ApplyModifiedPropertiesWithoutUndo();
            var browse = main.Find("Browse").GetComponent<Button>();
            var singleplayer = main.Find("Singleplayer");
            if (!singleplayer)
            {
                singleplayer = Object.Instantiate(browse.gameObject,main).transform;
                singleplayer.name = "Singleplayer";
            }
            var button = singleplayer.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            UnityEventTools.AddPersistentListener(button.onClick,menu.StartSingleplayer);
            var label = button.GetComponentInChildren<TMP_Text>();
            label.text = "Singleplayer (Bots)";
            label.enableAutoSizing = true;
            label.fontSizeMin = 32;
            label.fontSizeMax = 56;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            SetHeight(main.Find("Create"),.57917523f,.6834227f);
            SetHeight(browse.transform,.453f,.56f);
            SetHeight(singleplayer,.317f,.424f);
            SetHeight(main.Find("Join"),.08300001f,.28782478f);
            singleplayer.SetSiblingIndex(browse.transform.GetSiblingIndex()+1);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            var first = new[] {new EditorBuildSettingsScene(ScenePath,true),new EditorBuildSettingsScene(PrototypeBuilder.ArenaPath,true)};
            EditorBuildSettings.scenes = first.Concat(EditorBuildSettings.scenes.Where(s => s.path != ScenePath && s.path != PrototypeBuilder.ArenaPath)).ToArray();
            AssetDatabase.SaveAssets();
        }
        finally
        {
            SceneManager.SetActiveScene(previous);
            if (opened)
            {
                EditorSceneManager.CloseScene(scene,true);
            }
        }
    }

    private static void SetHeight(Transform transform,float bottom,float top)
    {
        var rect = (RectTransform)transform;
        rect.anchorMin = new Vector2(rect.anchorMin.x,bottom);
        rect.anchorMax = new Vector2(rect.anchorMax.x,top);
    }
}

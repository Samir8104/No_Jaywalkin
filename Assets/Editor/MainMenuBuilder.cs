using System.Linq;
using System.Collections.Generic;
using NoJaywalking;
using PurrLobby;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class MainMenuBuilder
{
    public const string ScenePath = "Assets/Scenes/LobbySample.unity";

    [MenuItem("Tools/No Jaywalking/Configure Main Menu")]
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
            var menu = manager.GetComponent<MainMenuController>();
            if (!menu)
            {
                menu = manager.gameObject.AddComponent<MainMenuController>();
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
            label.text = "Singleplayer";
            label.enableAutoSizing = true;
            label.fontSizeMin = 18;
            label.fontSizeMax = 50;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            SetHeight(main.Find("Create"),.59f,.68f);
            SetHeight(browse.transform,.485f,.575f);
            SetHeight(singleplayer,.38f,.47f);
            if (main.Find("Tutorial") is RectTransform tutorial)
            {
                SetHeight(tutorial,.275f,.365f);
            }
            SetHeight(main.Find("Join"),.05f,.26f);
            singleplayer.SetSiblingIndex(browse.transform.GetSiblingIndex()+1);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            var first = new[] {new EditorBuildSettingsScene(ScenePath,true),new EditorBuildSettingsScene(GameBuilder.ArenaPath,true)};
            EditorBuildSettings.scenes = first.Concat(EditorBuildSettings.scenes.Where(s => s.path != ScenePath && s.path != GameBuilder.ArenaPath)).ToArray();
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

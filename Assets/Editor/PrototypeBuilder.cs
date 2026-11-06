using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NoJaywalking.Prototype;
using PurrLobby;
using PurrLobby.Providers;
using PurrNet;
using PurrNet.Steam;
using PurrNet.Transports;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class PrototypeBuilder
{
    public const string MenuPath = "Assets/Scenes/PrototypeMenu.unity";
    public const string ArenaPath = "Assets/Scenes/ParkingLot.unity";
    public const string PawnPath = "Assets/Prefabs/Prototype/Pedestrian.prefab";
    private const string ArtPath = "Assets/Materials/Prototype";
    private const string PayphonePath = "Assets/TirgamesAssets/StylizedWorld/Locations/Urban/ExteriorProps/Prefabs/StreetPayPhone01_1.prefab";
    private static Material _red, _yellow, _blue, _ink, _white, _asphalt, _cream, _green, _wood, _orange, _glass;

    [MenuItem("Tools/No Jaywalking/Create Full Prototype")]
    public static void CreatePrototype()
    {
        Directory.CreateDirectory(ArtPath);
        Directory.CreateDirectory("Assets/Prefabs/Prototype");
        AssetDatabase.Refresh();
        if (!File.Exists(CarPlaygroundBuilder.PrefabPath))
        {
            CarPlaygroundBuilder.CreatePlayground();
        }
        _red = Mat("Red", MatchRules.TeamColor(0));
        _blue = Mat("Blue", MatchRules.TeamColor(1));
        _yellow = Mat("Road Markings", new Color(.94f,.74f,.28f));
        _ink = Mat("Ink", new Color(.075f,.13f,.2f));
        _white = Mat("Paint", new Color(.98f,.97f,.85f));
        _asphalt = Mat("Warm Asphalt", new Color(.39f,.46f,.50f));
        _cream = Mat("Pavement", new Color(.79f,.78f,.65f));
        _green = Mat("Leaves", new Color(.24f,.66f,.33f));
        _wood = Mat("Wood", new Color(.49f,.30f,.16f));
        _orange = Mat("Orange", new Color(1,.39f,.19f));
        _glass = Mat("Windows", new Color(.25f,.52f,.66f));
        var previousScene = SceneManager.GetActiveScene();
        var work = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(work);
            BuildPawn();
            var objectives = BuildParkingLot();
            var camera = LightingAndCamera();
            var game = new GameObject("Match Authority");
            var match = game.AddComponent<PrototypeMatch>();
            match.pedestrianPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PawnPath);
            match.carPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CarPlaygroundBuilder.PrefabPath);
            match.objectives = objectives;
            match.gameCamera = camera;
            game.AddComponent<PrototypeHud>().match = match;
            CloneNetworkManager(work, match);
            EditorSceneManager.SaveScene(work, ArenaPath);
        }
        finally
        {
            SceneManager.SetActiveScene(previousScene);
            EditorSceneManager.CloseScene(work, true);
        }

        work = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(work);
            BuildParkingLot();
            var camera = LightingAndCamera();
            camera.transform.position = new Vector3(67, 48, -76);
            camera.transform.LookAt(new Vector3(0,1,8));
            var car = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(CarPlaygroundBuilder.PrefabPath), work);
            car.transform.SetPositionAndRotation(new Vector3(10,.8f,-5), Quaternion.Euler(0,-40,0));
            car.GetComponent<NoJaywalking.Vehicles.ArcadeCarController>().enabled = false;
            car.GetComponent<Rigidbody>().isKinematic = true;
            var lobbyObject = new GameObject("Steam Lobby");
            var provider = lobbyObject.AddComponent<SteamLobbyProvider>();
            var providerSettings = new SerializedObject(provider);
            providerSettings.FindProperty("handleSteamInit").boolValue = true;
            providerSettings.ApplyModifiedPropertiesWithoutUndo();
            var manager = lobbyObject.AddComponent<LobbyManager>();
            var managerSettings = new SerializedObject(manager);
            managerSettings.FindProperty("currentProvider").objectReferenceValue = provider;
            managerSettings.ApplyModifiedPropertiesWithoutUndo();
            new GameObject("Main Menu").AddComponent<PrototypeLobbyMenu>().lobbyManager = manager;
            EditorSceneManager.SaveScene(work, MenuPath);
        }
        finally
        {
            SceneManager.SetActiveScene(previousScene);
            EditorSceneManager.CloseScene(work, true);
        }
        LobbySampleMenuBuilder.ConfigureMenu();
        var scenes = new List<EditorBuildSettingsScene> { new(LobbySampleMenuBuilder.ScenePath,true), new(ArenaPath,true) };
        scenes.AddRange(EditorBuildSettings.scenes.Where(s => s.path != LobbySampleMenuBuilder.ScenePath && s.path != ArenaPath));
        EditorBuildSettings.scenes = scenes.ToArray();
        AssetDatabase.SaveAssets();
        Debug.Log("PROTOTYPE_CREATED: menu, parking lot, match system, and pedestrian prefab.");
    }

    [MenuItem("Tools/No Jaywalking/Build Full Prototype")]
    public static void BuildPrototype()
    {
        LobbySampleMenuBuilder.ConfigureMenu();
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { LobbySampleMenuBuilder.ScenePath, ArenaPath },
            locationPathName = "Builds/NoJaywalkingPrototype/No Jaywalking.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.Development
        });
        if (report.summary.result != BuildResult.Succeeded)
        {
            throw new Exception("Prototype build failed: " + report.summary.result);
        }
        Debug.Log("PROTOTYPE_BUILD_PASS");
    }

    [MenuItem("Tools/No Jaywalking/Update Prototype Lighting and Display")]
    public static void UpdatePresentation()
    {
        PlayerSettings.defaultScreenWidth = 1920;
        PlayerSettings.defaultScreenHeight = 1080;
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.resizableWindow = true;
        foreach (var path in new[] { MenuPath, ArenaPath })
        {
            var previous = SceneManager.GetActiveScene();
            var scene = SceneManager.GetSceneByPath(path);
            var opened = !scene.isLoaded;
            if (opened)
            {
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            }
            try
            {
                SceneManager.SetActiveScene(scene);
                PrototypePresentation.ApplyScene(scene);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            finally
            {
                SceneManager.SetActiveScene(previous);
                if (opened)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }
        AssetDatabase.SaveAssets();
    }

    private static void CloneNetworkManager(Scene target, PrototypeMatch match)
    {
        var sourceScene = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        var opened = !sourceScene.isLoaded;
        if (opened)
        {
            sourceScene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Additive);
        }
        try
        {
            var source = sourceScene.GetRootGameObjects().First(go => go.GetComponent<NetworkManager>());
            var clone = Object.Instantiate(source);
            clone.name = "NetworkManager";
            SceneManager.MoveGameObjectToScene(clone, target);
            var oldStarter = clone.GetComponent<ConnectionStarter>();
            if (oldStarter)
            {
                Object.DestroyImmediate(oldStarter);
            }
            var manager = clone.GetComponent<NetworkManager>();
            var settings = new SerializedObject(manager);
            settings.FindProperty("_dontDestroyOnLoad").boolValue = false;
            settings.FindProperty("_startServerFlags").intValue = 0;
            settings.FindProperty("_startClientFlags").intValue = 0;
            settings.ApplyModifiedPropertiesWithoutUndo();
            var connection = clone.AddComponent<PrototypeConnection>();
            connection.manager = manager;
            connection.steamTransport = clone.GetComponent<SteamTransport>();
            connection.localTransport = clone.AddComponent<UDPTransport>();
            connection.match = match;
        }
        finally
        {
            if (opened)
            {
                EditorSceneManager.CloseScene(sourceScene, true);
            }
            SceneManager.SetActiveScene(target);
        }
    }

    private static void BuildPawn()
    {
        var root = new GameObject("Pedestrian");
        var character = root.AddComponent<CharacterController>();
        character.height = 2;
        character.center = Vector3.up;
        character.radius = .34f;
        character.stepOffset = .3f;
        character.slopeLimit = 50;
        var pawn = root.AddComponent<PrototypePawn>();
        pawn.character = character;
        pawn.redMaterial = _red;
        pawn.blueMaterial = _blue;
        var model = new GameObject("Blocky body").transform;
        model.SetParent(root.transform,false);
        pawn.model = model;
        Part("Hips", model, new Vector3(0,.95f,0), new Vector3(.48f,.28f,.32f), _red, false);
        Part("Torso", model, new Vector3(0,1.30f,0), new Vector3(.54f,.52f,.32f), _red, false);
        Part("Head", model, new Vector3(0,1.83f,0), Vector3.one*.4f, _red, false);
        Part("Face", model, new Vector3(-.095f,1.86f,.205f), new Vector3(.065f,.065f,.015f), _ink, false);
        Part("Face", model, new Vector3(.095f,1.86f,.205f), new Vector3(.065f,.065f,.015f), _ink, false);
        pawn.leftArm = Part("Left arm", model, new Vector3(-.42f,1.25f,0), new Vector3(.18f,.55f,.20f), _red, false).transform;
        pawn.rightArm = Part("Right arm", model, new Vector3(.42f,1.25f,0), new Vector3(.18f,.55f,.20f), _red, false).transform;
        pawn.leftLeg = Part("Left leg", model, new Vector3(-.16f,.47f,0), new Vector3(.22f,.67f,.25f), _red, false).transform;
        pawn.rightLeg = Part("Right leg", model, new Vector3(.16f,.47f,0), new Vector3(.22f,.67f,.25f), _red, false).transform;
        PrefabUtility.SaveAsPrefabAsset(root, PawnPath);
        Object.DestroyImmediate(root);
    }

    private static Transform[] BuildParkingLot()
    {
        var root = new GameObject("Parking Lot").transform;
        BuildSurface(root);
        var planter = Mat("Planter", new Color(.43f,.48f,.49f));
        var container = Mat("Container", new Color(.43f,.57f,.59f));
        var palette = new[] { new Color(.80f,.56f,.43f), new Color(.43f,.62f,.68f), new Color(.68f,.63f,.77f), new Color(.73f,.75f,.55f) };
        for (var side = -1; side <= 1; side += 2)
        {
            for (var x = -76; x <= 76; x += 4)
            {
                GroundPart("Sidewalk",root,x,side*67,.1f,new Vector3(4,.2f,6),_cream);
                GroundPart("Kerb",root,x,side*63.8f,.12f,new Vector3(4,.24f,.35f),_cream);
            }
            for (var z = -62; z <= 62; z += 4)
            {
                GroundPart("Sidewalk",root,side*83,z,.1f,new Vector3(6,.2f,4),_cream);
                GroundPart("Kerb",root,side*79.8f,z,.12f,new Vector3(.35f,.24f,4),_cream);
            }
            for (var x = -68; x <= 68; x += 8)
            {
                GroundPart("Parking stripe",root,x,side*52,.012f,new Vector3(.14f,.024f,7),_white,false);
                if ((x+68)%24 == 0)
                {
                    ParkedCar(root,ParkingLotLayout.Ground(x+3,side*52,.64f),side>0?180:0,(x+68)%48==0?_orange:container);
                }
            }
            for (var z = -54; z <= 54; z += 8)
            {
                var stripe = GroundPart("Lane marking",root,side*8,z,.015f,new Vector3(.13f,.03f,4),_yellow,false);
                var rise = ParkingLotLayout.Height(side*8,z+2)-ParkingLotLayout.Height(side*8,z-2);
                stripe.transform.rotation = Quaternion.Euler(-Mathf.Atan2(rise,4)*Mathf.Rad2Deg,0,0);
            }
            foreach (var x in new[] {-52f,-26f,0f,26f,52f})
            {
                var z = side > 0 ? 43 : -44;
                GroundPart("Planter island",root,x,z,.24f,new Vector3(5,.48f,4),_cream);
                Tree(root,ParkingLotLayout.Ground(x,z,.48f));
                var benchZ = z+side*3.6f;
                GroundPart("Bench",root,x,benchZ,.65f,new Vector3(2.4f,.2f,.65f),_wood);
                GroundPart("Bench leg",root,x-.9f,benchZ,.3f,new Vector3(.18f,.6f,.55f),_ink);
                GroundPart("Bench leg",root,x+.9f,benchZ,.3f,new Vector3(.18f,.6f,.55f),_ink);
            }
            foreach (var z in new[] {-48f,-8f,38f}) Lamp(root,ParkingLotLayout.Ground(side*72,z));
        }
        for (var x = -10; x <= 10; x += 2)
            GroundPart("Crosswalk",root,x,0,.014f,new Vector3(1.1f,.028f,5),_white,false);

        // Narrow pedestrian shortcuts between the wider vehicle lanes.
        foreach (var x in new[] {-18f,18f}) foreach (var z in new[] {-12f,12f})
        {
            GroundPart("Low planter",root,x,z,.5f,new Vector3(4,1,3),planter);
            Tree(root,ParkingLotLayout.Ground(x,z,1));
        }
        for (var i = 0; i < 6; i++)
        {
            var x = i%2 == 0 ? 38 : 47;
            var z = -14+i*6;
            GroundPart("Concrete barrier",root,x,z,.55f,new Vector3(6,1.1f,.8f),_cream);
            for (var c = -1; c <= 1; c+=2) GroundPart("Bollard",root,x+c*4,z,.55f,new Vector3(.35f,1.1f,.35f),_yellow);
        }
        for (var i = 0; i < 4; i++)
        {
            var x = i < 2 ? -62 : -50;
            var z = i%2 == 0 ? -12 : 12;
            GroundPart("Storage container",root,x,z,1.6f,new Vector3(6,3.2f,9),container);
            GroundPart("Container door",root,x,z-4.55f,1.5f,new Vector3(5.3f,2.7f,.12f),planter);
        }
        for (var i = 0; i < 16; i++)
        {
            var x = i<8 ? -22+i*6 : 22+(i-8)*5;
            var z = i<8 ? 34 : -35;
            GroundPart("Cone base",root,x,z,.08f,new Vector3(.7f,.16f,.7f),_ink);
            var cone = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cone.name = "Traffic marker";
            cone.transform.SetParent(root,false);
            cone.transform.position = ParkingLotLayout.Ground(x,z,.45f);
            cone.transform.localScale = new Vector3(.28f,.4f,.28f);
            cone.GetComponent<Renderer>().sharedMaterial = _orange;
        }
        // Raised loading terrace and lower parking area are connected by broad slopes.
        foreach (var x in new[] {-48f,48f})
        {
            GroundPart("Loading divider",root,x,36,.5f,new Vector3(16,1,.8f),_cream);
            GroundPart("Lower lot divider",root,x,-38,.5f,new Vector3(16,1,.8f),_cream);
        }
        for (var i = 0; i < 11; i++)
        {
            var x = -80+i*16;
            var height = 10+i%3*4;
            var material = Mat("Building " + i%4,palette[i%4]);
            Building(root,ParkingLotLayout.Ground(x,78),new Vector3(14,height,14),material);
            Building(root,ParkingLotLayout.Ground(x,-78),new Vector3(14,18-i%3*3,14),material);
        }
        for (var i = 0; i < 8; i++)
        {
            var z = -60+i*18;
            Building(root,ParkingLotLayout.Ground(-94,z),new Vector3(14,12+i%3*3,16),Mat("Building " + i%4,palette[i%4]));
            Building(root,ParkingLotLayout.Ground(94,z),new Vector3(14,14+i%2*3,16),Mat("Building " + (i+1)%4,palette[(i+1)%4]));
        }
        var positions = new[] {new Vector2(-30,38),new Vector2(30,-40),new Vector2(-56,0),new Vector2(20,-10)};
        var objectives = new Transform[4];
        for (var i = 0; i < positions.Length; i++)
        {
            var objective = new GameObject(i==3 ? "Timing payphone" : "Payphone " + (i+1)).transform;
            objective.SetParent(root,false);
            objective.position = ParkingLotLayout.Ground(positions[i].x,positions[i].y);
            AddPayphoneModel(objective);
            objectives[i] = objective;
        }
        return objectives;
    }

    private static void AddPayphoneModel(Transform objective)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PayphonePath);
        if (!prefab)
        {
            throw new FileNotFoundException("Payphone objective prefab is missing.",PayphonePath);
        }
        var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab,objective.gameObject.scene);
        model.transform.SetParent(objective,false);
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.Euler(0,180,0);
        model.transform.localScale = Vector3.one;
    }

    [MenuItem("Tools/No Jaywalking/Replace Crossings With Payphones")]
    public static void UpdatePayphoneObjectives()
    {
        var previous = SceneManager.GetActiveScene();
        var scene = SceneManager.GetSceneByPath(ArenaPath);
        var opened = !scene.isLoaded;
        if (opened)
        {
            scene = EditorSceneManager.OpenScene(ArenaPath,OpenSceneMode.Additive);
        }
        try
        {
            var match = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PrototypeMatch>(true)).Single();
            for (var i = 0; i < match.objectives.Length; i++)
            {
                var objective = match.objectives[i];
                if (!objective)
                {
                    throw new InvalidOperationException("An objective location is missing.");
                }
                Undo.RegisterFullObjectHierarchyUndo(objective.gameObject,"Replace crossing with payphone");
                // Retain the objective transform and any manually placed flashing lights.
                foreach (Transform child in objective.Cast<Transform>().ToArray())
                    if (child.name is "Base" or "Post" or "Button" or "Sign" or "Label" or "Lettering")
                    {
                        Undo.DestroyObjectImmediate(child.gameObject);
                    }
                var model = objective.Find("StreetPayPhone01_1");
                if (!model)
                {
                    AddPayphoneModel(objective);
                }
                else
                {
                    model.localRotation = Quaternion.Euler(0,180,0);
                }
                objective.name = i==3 ? "Timing payphone" : "Payphone " + (i+1);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }
        finally
        {
            if (previous.IsValid() && previous.isLoaded)
            {
                SceneManager.SetActiveScene(previous);
            }
            if (opened)
            {
                EditorSceneManager.CloseScene(scene,true);
            }
        }
    }

    private static GameObject GroundPart(string name,Transform parent,float x,float z,float y,Vector3 size,Material material,bool collider=true)
        => Part(name,parent,ParkingLotLayout.Ground(x,z,y),size,material,collider);

    private static void BuildSurface(Transform parent)
    {
        const int width = 80, depth = 64;
        var vertices = new Vector3[(width+1)*(depth+1)];
        var uv = new Vector2[vertices.Length];
        var triangles = new int[width*depth*6];
        for (var z = 0; z <= depth; z++) for (var x = 0; x <= width; x++)
        {
            var i = z*(width+1)+x;
            vertices[i] = ParkingLotLayout.Ground(x*2-width,z*2-depth);
            uv[i] = new Vector2(x/(float)width,z/(float)depth);
            if (z == depth || x == width)
            {
                continue;
            }
            var t = (z*width+x)*6;
            triangles[t] = i; triangles[t+1] = i+width+1; triangles[t+2] = i+1;
            triangles[t+3] = i+1; triangles[t+4] = i+width+1; triangles[t+5] = i+width+2;
        }
        var path = ArtPath + "/ParkingSurface.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (!mesh)
        {
            mesh = new Mesh {name="Parking surface"};
            AssetDatabase.CreateAsset(mesh,path);
        }
        mesh.Clear();
        mesh.vertices = vertices; mesh.uv = uv; mesh.triangles = triangles;
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        var surface = new GameObject("Parking surface");
        surface.transform.SetParent(parent,false);
        surface.AddComponent<MeshFilter>().sharedMesh = mesh;
        surface.AddComponent<MeshRenderer>().sharedMaterial = _asphalt;
        surface.AddComponent<MeshCollider>().sharedMesh = mesh;
    }

    private static Camera LightingAndCamera()
    {
        var sun = new GameObject("Moonlight").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = PrototypePresentation.MoonIntensity;
        sun.color = PrototypePresentation.MoonColor;
        sun.shadowStrength = .45f;
        sun.shadows = LightShadows.Soft;
        sun.transform.rotation = Quaternion.Euler(50,-35,0);
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = PrototypePresentation.NightFill;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = PrototypePresentation.NightFog;
        RenderSettings.fogDensity = PrototypePresentation.NightFogDensity;
        RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>("Assets/SkySeries Freebie/CoriolisNight4k.mat");
        var probe = new SphericalHarmonicsL2();
        probe.AddAmbientLight(PrototypePresentation.NightFill.linear);
        RenderSettings.ambientProbe = probe;
        var camera = new GameObject("Main Camera").AddComponent<Camera>();
        camera.tag = "MainCamera";
        camera.transform.position = new Vector3(0,20,-28);
        camera.transform.LookAt(Vector3.zero);
        camera.clearFlags = RenderSettings.skybox ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
        camera.backgroundColor = RenderSettings.fogColor;
        var data = camera.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = true;
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        data.antialiasingQuality = AntialiasingQuality.High;
        camera.nearClipPlane = .07f;
        camera.farClipPlane = 350;
        camera.gameObject.AddComponent<AudioListener>();
        return camera;
    }

    private static void Tree(Transform parent, Vector3 position)
    {
        Part("Trunk",parent,position+Vector3.up*1.3f,new Vector3(.55f,2.6f,.55f),_wood);
        var crown = Part("Blocky leaves",parent,position+Vector3.up*3.4f,new Vector3(3.3f,2.5f,3.3f),_green);
        crown.transform.localRotation = Quaternion.Euler(0,35,0);
        Part("Top leaves",parent,position+Vector3.up*4.6f,new Vector3(2,1.8f,2),_green);
    }

    private static void Lamp(Transform parent, Vector3 position)
    {
        Part("Lamp post",parent,position+Vector3.up*3,new Vector3(.18f,6,.18f),_ink);
        Part("Lamp arm",parent,position+new Vector3(.65f,6,0),new Vector3(1.5f,.18f,.18f),_ink);
        Part("Lamp",parent,position+new Vector3(1.3f,5.9f,0),new Vector3(.8f,.25f,.55f),_yellow);
    }

    private static void Building(Transform parent, Vector3 position, Vector3 size, Material material)
    {
        Part("Building",parent,position+Vector3.up*size.y/2,size,material);
        Part("Roof trim",parent,position+Vector3.up*(size.y+.15f),new Vector3(size.x+.4f,.3f,size.z+.4f),_cream);
        for (var floor = 2f; floor < size.y-1; floor += 3)
            for (var x = -size.x/2+2; x < size.x/2-1; x += 3)
                for (var side = -1; side <= 1; side += 2)
                    Part("Window",parent,position+new Vector3(x,floor,side*(size.z/2+.02f)),new Vector3(1.3f,1.6f,.06f),_glass,false);
    }

    private static void ParkedCar(Transform parent, Vector3 position, float yaw, Material paint)
    {
        var root = new GameObject("Parked car").transform;
        root.SetParent(parent,false);
        root.localPosition = position;
        root.localRotation = Quaternion.Euler(0,yaw,0);
        Part("Body",root,Vector3.zero,new Vector3(1.85f,.65f,4),paint);
        Part("Cabin",root,new Vector3(0,.58f,-.2f),new Vector3(1.5f,.65f,1.9f),_glass);
        for(var side=-1;side<=1;side+=2) for(var axle=-1;axle<=1;axle+=2)
        {
            var wheel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            wheel.name = "Wheel";
            wheel.transform.SetParent(root,false);
            wheel.transform.localPosition = new Vector3(side*.95f,-.22f,axle*1.3f);
            wheel.transform.localScale = new Vector3(.72f,.14f,.72f);
            wheel.transform.localRotation = Quaternion.Euler(0,0,90);
            wheel.GetComponent<Renderer>().sharedMaterial = _ink;
            Object.DestroyImmediate(wheel.GetComponent<Collider>());
        }
    }

    private static Material Mat(string name, Color color)
    {
        var path = ArtPath + "/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material,path);
        }
        material.color = color;
        material.SetColor("_BaseColor",color);
        material.SetFloat("_Smoothness",.08f);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static GameObject Part(string name, Transform parent, Vector3 position, Vector3 scale, Material material, bool collider=true)
    {
        var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = name;
        part.transform.SetParent(parent,false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        part.GetComponent<Renderer>().sharedMaterial = material;
        if (!collider)
        {
            Object.DestroyImmediate(part.GetComponent<Collider>());
        }
        return part;
    }

    private static void Text(Transform parent,string value,Vector3 position,float size,Color color)
    {
        var text = new GameObject("Lettering").AddComponent<TextMesh>();
        text.transform.SetParent(parent,false);
        text.transform.localPosition = position;
        text.text = value;
        text.fontSize = 80;
        text.characterSize = size;
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.color = color;
    }
}

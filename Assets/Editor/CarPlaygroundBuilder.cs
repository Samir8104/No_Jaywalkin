using System.IO;
using NoJaywalking.Vehicles;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class CarPlaygroundBuilder
{
    public const string PrefabPath = "Assets/Prefabs/Vehicles/ArcadeCar.prefab";
    public const string ScenePath = "Assets/Scenes/CarPlayground.unity";
    private const string ArtPath = "Assets/Materials/Vehicles";

    [MenuItem("Tools/No Jaywalking/Create Car Playground")]
    public static void CreatePlayground()
    {
        Directory.CreateDirectory("Assets/Prefabs/Vehicles");
        Directory.CreateDirectory(ArtPath);
        AssetDatabase.Refresh();
        var paint = Material("Car Paint", new Color(0.04f, 0.55f, 0.75f), 0.35f);
        var glass = Material("Dark Glass", new Color(0.055f, 0.10f, 0.15f), 0.65f);
        var rubber = Material("Rubber", new Color(0.035f, 0.045f, 0.055f));
        var alloy = Material("Alloy", new Color(0.72f, 0.77f, 0.80f), 0.65f);
        var lights = Material("Headlights", new Color(1f, 0.91f, 0.66f));
        ConfigureHeadlightMaterial(lights);
        var red = Material("Tail Lights", new Color(0.85f, 0.06f, 0.035f));
        var road = Material("Asphalt", new Color(0.17f, 0.20f, 0.23f));
        var white = Material("Road Markings", new Color(0.87f, 0.88f, 0.79f));
        var orange = Material("Safety Orange", new Color(1f, 0.33f, 0.05f));
        var concrete = Material("Concrete", new Color(0.47f, 0.52f, 0.55f));
        var crate = Material("Crates", new Color(0.53f, 0.30f, 0.12f));

        var previousScene = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(scene);
            var carObject = new GameObject("Arcade Car");
            var body = carObject.AddComponent<Rigidbody>();
            body.mass = 1200;
            body.linearDamping = 0.03f;
            body.angularDamping = 0.5f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var chassis = carObject.AddComponent<BoxCollider>();
            chassis.center = new Vector3(0, 0.05f, 0);
            chassis.size = new Vector3(1.85f, 0.65f, 4.1f);
            var roofCollider = carObject.AddComponent<BoxCollider>();
            roofCollider.center = new Vector3(0, 0.55f, -0.15f);
            roofCollider.size = new Vector3(1.55f, 0.65f, 1.95f);
            var car = carObject.AddComponent<ArcadeCarController>();
            car.wheels = new ArcadeCarController.Wheel[4];
            var model = new GameObject("Placeholder Body").transform;
            model.SetParent(carObject.transform, false);
            Part("Body", model, new Vector3(0, 0.05f, 0), new Vector3(1.85f, 0.65f, 4.1f), paint);
            Part("Cabin", model, new Vector3(0, 0.56f, -0.15f), new Vector3(1.55f, 0.65f, 1.95f), glass);
            Part("Roof", model, new Vector3(0, 0.90f, -0.15f), new Vector3(1.62f, 0.10f, 2.04f), paint);
            Part("Front bumper", model, new Vector3(0, -0.05f, 2.07f), new Vector3(1.9f, 0.18f, 0.15f), rubber);
            Part("Rear bumper", model, new Vector3(0, -0.05f, -2.07f), new Vector3(1.9f, 0.18f, 0.15f), rubber);
            Part("Front grille", model, new Vector3(0, 0.12f, 2.063f), new Vector3(0.65f, 0.17f, 0.03f), rubber);
            for (var side = -1; side <= 1; side += 2)
            {
                Part("Headlight", model, new Vector3(side * 0.64f, 0.22f, 2.063f), new Vector3(0.42f, 0.18f, 0.04f), lights);
                Part("Tail light", model, new Vector3(side * 0.65f, 0.20f, -2.065f), new Vector3(0.39f, 0.2f, 0.04f), red);
                Part("Door pillar", model, new Vector3(side * 0.783f, 0.59f, -0.2f), new Vector3(0.035f, 0.59f, 0.12f), paint);
            }
            VehicleHeadlights.Configure(carObject.transform);
            var wheelNames = new[] { "Front Left", "Front Right", "Rear Left", "Rear Right" };
            for (var i = 0; i < 4; i++)
            {
                var side = i % 2 == 0 ? -1 : 1;
                var suspension = new GameObject(wheelNames[i] + " Suspension").transform;
                suspension.SetParent(carObject.transform, false);
                suspension.localPosition = new Vector3(side * 0.96f, -0.10f, i < 2 ? 1.32f : -1.32f);
                var wheel = suspension.gameObject.AddComponent<WheelCollider>();
                wheel.radius = 0.38f;
                wheel.mass = 25;
                wheel.suspensionDistance = 0.32f;
                wheel.suspensionSpring = new JointSpring { spring = 35000, damper = 4500, targetPosition = 0.5f };
                wheel.forceAppPointDistance = 0.15f;
                wheel.wheelDampingRate = 0.4f;
                wheel.forwardFriction = new WheelFrictionCurve
                { extremumSlip = 0.4f, extremumValue = 1, asymptoteSlip = 0.8f, asymptoteValue = 0.5f, stiffness = 1.4f };
                wheel.sidewaysFriction = new WheelFrictionCurve
                { extremumSlip = 0.2f, extremumValue = 1, asymptoteSlip = 0.5f, asymptoteValue = 0.75f, stiffness = 1.7f };
                var pivot = new GameObject(wheelNames[i] + " Visual").transform;
                pivot.SetParent(carObject.transform, false);
                pivot.localPosition = suspension.localPosition + Vector3.down * 0.16f;
                var tyre = Part("Tyre", pivot, Vector3.zero, new Vector3(0.76f, 0.15f, 0.76f), rubber, PrimitiveType.Cylinder);
                tyre.transform.localRotation = Quaternion.Euler(0, 0, 90);
                var rim = Part("Rim", pivot, new Vector3(side * 0.157f, 0, 0), new Vector3(0.49f, 0.018f, 0.49f), alloy, PrimitiveType.Cylinder);
                rim.transform.localRotation = Quaternion.Euler(0, 0, 90);
                // Contrasting spokes make the actual wheel rotation easy to see.
                for (var spoke = 0; spoke < 3; spoke++)
                {
                    var detail = Part("Spoke", pivot, new Vector3(side * 0.18f, 0, 0), new Vector3(0.015f, 0.055f, 0.46f), rubber);
                    detail.transform.localRotation = Quaternion.Euler(spoke * 60, 0, 0);
                }
                car.wheels[i] = new ArcadeCarController.Wheel { collider = wheel, visual = pivot };
            }

            PrefabUtility.SaveAsPrefabAsset(carObject, PrefabPath);
            Object.DestroyImmediate(carObject);
            carObject = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), scene);
            carObject.transform.position = new Vector3(0, 0.9f, -30);
            car = carObject.GetComponent<ArcadeCarController>();

            var ground = Solid("Driving pad", new Vector3(0, -0.5f, 40), new Vector3(140, 1, 180), road);
            var groundPhysics = new PhysicsMaterial("Driving pad grip") { dynamicFriction = 0.65f, staticFriction = 0.7f, bounciness = 0 };
            var physicsPath = ArtPath + "/Road.physicMaterial";
            var existingPhysics = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(physicsPath);
            if (existingPhysics)
            {
                Object.DestroyImmediate(groundPhysics);
            }
            else
            {
                AssetDatabase.CreateAsset(groundPhysics, physicsPath);
                existingPhysics = groundPhysics;
            }
            ground.GetComponent<Collider>().sharedMaterial = existingPhysics;
            for (var z = -40; z < 120; z += 10)
            {
                Part("Lane dash", null, new Vector3(-5, 0.006f, z), new Vector3(0.12f, 0.012f, 4), white);
                Part("Lane dash", null, new Vector3(5, 0.006f, z), new Vector3(0.12f, 0.012f, 4), white);
            }
            Solid("Back barrier", new Vector3(0, 0.5f, -50), new Vector3(140, 1, 0.5f), concrete);
            Solid("Front barrier", new Vector3(0, 0.5f, 130), new Vector3(140, 1, 0.5f), concrete);
            Solid("Left barrier", new Vector3(-70, 0.5f, 40), new Vector3(0.5f, 1, 180), concrete);
            Solid("Right barrier", new Vector3(70, 0.5f, 40), new Vector3(0.5f, 1, 180), concrete);
            CreateRamp(new Vector3(15, 0, 15), concrete);
            CreateRamp(new Vector3(15, 0, 55), concrete);
            for (var i = 0; i < 6; i++)
            {
                var bump = Solid("Suspension bump", new Vector3(-16, 0, i * 3 + 8), new Vector3(0.28f, 4, 0.28f), orange, PrimitiveType.Cylinder);
                bump.transform.rotation = Quaternion.Euler(0, 0, 90);
            }
            for (var i = 0; i < 8; i++)
            {
                var marker = Solid("Slalom marker", new Vector3(i % 2 == 0 ? -2 : 2, 0.5f, 5 + i * 10), new Vector3(0.65f, 0.5f, 0.65f), orange, PrimitiveType.Cylinder);
                marker.AddComponent<Rigidbody>().mass = 12;
            }
            for (var i = 0; i < 6; i++)
            {
                var box = Solid("Impact crate", new Vector3(26 + (i % 3) * 1.4f, 0.6f, 35 + (i / 3) * 1.4f), Vector3.one * 1.2f, crate);
                var rb = box.AddComponent<Rigidbody>();
                rb.mass = 35;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
            }
            Label("SUSPENSION", new Vector3(-16, 0.02f, -3), orange);
            Label("SLALOM", new Vector3(0, 0.02f, -3), white);
            Label("JUMPS", new Vector3(15, 0.02f, -3), orange);
            Label("IMPACTS", new Vector3(28, 0.02f, 28), orange);

            var lightObject = new GameObject("Sun");
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 2.2f;
            light.shadows = LightShadows.Soft;
            lightObject.transform.rotation = Quaternion.Euler(48, -35, 0);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.50f, 0.56f, 0.65f);
            var cameraObject = new GameObject("Car Camera");
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.40f, 0.61f, 0.78f);
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 350;
            cameraObject.transform.position = carObject.transform.position + new Vector3(0, 2.8f, -7);
            cameraObject.transform.LookAt(carObject.transform.position + Vector3.up * 0.8f);
            cameraObject.AddComponent<AudioListener>();
            cameraObject.AddComponent<CarFollowCameraController>().target = car;
            var driver = new GameObject("Playground Controls").AddComponent<CarPlaygroundController>();
            driver.car = car;
            GameCanvasBuilder.AddPlayground(scene, driver);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("CAR_PLAYGROUND_CREATED: " + ScenePath + " and " + PrefabPath);
        }
        finally
        {
            SceneManager.SetActiveScene(previousScene);
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    [MenuItem("Tools/No Jaywalking/Build Car Playground")]
    public static void BuildPlayground()
    {
        if (!File.Exists(ScenePath))
        {
            CreatePlayground();
        }
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = "Builds/CarPlayground/Car Playground.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.Development
        });
        if (report.summary.result != BuildResult.Succeeded)
        {
            throw new System.Exception("Car playground build failed: " + report.summary.result);
        }
        Debug.Log("CAR_PLAYGROUND_BUILD_PASS");
    }

    [MenuItem("Tools/No Jaywalking/Add Car Headlights")]
    public static void UpdateHeadlights()
    {
        var car = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            VehicleHeadlights.Configure(car.transform);
            PrefabUtility.SaveAsPrefabAsset(car,PrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(car); }
        ConfigureHeadlightMaterial(AssetDatabase.LoadAssetAtPath<Material>(ArtPath + "/Headlights.mat"));
        AssetDatabase.SaveAssets();
    }

    private static void ConfigureHeadlightMaterial(Material material)
    {
        if (!material)
        {
            throw new FileNotFoundException("Headlight lens material is missing.");
        }
        material.EnableKeyword("_EMISSION");
        material.SetColor("_EmissionColor",new Color(1,.92f,.78f)*2);
        EditorUtility.SetDirty(material);
    }

    private static Material Material(string name, Color color, float smoothness = 0.12f)
    {
        var path = ArtPath + "/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static GameObject Part(string name, Transform parent, Vector3 position, Vector3 scale,
        Material material, PrimitiveType primitive = PrimitiveType.Cube)
    {
        var part = GameObject.CreatePrimitive(primitive);
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        part.GetComponent<Renderer>().sharedMaterial = material;
        Object.DestroyImmediate(part.GetComponent<Collider>());
        return part;
    }

    private static GameObject Solid(string name, Vector3 position, Vector3 scale, Material material,
        PrimitiveType primitive = PrimitiveType.Cube)
    {
        var part = GameObject.CreatePrimitive(primitive);
        part.name = name;
        part.transform.position = position;
        part.transform.localScale = scale;
        part.GetComponent<Renderer>().sharedMaterial = material;
        return part;
    }

    private static void CreateRamp(Vector3 position, Material material)
    {
        var path = ArtPath + "/Ramp.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (!mesh)
        {
            mesh = new Mesh { name = "Ramp" };
            mesh.vertices = new[] { new Vector3(-3, 0, -4), new Vector3(3, 0, -4), new Vector3(-3, 0, 4),
                new Vector3(3, 0, 4), new Vector3(-3, 1.6f, 4), new Vector3(3, 1.6f, 4) };
            mesh.triangles = new[] { 0, 4, 1, 1, 4, 5, 0, 2, 4, 1, 5, 3, 2, 3, 5, 2, 5, 4, 0, 1, 2, 1, 3, 2 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
        }
        var ramp = new GameObject("Jump ramp");
        ramp.transform.position = position;
        ramp.AddComponent<MeshFilter>().sharedMesh = mesh;
        ramp.AddComponent<MeshRenderer>().sharedMaterial = material;
        ramp.AddComponent<MeshCollider>().sharedMesh = mesh;
    }

    private static void Label(string text, Vector3 position, Material material)
    {
        var label = new GameObject(text + " label");
        label.transform.position = position;
        label.transform.rotation = Quaternion.Euler(90, 0, 0);
        var mesh = label.AddComponent<TextMesh>();
        mesh.text = text;
        mesh.anchor = TextAnchor.MiddleCenter;
        mesh.alignment = TextAlignment.Center;
        mesh.fontSize = 80;
        mesh.characterSize = 0.1f;
        mesh.color = material.GetColor("_BaseColor");
    }
}

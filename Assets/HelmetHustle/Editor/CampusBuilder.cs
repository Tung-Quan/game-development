using System;
using System.IO;
using System.Linq;
using Blocks.Gameplay.Core;
using HelmetHustle.Domain;
using TMPro;
using Unity.AI.Navigation;
using Unity.Cinemachine;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace HelmetHustle.Editor
{
    public static class CampusBuilder
    {
        public const string ScenePath = "Assets/HelmetHustle/Scenes/CampusLevel1.unity";
        const string Root = "Assets/HelmetHustle";
        static Transform environment;
        static Material asphalt, concrete, green, lime, orange, blue, metal;
        static TMP_FontAsset font;

        [MenuItem("Helmet Hustle/Create MVP Campus (once)")]
        public static void Create()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play Mode first.");
            if (File.Exists(ScenePath)) throw new InvalidOperationException("Campus already exists; open it instead. Generator does not overwrite authored scenes.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Save your current scene changes before generating the campus.");
            foreach (var folder in new[] { "Scenes", "Prefabs", "Settings", "Materials" }) Directory.CreateDirectory(Root + "/" + folder);
            AssetDatabase.Refresh();
            asphalt = Mat("Asphalt", new Color(.13f, .19f, .18f)); concrete = Mat("Concrete", new Color(.55f, .61f, .56f));
            green = Mat("CampusGreen", new Color(.16f, .38f, .29f)); lime = Mat("ObjectiveLime", new Color(.78f, .94f, .37f));
            orange = Mat("RestrictedOrange", new Color(.95f, .45f, .16f)); blue = Mat("RaincoatBlue", new Color(.23f, .62f, .79f)); metal = Mat("Metal", new Color(.55f, .64f, .65f));
            var fontPath = AssetDatabase.FindAssets("t:TMP_FontAsset").Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault();
            if (fontPath != null) font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(fontPath);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener), typeof(CinemachineBrain));
            camera.tag = "MainCamera"; camera.transform.position = new Vector3(-22, 24, -24); camera.transform.LookAt(Vector3.zero);
            camera.GetComponent<Camera>().nearClipPlane = .05f; camera.GetComponent<Camera>().farClipPlane = 150;
            camera.GetComponent<Camera>().backgroundColor = new Color(.23f, .36f, .36f);
            var sunlight = new GameObject("Campus Sun", typeof(Light)); sunlight.transform.rotation = Quaternion.Euler(48, -35, 0);
            var sun = sunlight.GetComponent<Light>(); sun.type = LightType.Directional; sun.shadows = LightShadows.Soft; sun.intensity = 1.8f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(.6f, .66f, .62f);
            var director = new GameObject("Core Director", typeof(CinemachineImpulseSource), typeof(CoreDirector));
            var audioData = new SerializedObject(director.GetComponent<CoreDirector>());
            audioData.FindProperty("soundGameObjectPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Core/Prefabs/SoundGameObject.prefab");
            audioData.FindProperty("unityAudioMixer").objectReferenceValue = AssetDatabase.LoadAssetAtPath<UnityEngine.Audio.AudioMixer>("Assets/Core/Audio/Mixers/DefaultMixer.mixer");
            audioData.ApplyModifiedPropertiesWithoutUndo();
            environment = new GameObject("Campus Geometry").transform;
            Box("Parking asphalt", new Vector3(0, -.25f, 0), new Vector3(40, .5f, 40), asphalt);
            Box("North boundary", new Vector3(0, 1.5f, 20), new Vector3(40, 3, .5f), green);
            Box("South boundary", new Vector3(0, 1.5f, -20), new Vector3(40, 3, .5f), green);
            Box("West boundary", new Vector3(-20, 1.5f, 0), new Vector3(.5f, 3, 40), green);
            Box("East boundary", new Vector3(20, 1.5f, 0), new Vector3(.5f, 3, 40), green);
            Box("Arrival pavement", new Vector3(-10, .025f, -13), new Vector3(16, .05f, 8), concrete);
            WorldText("HELMET HUSTLE", new Vector3(-12, 3.7f, 18.9f), 1.2f, lime.color);
            WorldText("BK CAMPUS / PARKING 01", new Vector3(-12, 2.6f, 18.9f), .5f, Color.white);
            for (int row = 0; row < 2; row++)
                for (int col = 0; col < 5; col++) Bike(new Vector3(-14 + col * 3, 0, -3 + row * 7), (col + row) % 2 == 0 ? green : blue);
            for (int i = 0; i < 6; i++) Box("Parking stripe", new Vector3(-15.5f + i * 3, .012f, 1), new Vector3(.08f, .02f, 13), concrete);
            Box("Sight blocker", new Vector3(0, 1.3f, 1), new Vector3(1, 2.6f, 8), concrete);
            Box("Guard booth", new Vector3(-15, 1.2f, 9), new Vector3(5, 2.4f, 3), green);
            Box("Storage rear", new Vector3(11.5f, 1.5f, 14), new Vector3(8, 3, .4f), green);
            Box("Storage left", new Vector3(7.5f, 1.5f, 11), new Vector3(.4f, 3, 6), green);
            Box("Storage right", new Vector3(15.5f, 1.5f, 11), new Vector3(.4f, 3, 6), green);
            Box("Restricted zone marking", new Vector3(11, .018f, 6), new Vector3(10, .025f, 5), orange);
            WorldText("STAFF ONLY", new Vector3(11.5f, 3.4f, 13.6f), .65f, orange.color);
            var door = Box("Locker shutter", new Vector3(11.5f, 1.5f, 8), new Vector3(7.5f, 3, .25f), metal);
            door.AddComponent<LockerDoor>(); door.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            var doorObstacle = door.AddComponent<NavMeshObstacle>(); doorObstacle.shape = NavMeshObstacleShape.Box; doorObstacle.carving = true;
            Station(10, InteractionKind.Item, "Take helmet", new Vector3(-10, 0, -1), ItemKind.Helmet, lime);
            Station(11, InteractionKind.Item, "Take helmet", new Vector3(-5, 0, 6), ItemKind.Helmet, lime);
            Station(12, InteractionKind.Item, "Take raincoat", new Vector3(10, 0, 11), ItemKind.Raincoat, blue, true);
            Station(13, InteractionKind.Item, "Take raincoat", new Vector3(13, 0, 11), ItemKind.Raincoat, blue, true);
            Station(14, InteractionKind.Item, "Take mirror", new Vector3(5, 0, 10), ItemKind.Mirror, metal);
            Station(15, InteractionKind.Item, "Take mirror", new Vector3(7, 0, -6), ItemKind.Mirror, metal);
            Station(100, InteractionKind.Ticket, "Read parking ticket", new Vector3(-8, 0, -10), ItemKind.Helmet, concrete);
            Station(101, InteractionKind.Attendant, "Ask attendant about the hook", new Vector3(-13, 0, -7), ItemKind.Helmet, green);
            Station(102, InteractionKind.Sign, "Read locker sign", new Vector3(5, 0, 4), ItemKind.Helmet, concrete);
            Station(103, InteractionKind.Locker, "Enter locker code", new Vector3(9, 0, 6.8f), ItemKind.Helmet, orange);
            var config = ScriptableObject.CreateInstance<HustleConfig>(); AssetDatabase.CreateAsset(config, Root + "/Settings/MvpRoundConfig.asset");
            var prefab = MakePlayer();
            var network = new GameObject("Helmet Hustle Network", typeof(UnityTransport), typeof(NetworkManager));
            var manager = network.GetComponent<NetworkManager>();
            manager.NetworkConfig.NetworkTransport = network.GetComponent<UnityTransport>();
            manager.NetworkConfig.PlayerPrefab = prefab; manager.NetworkConfig.EnableSceneManagement = true;
            manager.NetworkConfig.ConnectionApproval = true; manager.NetworkConfig.TickRate = 30;
            var prefabList = ScriptableObject.CreateInstance<NetworkPrefabsList>();
            prefabList.Add(new NetworkPrefab { Prefab = prefab });
            AssetDatabase.CreateAsset(prefabList, Root + "/Settings/HustleNetworkPrefabs.asset");
            manager.NetworkConfig.Prefabs.NetworkPrefabsLists.Clear();
            manager.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(prefabList);
            network.AddComponent<HustleConnection>();
            var match = new GameObject("Authoritative Match", typeof(NetworkObject), typeof(HustleMatch)).GetComponent<HustleMatch>(); match.config = config;
            var navigation = environment.gameObject.AddComponent<NavMeshSurface>(); navigation.collectObjects = CollectObjects.Children;
            navigation.useGeometry = NavMeshCollectGeometry.PhysicsColliders; navigation.BuildNavMesh();
            if (navigation.navMeshData == null) throw new InvalidOperationException("Campus NavMesh bake failed.");
            AssetDatabase.CreateAsset(navigation.navMeshData, Root + "/Settings/CampusNavMesh.asset");
            var patrol = new GameObject("Guard Patrol Points").transform;
            var route = new[] { new Vector3(4, 0, 0), new Vector3(16, 0, 2), new Vector3(17, 0, 16), new Vector3(4, 0, 16) };
            var waypoints = route.Select((p, i) => { var t = new GameObject("Waypoint " + i).transform; t.SetParent(patrol); t.position = p; return t; }).ToArray();
            var guard = new GameObject("Campus Guard", typeof(NetworkObject), typeof(NetworkTransform), typeof(NavMeshAgent), typeof(CampusGuard));
            guard.transform.position = route[0]; guard.GetComponent<CampusGuard>().patrolPoints = waypoints;
            var agent = guard.GetComponent<NavMeshAgent>(); agent.enabled = false; agent.radius = .35f; agent.height = 1.8f; agent.angularSpeed = 240; agent.acceleration = 14;
            var guardBody = GameObject.CreatePrimitive(PrimitiveType.Capsule); guardBody.name = "Guard Visual"; guardBody.transform.SetParent(guard.transform, false); guardBody.transform.localPosition = Vector3.up;
            guardBody.GetComponent<Renderer>().sharedMaterial = orange;
            WorldText("GUARD", guard.transform.position + Vector3.up * 2.4f, .32f, orange.color, guard.transform);
            var weather = new GameObject("Synchronized Weather", typeof(CampusWeather), typeof(AudioSource)).GetComponent<CampusWeather>();
            weather.sun = sun; weather.ambience = weather.GetComponent<AudioSource>(); weather.ambience.playOnAwake = false;
            var rain = new GameObject("Rain", typeof(ParticleSystem)); rain.transform.SetParent(weather.transform); rain.transform.position = new Vector3(0, 18, 0);
            var particles = rain.GetComponent<ParticleSystem>(); particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main; main.loop = true; main.playOnAwake = false; main.startLifetime = 1.8f; main.startSpeed = 18; main.startSize = .035f; main.startColor = new Color(.7f, .84f, .91f, .6f); main.maxParticles = 1800; main.simulationSpace = ParticleSystemSimulationSpace.World;
            rain.transform.rotation = Quaternion.Euler(90, 0, 0); var shape = particles.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(38, 38, 1);
            var emission = particles.emission; emission.rateOverTime = 650;
            var particleMaterial = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); particleMaterial.SetColor("_BaseColor", new Color(.7f, .84f, .91f, .6f));
            AssetDatabase.CreateAsset(particleMaterial, Root + "/Materials/Rain.mat"); particles.GetComponent<ParticleSystemRenderer>().sharedMaterial = particleMaterial;
            weather.rain = particles;
            var ui = new GameObject("Helmet Hustle UI", typeof(UIDocument));
            var panel = ScriptableObject.CreateInstance<PanelSettings>(); panel.scaleMode = PanelScaleMode.ScaleWithScreenSize; panel.referenceResolution = new Vector2Int(1440, 900);
            panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>("Assets/Blocks/Common/BlocksRuntimeTheme.tss");
            AssetDatabase.CreateAsset(panel, Root + "/Settings/HustlePanelSettings.asset");
            ui.GetComponent<UIDocument>().panelSettings = panel; ui.GetComponent<UIDocument>().visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Root + "/UI/Hustle.uxml");
            ui.AddComponent<HustleUI>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            var previous = EditorBuildSettings.scenes.Where(s => s.path != ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) }.Concat(previous).ToArray();
            PlayerSettings.runInBackground = true;
            AssetDatabase.SaveAssets();
            Debug.Log("Helmet Hustle campus created. Open CampusLevel1 and press Play > Solo Practice.");
        }
        static GameObject MakePlayer()
        {
            var fps = new GameObject("Hustle First Person", typeof(CinemachineCamera), typeof(CinemachineHardLockToTarget), typeof(CinemachineRotateWithFollowTarget), typeof(CoreCameraMode));
            var mode = fps.GetComponent<CoreCameraMode>(); var modeData = new SerializedObject(mode);
            modeData.FindProperty("modeName").stringValue = "FirstPerson";
            modeData.FindProperty("playerRotationMode").enumValueIndex = (int)CoreMovement.CouplingMode.Coupled; modeData.ApplyModifiedPropertiesWithoutUndo();
            fps.GetComponent<CinemachineCamera>().Lens.FieldOfView = 75;
            var cameraPrefab = PrefabUtility.SaveAsPrefabAsset(fps, Root + "/Prefabs/HustleFirstPerson.prefab"); UnityEngine.Object.DestroyImmediate(fps);
            var player = PrefabUtility.LoadPrefabContents("Assets/Core/Prefabs/[BB] CorePlayer.prefab");
            try
            {
                player.name = "HustlePlayer";
                foreach (var t in player.GetComponentsInChildren<Transform>(true))
                    if (PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject))
                        PrefabUtility.UnpackPrefabInstance(t.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                foreach (var component in player.GetComponents<CoreHUD>()) UnityEngine.Object.DestroyImmediate(component);
                foreach (var component in player.GetComponentsInChildren<UIDocument>(true)) UnityEngine.Object.DestroyImmediate(component);
                foreach (var component in player.GetComponents<InteractionAddon>()) UnityEngine.Object.DestroyImmediate(component);
                foreach (var component in player.GetComponents<JumpAbility>()) UnityEngine.Object.DestroyImmediate(component);
                foreach (var component in player.GetComponents<DoubleJumpAddon>()) UnityEngine.Object.DestroyImmediate(component);
                player.AddComponent<HustlePlayer>();
                ConfigurePlayerPalette(player);
                var controller = player.GetComponent<CharacterController>(); controller.height = 1.8f; controller.center = new Vector3(0, .9f, 0);
                var cameraData = new SerializedObject(player.GetComponent<CoreCameraController>());
                var modes = cameraData.FindProperty("cameraModePrefabs"); modes.arraySize = 1; modes.GetArrayElementAtIndex(0).objectReferenceValue = cameraPrefab.GetComponent<CoreCameraMode>();
                cameraData.FindProperty("initialModeName").stringValue = "FirstPerson";
                cameraData.FindProperty("defaultLookSensitivity").floatValue = .08f; cameraData.ApplyModifiedPropertiesWithoutUndo();
                var eye = player.transform.Find("PlayerCameraRoot"); if (eye != null) eye.localPosition = new Vector3(0, 1.55f, 0);
                return PrefabUtility.SaveAsPrefabAsset(player, Root + "/Prefabs/HustlePlayer.prefab");
            }
            finally { PrefabUtility.UnloadPrefabContents(player); }
        }
        static Material Mat(string name, Color color)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Simple Lit")); material.name = name; material.color = color;
            material.SetFloat("_Smoothness", .2f); AssetDatabase.CreateAsset(material, Root + "/Materials/" + name + ".mat"); return material;
        }
        static GameObject Box(string name, Vector3 position, Vector3 scale, Material material)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube); box.name = name; box.transform.SetParent(environment); box.transform.position = position; box.transform.localScale = scale;
            box.GetComponent<Renderer>().sharedMaterial = material; return box;
        }
        static void Bike(Vector3 position, Material material)
        {
            Box("Parked scooter", position + Vector3.up * .6f, new Vector3(.8f, .6f, 1.7f), material);
            Box("Scooter seat", position + Vector3.up * .98f, new Vector3(.7f, .18f, 1.1f), asphalt);
            for (int i = -1; i <= 1; i += 2)
            {
                var wheel = GameObject.CreatePrimitive(PrimitiveType.Cylinder); wheel.name = "Scooter wheel"; wheel.transform.SetParent(environment);
                wheel.transform.position = position + new Vector3(0, .3f, i * .6f); wheel.transform.rotation = Quaternion.Euler(0, 0, 90); wheel.transform.localScale = new Vector3(.6f, .12f, .6f); wheel.GetComponent<Renderer>().sharedMaterial = asphalt;
            }
        }
        static void ConfigurePlayerPalette(GameObject player)
        {
            foreach (var renderer in player.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.GetComponent<TMP_Text>() != null) continue;
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++) materials[i] = green;
                renderer.sharedMaterials = materials;
            }
            var visuals = player.GetComponent<VisualsAddon>();
            if (visuals == null) return;
            var data = new SerializedObject(visuals); var sets = data.FindProperty("materialSets");
            var palette = new[] { green, blue, orange, lime }; sets.arraySize = palette.Length;
            for (int i = 0; i < palette.Length; i++)
            {
                var set = sets.GetArrayElementAtIndex(i); set.FindPropertyRelative("name").stringValue = "Campus " + (i + 1);
                foreach (var part in new[] { "body", "arms", "legs" }) set.FindPropertyRelative(part).objectReferenceValue = palette[i];
            }
            data.ApplyModifiedPropertiesWithoutUndo();
        }
        static void Station(int id, InteractionKind kind, string label, Vector3 position, ItemKind item, Material material, bool locked = false)
        {
            var root = new GameObject(label); root.transform.position = position;
            var station = root.AddComponent<CampusInteractable>(); station.id = id; station.interaction = kind; station.label = label; station.itemKind = item; station.needsLocker = locked;
            var visual = new GameObject("Interactable Visual"); visual.transform.SetParent(root.transform, false); station.visual = visual;
            var shape = GameObject.CreatePrimitive(kind == InteractionKind.Item && item == ItemKind.Helmet ? PrimitiveType.Sphere : kind == InteractionKind.Attendant ? PrimitiveType.Capsule : PrimitiveType.Cube);
            shape.name = "Interaction Collider"; shape.transform.SetParent(visual.transform, false); shape.transform.localPosition = Vector3.up;
            shape.transform.localScale = kind == InteractionKind.Attendant ? new Vector3(.7f, .9f, .7f) : kind == InteractionKind.Item && item == ItemKind.Mirror ? new Vector3(.8f, .45f, .12f) : new Vector3(.65f, .65f, .65f);
            shape.GetComponent<Renderer>().sharedMaterial = material;
            WorldText(kind == InteractionKind.Item ? item.ToString().ToUpperInvariant() : kind.ToString().ToUpperInvariant(), position + Vector3.up * 1.9f, .25f, Color.white, visual.transform);
        }
        static void WorldText(string text, Vector3 position, float size, Color color, Transform parent = null)
        {
            var go = new GameObject(text, typeof(TextMeshPro)); go.transform.SetParent(parent != null ? parent : environment); go.transform.position = position;
            var mesh = go.GetComponent<TextMeshPro>(); if (font != null) mesh.font = font;
            mesh.text = text; mesh.fontSize = size * 10; mesh.alignment = TextAlignmentOptions.Center; mesh.color = color;
            mesh.rectTransform.sizeDelta = new Vector2(20, 3);
        }
        [MenuItem("Helmet Hustle/Build Windows MVP")]
        public static void BuildWindows()
        {
            if (EditorApplication.isCompiling || BuildPipeline.isBuildingPlayer) throw new InvalidOperationException("Wait for current compilation/build to finish.");
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { UnityEngine.Rendering.GraphicsDeviceType.Direct3D11 });
            Directory.CreateDirectory("Builds/Windows");
            // Pipeline's preprocessor also reads this flag for custom scripted builds.
            var previousDevelopment = EditorUserBuildSettings.development;
            UnityEditor.Build.Reporting.BuildReport report;
            try
            {
                EditorUserBuildSettings.development = true;
                report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { ScenePath }, locationPathName = "Builds/Windows/HelmetHustle.exe", target = BuildTarget.StandaloneWindows64, options = BuildOptions.Development });
            }
            finally { EditorUserBuildSettings.development = previousDevelopment; }
            Directory.CreateDirectory("Docs/MVP");
            File.WriteAllText("Docs/MVP/build-result.txt", report.summary.result + "\nErrors: " + report.summary.totalErrors + "\nWarnings: " + report.summary.totalWarnings);
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) throw new InvalidOperationException("Windows build failed. See build-result.txt and Editor log.");
        }
    }
}

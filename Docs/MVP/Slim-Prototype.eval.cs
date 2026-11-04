// Run through Unity CLI eval_file after the current build has stopped.
if (UnityEditor.BuildPipeline.isBuildingPlayer || UnityEditor.EditorApplication.isPlaying)
    throw new System.InvalidOperationException("Stop the current build/Play Mode before changing MVP assets.");
var rootPath = "Assets/HelmetHustle";
var shader = UnityEngine.Shader.Find("Universal Render Pipeline/Simple Lit");
if (shader == null) throw new System.InvalidOperationException("URP Simple Lit not found.");
foreach (var guid in UnityEditor.AssetDatabase.FindAssets("t:Material", new[] { rootPath + "/Materials" }))
{
    var path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
    if (path.EndsWith("/Rain.mat")) continue;
    var material = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>(path);
    var color = material.color; material.shader = shader; material.color = color;
    UnityEditor.EditorUtility.SetDirty(material);
}
var palette = new[] {
    UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>(rootPath + "/Materials/CampusGreen.mat"),
    UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>(rootPath + "/Materials/RaincoatBlue.mat"),
    UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>(rootPath + "/Materials/RestrictedOrange.mat"),
    UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>(rootPath + "/Materials/ObjectiveLime.mat")
};
var playerPath = rootPath + "/Prefabs/HustlePlayer.prefab";
var player = UnityEditor.PrefabUtility.LoadPrefabContents(playerPath);
try
{
    foreach (var t in player.GetComponentsInChildren<UnityEngine.Transform>(true))
        if (UnityEditor.PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject))
            UnityEditor.PrefabUtility.UnpackPrefabInstance(t.gameObject, UnityEditor.PrefabUnpackMode.Completely, UnityEditor.InteractionMode.AutomatedAction);
    foreach (var renderer in player.GetComponentsInChildren<UnityEngine.Renderer>(true))
    {
        if (renderer.GetComponent<TMPro.TMP_Text>() != null) continue;
        var materials = renderer.sharedMaterials;
        for (int i = 0; i < materials.Length; i++) materials[i] = palette[0];
        renderer.sharedMaterials = materials;
    }
    var visuals = player.GetComponent<Blocks.Gameplay.Core.VisualsAddon>();
    if (visuals != null)
    {
        var data = new UnityEditor.SerializedObject(visuals); var sets = data.FindProperty("materialSets");
        sets.arraySize = 4;
        for (int i = 0; i < 4; i++)
        {
            var set = sets.GetArrayElementAtIndex(i); set.FindPropertyRelative("name").stringValue = "Campus " + (i + 1);
            foreach (var part in new[] { "body", "arms", "legs" }) set.FindPropertyRelative(part).objectReferenceValue = palette[i];
        }
        data.ApplyModifiedPropertiesWithoutUndo();
    }
    UnityEditor.PrefabUtility.SaveAsPrefabAsset(player, playerPath);
}
finally { UnityEditor.PrefabUtility.UnloadPrefabContents(player); }
var listPath = rootPath + "/Settings/HustleNetworkPrefabs.asset";
var list = UnityEditor.AssetDatabase.LoadAssetAtPath<Unity.Netcode.NetworkPrefabsList>(listPath);
if (list == null)
{
    list = UnityEngine.ScriptableObject.CreateInstance<Unity.Netcode.NetworkPrefabsList>();
    list.Add(new Unity.Netcode.NetworkPrefab { Prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(playerPath) });
    UnityEditor.AssetDatabase.CreateAsset(list, listPath);
}
var manager = UnityEngine.Object.FindAnyObjectByType<Unity.Netcode.NetworkManager>();
manager.NetworkConfig.PlayerPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(playerPath);
manager.NetworkConfig.Prefabs.NetworkPrefabsLists.Clear(); manager.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(list);
UnityEditor.EditorUtility.SetDirty(manager);
UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
UnityEditor.SceneManagement.EditorSceneManager.SaveScene(manager.gameObject.scene);
UnityEditor.PlayerSettings.SetUseDefaultGraphicsAPIs(UnityEditor.BuildTarget.StandaloneWindows64, false);
UnityEditor.PlayerSettings.SetGraphicsAPIs(UnityEditor.BuildTarget.StandaloneWindows64, new[] { UnityEngine.Rendering.GraphicsDeviceType.Direct3D11 });
UnityEditor.AssetDatabase.SaveAssets();
return "MVP uses its own network prefab list, Simple Lit palette and D3D11 Windows target.";

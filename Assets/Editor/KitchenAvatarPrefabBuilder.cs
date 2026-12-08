using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Builds the initial network prefab after the four GLBs finish importing.</summary>
[InitializeOnLoad]
public static class KitchenAvatarPrefabBuilder
{
    const string PrefabPath = "Assets/Resources/NetworkKitchenPlayer.prefab";
    // Kitchen rig: CharacterController height 0.77 times world Y scale 1.7070756.
    const float BodyHeight = 1.3144482f;
    static readonly string[] Models =
    {
        "takodachi_mori_calliope", "takodachi_amelia_waston",
        "takodachi_gawr_gura", "takodachi_takanashi_kiara"
    };
    static double s_NextCheck;

    static KitchenAvatarPrefabBuilder()
    {
        EditorApplication.update += BuildWhenImported;
    }

    static void BuildWhenImported()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
            EditorApplication.isUpdating || EditorApplication.timeSinceStartup < s_NextCheck)
            return;
        s_NextCheck = EditorApplication.timeSinceStartup + 1;
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null)
        {
            EditorApplication.update -= BuildWhenImported;
            return;
        }

        var models = new GameObject[Models.Length];
        for (int i = 0; i < models.Length; i++)
        {
            models[i] = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/PlayerBodies/" + Models[i] + ".glb");
            if (models[i] == null)
                return;
        }

        EditorApplication.update -= BuildWhenImported;
        Build(models);
    }

    internal static void EnsurePrefabForBuild()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null)
            return;
        var models = new GameObject[Models.Length];
        for (int i = 0; i < models.Length; i++)
        {
            string path = "Assets/Models/PlayerBodies/" + Models[i] + ".glb";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            models[i] = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (models[i] == null)
                throw new BuildFailedException("Could not import avatar: " + path);
        }
        Build(models);
    }

    [MenuItem("Tools/Multiplayer/Create Missing Player Prefab")]
    public static void Generate() => EnsurePrefabForBuild();

    static void Build(GameObject[] models)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources"))
            AssetDatabase.CreateFolder("Assets", "Resources");
        var preview = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = new GameObject("NetworkKitchenPlayer");
            SceneManager.MoveGameObjectToScene(root, preview);
            root.AddComponent<NetworkObject>();
            var player = root.AddComponent<NetworkKitchenPlayer>();
            var serialized = new SerializedObject(player);
            var bodies = serialized.FindProperty("m_Bodies");
            bodies.arraySize = models.Length;
            for (int i = 0; i < models.Length; i++)
            {
                var body = new GameObject("Body - " + Models[i].Replace("takodachi_", ""));
                SceneManager.MoveGameObjectToScene(body, preview);
                body.transform.SetParent(root.transform, false);
                var model = (GameObject)PrefabUtility.InstantiatePrefab(models[i], preview);
                model.name = "Imported Visual";
                model.transform.SetParent(body.transform, false);
                var renderers = body.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0)
                    throw new System.InvalidOperationException("Avatar has no renderers: " + Models[i]);
                Bounds bounds = renderers[0].bounds;
                foreach (var renderer in renderers)
                    bounds.Encapsulate(renderer.bounds);
                float scale = BodyHeight / Mathf.Max(0.001f, bounds.size.y);
                model.transform.localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                body.transform.localScale = Vector3.one * scale;
                bodies.GetArrayElementAtIndex(i).objectReferenceValue = body;
                body.SetActive(false);
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            if (prefab == null)
                throw new System.InvalidOperationException("Could not save the network player prefab.");
            // Saving generates a stable prefab ID; resave after NetworkObject validates it.
            EditorUtility.SetDirty(prefab.GetComponent<NetworkObject>());
            AssetDatabase.SaveAssets();
            Debug.Log("Kitchen avatars ready: " + PrefabPath);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(preview);
        }
    }
}

public sealed class KitchenAvatarBuildCheck : IPreprocessBuildWithReport
{
    public int callbackOrder => 0;
    public void OnPreprocessBuild(BuildReport report) => KitchenAvatarPrefabBuilder.EnsurePrefabForBuild();
}

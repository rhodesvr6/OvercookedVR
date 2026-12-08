using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>Uses the start menu when opening the project and entering Play mode.</summary>
[InitializeOnLoad]
public static class KitchenStartupScene
{
    const string ScenePath = "Assets/Scenes/StartScene.unity";
    const string OpenedKey = "OvercookedVR.StartScene.Opened";

    static KitchenStartupScene()
    {
        EditorApplication.delayCall += Configure;
    }

    static void Configure()
    {
        var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
        if (scene == null || EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        EditorSceneManager.playModeStartScene = scene;
        if (SessionState.GetBool(OpenedKey, false))
            return;
        SessionState.SetBool(OpenedKey, true);

        // Preserve unsaved work; only switch scenes once per Editor session.
        for (int i = 0; i < EditorSceneManager.sceneCount; i++)
            if (EditorSceneManager.GetSceneAt(i).isDirty)
                return;
        if (EditorSceneManager.GetActiveScene().path != ScenePath)
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
    }
}

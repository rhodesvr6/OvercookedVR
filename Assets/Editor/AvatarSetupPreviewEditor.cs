using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(AvatarSetupPreview))]
public sealed class AvatarSetupPreviewEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        EditorGUILayout.HelpBox("Move and turn each display anchor to set the multiplayer spawn position and facing direction. The XR rig keeps the kitchen floor height. Adjust the Body child to tune the avatar model. Cyan spheres mark the preview headset position.", MessageType.Info);
        using (new EditorGUI.DisabledScope(Application.isPlaying))
            if (GUILayout.Button("Save offsets to player prefab"))
                SaveOffsets((AvatarSetupPreview)target);
    }

    static void SaveOffsets(AvatarSetupPreview preview)
    {
        string path = AssetDatabase.GetAssetPath(preview.PlayerPrefab);
        if (string.IsNullOrEmpty(path))
        {
            Debug.LogError("Assign the NetworkKitchenPlayer prefab first.", preview);
            return;
        }
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var player = root.GetComponent<NetworkKitchenPlayer>();
            if (player == null)
                throw new System.InvalidOperationException("The target prefab has no NetworkKitchenPlayer.");
            var serialized = new SerializedObject(player);
            var bodies = serialized.FindProperty("m_Bodies");
            if (preview.BodyModels == null || bodies.arraySize != preview.BodyModels.Length)
                throw new System.InvalidOperationException("The preview body count must match the player prefab.");
            for (int i = 0; i < bodies.arraySize; i++)
                if (preview.BodyModels[i] == null || bodies.GetArrayElementAtIndex(i).objectReferenceValue == null)
                    throw new System.InvalidOperationException("A body reference is missing in slot " + i);
            for (int i = 0; i < bodies.arraySize; i++)
            {
                var body = ((GameObject)bodies.GetArrayElementAtIndex(i).objectReferenceValue).transform;
                var source = preview.BodyModels[i];
                // Drop the display anchor's position while keeping the scale it inherits.
                Vector3 anchorScale = source.parent != null ? source.parent.lossyScale : Vector3.one;
                body.localPosition = Vector3.Scale(source.localPosition, anchorScale);
                body.localRotation = source.localRotation;
                body.localScale = source.lossyScale;
            }
            serialized.FindProperty("m_HeadOffset").vector3Value = Vector3.Scale(preview.HeadOffset,
                preview.transform.lossyScale);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Debug.Log("Saved avatar body offsets to " + path, preview);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}

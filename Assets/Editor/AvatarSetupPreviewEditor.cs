using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(AvatarSetupPreview))]
public sealed class AvatarSetupPreviewEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        EditorGUILayout.HelpBox("Adjust the Body object under each display anchor. Its pivot is at the model's bottom center. The Imported Visual child compensates for the source GLB's offset; leave it in place. Cyan spheres mark the headset position. Display anchor positions only arrange the previews and are not saved to the player prefab.", MessageType.Info);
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

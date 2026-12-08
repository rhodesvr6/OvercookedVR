using UnityEngine;

/// <summary>The menu has its own scene-local XR rig; the kitchen loads its own rig.</summary>
[DefaultExecutionOrder(-9000)]
public sealed class StartSceneRig : MonoBehaviour
{
    [SerializeField] GameObject m_RigPrefab;

    void Awake()
    {
        if (Camera.main == null && m_RigPrefab != null)
        {
            var rig = Instantiate(m_RigPrefab);
            rig.name = "Start Menu XR Rig";
            rig.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            rig.transform.localScale = Vector3.one;
        }
    }
}

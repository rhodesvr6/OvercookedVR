using UnityEngine;

/// <summary>Authoring previews with anchors that also position multiplayer rigs.</summary>
[ExecuteAlways]
public sealed class AvatarSetupPreview : MonoBehaviour
{
    [SerializeField] GameObject m_PlayerPrefab;
    [SerializeField] Transform[] m_BodyModels;
    [SerializeField] Transform[] m_SpawnAnchors;
    [SerializeField] Vector3 m_HeadOffset = new Vector3(0f, -1.3644482f, 0f);

    public GameObject PlayerPrefab => m_PlayerPrefab;
    public Transform[] BodyModels => m_BodyModels;
    public Vector3 HeadOffset => m_HeadOffset;

    internal Transform GetSpawnAnchor(int slot) =>
        m_SpawnAnchors != null && slot >= 0 && slot < m_SpawnAnchors.Length ? m_SpawnAnchors[slot] : null;

    void OnEnable()
    {
        if (!Application.isPlaying || m_BodyModels == null)
            return;
        // The preview models are stripped from builds, but still exist in Editor Play mode.
        foreach (var body in m_BodyModels)
            if (body != null)
                body.gameObject.SetActive(false);
    }

    void OnDrawGizmos()
    {
        if (m_BodyModels == null)
            return;
        Gizmos.color = Color.cyan;
        foreach (var body in m_BodyModels)
        {
            if (body == null || body.parent == null)
                continue;
            Vector3 head = body.parent.TransformPoint(-m_HeadOffset);
            Gizmos.DrawWireSphere(head, 0.08f);
            Gizmos.DrawLine(head, head + body.parent.forward * 0.25f);
        }
    }
}

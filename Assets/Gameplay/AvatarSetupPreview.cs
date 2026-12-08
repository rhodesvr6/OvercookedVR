using UnityEngine;

/// <summary>Scene-only authoring previews; excluded from builds by the EditorOnly tag.</summary>
[ExecuteAlways]
public sealed class AvatarSetupPreview : MonoBehaviour
{
    [SerializeField] GameObject m_PlayerPrefab;
    [SerializeField] Transform[] m_BodyModels;
    [SerializeField] Vector3 m_HeadOffset = new Vector3(0f, -1.3644482f, 0f);

    public GameObject PlayerPrefab => m_PlayerPrefab;
    public Transform[] BodyModels => m_BodyModels;
    public Vector3 HeadOffset => m_HeadOffset;

    void OnEnable()
    {
        if (Application.isPlaying)
            gameObject.SetActive(false);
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

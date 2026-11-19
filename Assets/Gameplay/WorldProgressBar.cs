using UnityEngine;

/// <summary>Displays a progress prefab above an ingredient, facing the player.</summary>
[DisallowMultipleComponent]
public sealed class WorldProgressBar : MonoBehaviour
{
    [SerializeField] RectTransform m_Fill;
    [SerializeField, Min(0.01f)] float m_WorldWidth = 0.32f;
    [SerializeField, Min(0f)] float m_HeightOffset = 0.16f;
    Transform m_Target;
    Renderer[] m_Renderers;

    public void Follow(Transform target)
    {
        m_Target = target;
        m_Renderers = target.GetComponentsInChildren<Renderer>(true);
        SetProgress(0f);
        LateUpdate();
    }

    public void SetProgress(float progress)
    {
        m_Fill.anchorMax = new Vector2(Mathf.Clamp01(progress), 1f);
    }

    void LateUpdate()
    {
        if (m_Target == null)
            return;
        Bounds bounds = new Bounds(m_Target.position, Vector3.zero);
        bool hasBounds = false;
        foreach (var renderer in m_Renderers)
        {
            if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy)
                continue;
            if (hasBounds)
                bounds.Encapsulate(renderer.bounds);
            else
                bounds = renderer.bounds;
            hasBounds = true;
        }
        Vector3 position = bounds.center + Vector3.up * (bounds.extents.y + m_HeightOffset);
        Camera camera = Camera.main;
        Quaternion rotation = camera != null
            ? Quaternion.LookRotation(position - camera.transform.position, camera.transform.up)
            : Quaternion.identity;
        transform.SetPositionAndRotation(position, rotation);
        float scale = m_WorldWidth / ((RectTransform)transform).rect.width;
        Vector3 parentScale = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
        transform.localScale = new Vector3(scale / parentScale.x, scale / parentScale.y, scale / parentScale.z);
    }
}

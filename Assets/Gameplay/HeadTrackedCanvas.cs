using UnityEngine;

[DisallowMultipleComponent]
public sealed class HeadTrackedCanvas : MonoBehaviour
{
    [SerializeField] Transform m_Head;
    [SerializeField, Min(0.1f)] float m_Distance = 0.9f;

    void OnEnable()
    {
        UpdatePose();
        Application.onBeforeRender += UpdatePose;
    }

    void OnDisable()
    {
        Application.onBeforeRender -= UpdatePose;
    }

    void LateUpdate()
    {
        UpdatePose();
    }

    [BeforeRenderOrder(100)]
    void UpdatePose()
    {
        if (m_Head == null)
            return;

        // Use the headset pose without inheriting the XR rig's scale.
        Vector3 position = m_Head.position + m_Head.forward * m_Distance;
        transform.SetPositionAndRotation(position, m_Head.rotation);
    }
}

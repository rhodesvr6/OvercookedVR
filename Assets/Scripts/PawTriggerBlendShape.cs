using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// Drives a paw blend shape from the trigger of a Meta/OpenXR controller.
/// Add one copy to each paw mesh: select LeftHand for L2 and RightHand for R2.
/// </summary>
[RequireComponent(typeof(SkinnedMeshRenderer))]
public class PawTriggerBlendShape : MonoBehaviour
{
    [SerializeField]
    XRNode m_Hand = XRNode.RightHand;

    [SerializeField]
    SkinnedMeshRenderer m_PawRenderer;

    [Tooltip("The BlendShapes list index. Key 1 is normally index 0.")]
    [SerializeField]
    int m_BlendShapeIndex = 0;

    [SerializeField]
    float m_OpenWeight = 0f;

    [SerializeField]
    float m_ClosedWeight = 100f;

    [Range(0f, 0.5f)]
    [SerializeField]
    float m_DeadZone = 0.05f;

    internal XRNode Hand => m_Hand;
    internal float Weight
    {
        get => HasBlendShape ? m_PawRenderer.GetBlendShapeWeight(m_BlendShapeIndex) : 0f;
        set
        {
            if (HasBlendShape)
                m_PawRenderer.SetBlendShapeWeight(m_BlendShapeIndex, value);
        }
    }
    bool HasBlendShape => m_PawRenderer != null && m_PawRenderer.sharedMesh != null &&
        m_BlendShapeIndex >= 0 && m_BlendShapeIndex < m_PawRenderer.sharedMesh.blendShapeCount;

    void Reset()
    {
        m_PawRenderer = GetComponent<SkinnedMeshRenderer>();
    }

    void Awake()
    {
        if (m_PawRenderer == null)
            m_PawRenderer = GetComponent<SkinnedMeshRenderer>();
    }

    void Update()
    {
        if (!HasBlendShape)
            return;

        var controller = InputDevices.GetDeviceAtXRNode(m_Hand);
        var triggerValue = 0f;
        controller.TryGetFeatureValue(CommonUsages.grip, out triggerValue);

        triggerValue = triggerValue <= m_DeadZone ? 0f : triggerValue;
        var weight = Mathf.Lerp(m_OpenWeight, m_ClosedWeight, triggerValue);
        Weight = weight;
    }
}

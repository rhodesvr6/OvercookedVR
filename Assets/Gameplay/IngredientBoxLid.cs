using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>Grip to toggle the lid; walking away closes it automatically.</summary>
[RequireComponent(typeof(BoxCollider), typeof(MeshFilter))]
public sealed class IngredientBoxLid : XRSimpleInteractable
{
    [Min(0.01f)] [SerializeField] float m_AnimationDuration = 0.35f;
    [SerializeField] float m_OpenAngle = -90f;
    [Tooltip("Horizontal distance from the box in metres before the lid closes.")]
    [Min(0.1f)] [SerializeField] float m_AutoCloseDistance = 3f;

    Vector3 m_ClosedPosition;
    Quaternion m_ClosedRotation;
    Vector3 m_Hinge;
    float m_Progress;
    bool m_IsOpen;
    Camera m_PlayerCamera;
    NetworkKitchenPlayer m_RemoteOpener;

    public bool IsFullyOpen => m_IsOpen && m_Progress >= 1f;
    internal float OpenProgress => m_Progress;

    protected override void Awake()
    {
        m_ClosedPosition = transform.localPosition;
        m_ClosedRotation = transform.localRotation;

        var meshBounds = GetComponent<MeshFilter>().sharedMesh.bounds;
        var lidCollider = GetComponent<BoxCollider>();
        lidCollider.center = meshBounds.center;
        lidCollider.size = meshBounds.size;

        // Find the back edge in the box parent's local space. The mesh's own
        // pivot is at its center, so rotating around that pivot looks detached.
        float minZ = float.PositiveInfinity;
        float minX = float.PositiveInfinity;
        float maxX = float.NegativeInfinity;
        for (int x = -1; x <= 1; x += 2)
        for (int y = -1; y <= 1; y += 2)
        for (int z = -1; z <= 1; z += 2)
        {
            var corner = meshBounds.center + Vector3.Scale(meshBounds.extents, new Vector3(x, y, z));
            var point = m_ClosedPosition + m_ClosedRotation * Vector3.Scale(corner, transform.localScale);
            minZ = Mathf.Min(minZ, point.z);
            minX = Mathf.Min(minX, point.x);
            maxX = Mathf.Max(maxX, point.x);
        }
        m_Hinge = new Vector3((minX + maxX) * 0.5f, m_ClosedPosition.y, minZ);
        base.Awake();
    }

    protected override void OnSelectEntered(SelectEnterEventArgs args)
    {
        base.OnSelectEntered(args);
        if (!KitchenReplication.IsReplica)
            Toggle();
    }

    internal void Toggle(NetworkKitchenPlayer remoteOpener = null)
    {
        m_RemoteOpener = remoteOpener;
        m_IsOpen = !m_IsOpen;
    }

    void Update()
    {
        if (KitchenReplication.IsReplica)
            return;
        if (m_IsOpen)
        {
            if (m_PlayerCamera == null)
                m_PlayerCamera = Camera.main;
            if (m_RemoteOpener != null || m_PlayerCamera != null)
            {
                // Use the closed lid position so the distance stays fixed as
                // the lid swings. Ignore headset height when walking away.
                Vector3 boxPosition = transform.parent != null
                    ? transform.parent.TransformPoint(m_ClosedPosition)
                    : m_ClosedPosition;
                Vector3 opener = m_RemoteOpener != null ? m_RemoteOpener.HeadPosition : m_PlayerCamera.transform.position;
                Vector3 offset = opener - boxPosition;
                offset.y = 0f;
                if (offset.sqrMagnitude > m_AutoCloseDistance * m_AutoCloseDistance)
                    m_IsOpen = false;
            }
        }

        float target = m_IsOpen ? 1f : 0f;
        if (Mathf.Approximately(m_Progress, target))
            return;

        m_Progress = Mathf.MoveTowards(m_Progress, target, Time.deltaTime / Mathf.Max(0.01f, m_AnimationDuration));
        ApplyOpenProgress(m_Progress);
    }

    internal void ApplyOpenProgress(float progress)
    {
        m_Progress = progress;
        float eased = Mathf.SmoothStep(0f, 1f, m_Progress);
        var turn = Quaternion.AngleAxis(m_OpenAngle * eased, Vector3.right);
        transform.localRotation = turn * m_ClosedRotation;
        transform.localPosition = m_Hinge + turn * (m_ClosedPosition - m_Hinge);
    }
}

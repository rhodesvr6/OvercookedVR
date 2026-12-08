using Unity.Netcode;
using UnityEngine;

/// <summary>One server-assigned body per player; the owner supplies headset pose.</summary>
public sealed class NetworkKitchenPlayer : NetworkBehaviour
{
    [SerializeField] GameObject[] m_Bodies = new GameObject[4];
    [SerializeField] Vector3 m_HeadOffset = new Vector3(0f, -1.3644482f, 0f);
    [Min(1f)] [SerializeField] float m_PoseUpdatesPerSecond = 20f;
    readonly NetworkVariable<int> m_AvatarSlot = new NetworkVariable<int>(-1);
    readonly NetworkVariable<Vector3> m_HeadPosition = new NetworkVariable<Vector3>(
        default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    readonly NetworkVariable<float> m_HeadYaw = new NetworkVariable<float>(
        0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    readonly NetworkVariable<bool> m_HasPose = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    Camera m_LocalCamera;
    float m_NextPoseTime;
    bool m_Shown;
    int m_ShownSlot = -1;

    public int AvatarSlot => m_AvatarSlot.Value;

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            var used = new bool[m_Bodies.Length];
            foreach (var obj in NetworkManager.SpawnManager.SpawnedObjects.Values)
            {
                var player = obj.GetComponent<NetworkKitchenPlayer>();
                if (player != null && player != this && player.AvatarSlot >= 0 && player.AvatarSlot < used.Length)
                    used[player.AvatarSlot] = true;
            }
            for (int slot = 0; slot < used.Length; slot++)
                if (!used[slot])
                {
                    m_AvatarSlot.Value = slot;
                    break;
                }
        }
        SetBodyVisibility(false);
    }

    void LateUpdate()
    {
        if (!IsSpawned)
            return;
        if (IsOwner)
        {
            if (m_LocalCamera == null)
                m_LocalCamera = Camera.main;
            if (m_LocalCamera != null && Time.unscaledTime >= m_NextPoseTime)
            {
                m_HeadPosition.Value = m_LocalCamera.transform.position;
                m_HeadYaw.Value = m_LocalCamera.transform.eulerAngles.y;
                m_HasPose.Value = true;
                m_NextPoseTime = Time.unscaledTime + 1f / Mathf.Max(1f, m_PoseUpdatesPerSecond);
            }
            // The owning player uses the existing local XR rig and paws.
            SetBodyVisibility(false);
            return;
        }

        int slot = m_AvatarSlot.Value;
        bool show = m_HasPose.Value && slot >= 0 && slot < m_Bodies.Length;
        bool firstPose = show && !m_Shown;
        if (show != m_Shown || slot != m_ShownSlot)
            SetBodyVisibility(show);
        if (!show)
            return;

        Vector3 position = m_HeadPosition.Value + m_HeadOffset;
        Quaternion rotation = Quaternion.Euler(0f, m_HeadYaw.Value, 0f);
        float blend = firstPose ? 1f : 1f - Mathf.Exp(-15f * Time.unscaledDeltaTime);
        transform.SetPositionAndRotation(Vector3.Lerp(transform.position, position, blend),
            Quaternion.Slerp(transform.rotation, rotation, blend));
    }

    void SetBodyVisibility(bool show)
    {
        m_Shown = show;
        m_ShownSlot = m_AvatarSlot.Value;
        for (int slot = 0; slot < m_Bodies.Length; slot++)
            if (m_Bodies[slot] != null)
                m_Bodies[slot].SetActive(show && slot == m_ShownSlot);
    }

    public override void OnNetworkDespawn()
    {
        SetBodyVisibility(false);
    }
}

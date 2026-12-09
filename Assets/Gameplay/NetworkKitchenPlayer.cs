using Unity.Netcode;
using Unity.XR.CoreUtils;
using UnityEngine;

/// <summary>One server-assigned body per player; the owner supplies headset pose.</summary>
public sealed class NetworkKitchenPlayer : NetworkBehaviour
{
    [SerializeField] GameObject[] m_Bodies = new GameObject[4];
    [SerializeField] Vector3 m_HeadOffset = new Vector3(0f, -0.27288964f, 0f);
    [Min(1f)] [SerializeField] float m_PoseUpdatesPerSecond = 20f;
    readonly NetworkVariable<int> m_AvatarSlot = new NetworkVariable<int>(-1);
    readonly NetworkVariable<KitchenRoundResult> m_RoundResult = new NetworkVariable<KitchenRoundResult>();
    readonly NetworkVariable<Vector3> m_HeadPosition = new NetworkVariable<Vector3>(
        default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    readonly NetworkVariable<float> m_HeadYaw = new NetworkVariable<float>(
        0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    readonly NetworkVariable<bool> m_HasPose = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    readonly NetworkVariable<KitchenHandPose> m_LeftHand = new NetworkVariable<KitchenHandPose>(
        default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    readonly NetworkVariable<KitchenHandPose> m_RightHand = new NetworkVariable<KitchenHandPose>(
        default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    Camera m_LocalCamera;
    KitchenReplication m_PositionedKitchen;
    PawTriggerBlendShape m_LeftPaw;
    PawTriggerBlendShape m_RightPaw;
    float m_NextPoseTime;
    bool m_Shown;
    int m_ShownSlot = -1;

    public int AvatarSlot => m_AvatarSlot.Value;
    internal Vector3 HeadPosition => m_HeadPosition.Value;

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
        if (!IsServer && OwnerClientId == Unity.Netcode.NetworkManager.ServerClientId)
        {
            m_RoundResult.OnValueChanged += OnRoundResultChanged;
            NetworkManager.SceneManager.OnSceneEvent += OnServerSceneEvent;
            OnRoundResultChanged(default, m_RoundResult.Value);
        }
        SetBodyVisibility(false);
    }

    void LateUpdate()
    {
        if (!IsSpawned)
            return;
        var kitchen = KitchenReplication.Instance;
        if (kitchen == null || !KitchenSessionController.IsGameplayRunning)
        {
            m_PositionedKitchen = null;
            m_LocalCamera = null;
            SetBodyVisibility(false);
            return;
        }
        if (IsOwner)
        {
            if (m_LocalCamera == null)
                m_LocalCamera = Camera.main;
            if (m_LocalCamera == null || AvatarSlot < 0)
                return;
            if (m_PositionedKitchen != kitchen)
            {
                if (KitchenSessionController.Instance?.UseReplayPose != true)
                    PositionLocalRig(kitchen.AvatarSetup?.GetSpawnAnchor(AvatarSlot));
                m_PositionedKitchen = kitchen;
            }
            if (Time.unscaledTime >= m_NextPoseTime)
            {
                m_HeadPosition.Value = m_LocalCamera.transform.position;
                m_HeadYaw.Value = m_LocalCamera.transform.eulerAngles.y;
                m_HasPose.Value = true;
                m_LeftHand.Value = KitchenHandPose.Read(kitchen.LeftPaw);
                m_RightHand.Value = KitchenHandPose.Read(kitchen.RightPaw);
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
        ShowPaw(ref m_LeftPaw, kitchen.LeftPaw, m_LeftHand.Value, kitchen.transform);
        ShowPaw(ref m_RightPaw, kitchen.RightPaw, m_RightHand.Value, kitchen.transform);
    }

    void PositionLocalRig(Transform anchor)
    {
        if (anchor == null)
            return;

        var xrOrigin = m_LocalCamera.GetComponentInParent<XROrigin>();
        if (xrOrigin == null || xrOrigin.Origin == null)
            return;

        var rig = xrOrigin.Origin.transform;
        // Preview body height is for display. Keep the XR rig grounded at the scene's floor height.
        var position = new Vector3(anchor.position.x, rig.position.y, anchor.position.z);
        var rotation = Quaternion.Euler(0f, anchor.eulerAngles.y, 0f);
        rig.SetPositionAndRotation(position, rotation);
    }

    static void ShowPaw(ref PawTriggerBlendShape replica, PawTriggerBlendShape source, KitchenHandPose pose, Transform parent)
    {
        if (replica == null && source != null && pose.Visible)
        {
            replica = Instantiate(source, parent);
            replica.enabled = false;
            replica.transform.localScale = source.transform.lossyScale;
            replica.name = source.Hand + " remote paw";
        }
        if (replica == null)
            return;
        bool wasVisible = replica.gameObject.activeSelf;
        replica.gameObject.SetActive(pose.Visible);
        if (!pose.Visible)
            return;
        float blend = wasVisible ? 1f - Mathf.Exp(-25f * Time.unscaledDeltaTime) : 1f;
        replica.transform.SetPositionAndRotation(Vector3.Lerp(replica.transform.position, pose.Position, blend),
            Quaternion.Slerp(replica.transform.rotation, pose.Rotation, blend));
        replica.Weight = pose.Grip;
    }

    [ServerRpc]
    internal void KitchenReadyServerRpc()
    {
        KitchenReplication.Instance?.AddReceiver(OwnerClientId);
    }

    [ServerRpc]
    internal void KitchenInputServerRpc(KitchenInput input)
    {
        KitchenReplication.Instance?.ApplyInput(OwnerClientId, input);
    }

    [ClientRpc]
    internal void KitchenItemsClientRpc(KitchenItemState[] states, ClientRpcParams recipients = default)
    {
        if (!IsServer)
            KitchenReplication.Instance?.ApplyItems(states);
    }

    [ClientRpc]
    internal void KitchenOrdersClientRpc(float remaining, int score, bool roundOver, int[] orders,
        ClientRpcParams recipients = default)
    {
        if (!IsServer)
            KitchenReplication.Instance?.ApplyOrders(remaining, score, roundOver, orders);
    }

    internal void SetRoundResult(KitchenRoundResult result) => m_RoundResult.Value = result;

    void OnRoundResultChanged(KitchenRoundResult previous, KitchenRoundResult result)
    {
        if (result.Complete)
            KitchenSessionController.Instance?.ReceiveRoundResult(result);
    }

    void OnServerSceneEvent(SceneEvent sceneEvent)
    {
        if (sceneEvent.SceneEventType == SceneEventType.Load &&
            sceneEvent.SceneName == KitchenSessionController.StartSceneName)
            KitchenSessionController.Instance?.CaptureFinishPose();
    }

    [ClientRpc]
    internal void KitchenFeedbackClientRpc(KitchenFeedback feedback, int id, int variant, ulong holder,
        ClientRpcParams recipients = default)
    {
        if (!IsServer)
            KitchenReplication.Instance?.PlayFeedback(feedback, id, variant, holder);
    }

    [ClientRpc]
    internal void EndKitchenGrabClientRpc(int id, ClientRpcParams recipient = default)
    {
        if (!IsServer)
            KitchenReplication.Instance?.EndLocalGrab(id);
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
        m_RoundResult.OnValueChanged -= OnRoundResultChanged;
        if (NetworkManager != null && NetworkManager.SceneManager != null)
            NetworkManager.SceneManager.OnSceneEvent -= OnServerSceneEvent;
        SetBodyVisibility(false);
        if (m_LeftPaw != null)
            Destroy(m_LeftPaw.gameObject);
        if (m_RightPaw != null)
            Destroy(m_RightPaw.gameObject);
    }
}

internal struct KitchenHandPose : INetworkSerializable, System.IEquatable<KitchenHandPose>
{
    public Vector3 Position;
    public Quaternion Rotation;
    public float Grip;
    public bool Visible;

    public static KitchenHandPose Read(PawTriggerBlendShape paw)
    {
        if (paw == null || !paw.gameObject.activeInHierarchy)
            return default;
        return new KitchenHandPose
        {
            Position = paw.transform.position, Rotation = paw.transform.rotation,
            Grip = paw.Weight, Visible = true
        };
    }

    public bool Equals(KitchenHandPose other) => Position.Equals(other.Position) &&
        Rotation.Equals(other.Rotation) && Grip.Equals(other.Grip) && Visible == other.Visible;

    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref Position);
        serializer.SerializeValue(ref Rotation);
        serializer.SerializeValue(ref Grip);
        serializer.SerializeValue(ref Visible);
    }
}

using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// The host runs the kitchen rules and physics. Participants send grab input, and the host
// publishes the resulting state, including a baseline for each player entering the scene.
[DefaultExecutionOrder(200)]
internal sealed class KitchenReplication : MonoBehaviour
{
    internal static KitchenReplication Instance { get; private set; }
    internal static bool IsReplica => Instance != null && !Instance.m_Network.IsServer;
    internal static bool IsHeld(XRGrabInteractable grab) => grab != null &&
        (grab.firstInteractorSelecting is XRBaseInputInteractor or KitchenRemoteInteractor);

    const ulong Nobody = ulong.MaxValue;
    const float SendInterval = 1f / 20f;
    const int ItemsPerMessage = 14;
    readonly Dictionary<int, Item> m_Items = new Dictionary<int, Item>();
    readonly Dictionary<GameObject, int> m_PrefabIds = new Dictionary<GameObject, int>();
    readonly List<GameObject> m_Prefabs = new List<GameObject>();
    readonly HashSet<ulong> m_Receivers = new HashSet<ulong>();
    readonly HashSet<ulong> m_NewReceivers = new HashSet<ulong>();
    readonly List<KitchenItemState> m_Changes = new List<KitchenItemState>();
    readonly List<KitchenItemState> m_Baseline = new List<KitchenItemState>();
    readonly List<int> m_Removed = new List<int>();
    NetworkManager m_Network;
    CustomerOrders m_Orders;
    float m_NextSend;
    float m_NextOrders;
    bool m_HasBaseline;
    float m_NextBaselineRequest;
    int m_NextId;

    internal PawTriggerBlendShape LeftPaw { get; private set; }
    internal PawTriggerBlendShape RightPaw { get; private set; }

    NetworkKitchenPlayer LocalPlayer =>
        m_Network.LocalClient?.PlayerObject?.GetComponent<NetworkKitchenPlayer>();

    internal static void Create(Scene scene, NetworkManager network)
    {
        if (Instance != null || network == null || !network.IsListening)
            return;

        var roots = scene.GetRootGameObjects();
        System.Array.Sort(roots, (a, b) => a.transform.GetSiblingIndex().CompareTo(b.transform.GetSiblingIndex()));
        var root = new GameObject("Shared Kitchen");
        SceneManager.MoveGameObjectToScene(root, scene);
        var world = root.AddComponent<KitchenReplication>();
        world.m_Network = network;
        Instance = world;
        world.Initialize(roots);
    }

    void Initialize(GameObject[] roots)
    {
        // Traverse the serialized hierarchy in the same order on each copy of the scene.
        foreach (var root in roots)
        {
            RegisterSpawnSources(root);

            foreach (var paw in root.GetComponentsInChildren<PawTriggerBlendShape>(true))
            {
                if (paw.Hand == XRNode.LeftHand)
                    LeftPaw = paw;
                else if (paw.Hand == XRNode.RightHand)
                    RightPaw = paw;
            }
            if (m_Orders == null)
                m_Orders = root.GetComponentInChildren<CustomerOrders>(true);

            foreach (var node in root.GetComponentsInChildren<Transform>(true))
            {
                var obj = node.gameObject;
                if (obj.TryGetComponent(out XRGrabInteractable _) ||
                    obj.TryGetComponent(out IngredientBoxLid _) || obj.CompareTag("Fire"))
                    Track(++m_NextId, -1, obj);
            }
        }
        for (int i = 0; i < m_Prefabs.Count; i++)
            RegisterSpawnSources(m_Prefabs[i]);
        m_Network.OnClientDisconnectCallback += RemoveReceiver;
    }

    void RegisterSpawnSources(GameObject root)
    {
        foreach (var supply in root.GetComponentsInChildren<IngredientBoxSupply>(true))
            RegisterPrefab(supply.IngredientPrefab);
        foreach (var pan in root.GetComponentsInChildren<BeefPattyPan>(true))
            RegisterPrefab(pan.FirePrefab);
        foreach (var fire in root.GetComponentsInChildren<FireSpreadManager>(true))
            RegisterPrefab(fire.GroundFirePrefab);
        foreach (var choppable in root.GetComponentsInChildren<Choppable>(true))
            RegisterPrefab(choppable.slicedPrefab);
    }

    void RegisterPrefab(GameObject prefab)
    {
        if (prefab == null || m_PrefabIds.ContainsKey(prefab))
            return;
        m_PrefabIds.Add(prefab, m_Prefabs.Count);
        m_Prefabs.Add(prefab);
    }

    internal static GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent = null)
    {
        var obj = Instantiate(prefab, position, rotation, parent);
        if (Instance != null && Instance.m_Network.IsServer)
        {
            if (Instance.m_PrefabIds.TryGetValue(prefab, out int source))
                Instance.Track(++Instance.m_NextId, source, obj);
            else
                Debug.LogError($"Shared kitchen prefab {prefab.name} was not registered.", prefab);
        }
        return obj;
    }

    internal static void Extinguish(GameObject fire)
    {
        if (Instance != null)
        {
            foreach (var item in Instance.m_Items.Values)
            {
                if (item.Source < 0 || item.Object == null || !fire.transform.IsChildOf(item.Object.transform))
                    continue;
                item.Object.SetActive(false);
                Destroy(item.Object);
                return;
            }
        }
        fire.SetActive(false);
    }

    void Track(int id, int source, GameObject obj)
    {
        var item = new Item(id, source, obj);
        m_Items.Add(id, item);
        if (!IsReplica)
            return;

        if (item.Body != null)
            item.Body.isKinematic = true;
        if (item.Grab != null)
        {
            item.Grab.enabled = false;
            item.Grab.selectEntered.AddListener(_ => BeginLocalGrab(item));
            item.Grab.selectExited.AddListener(_ => FinishLocalGrab(item));
            item.Grab.activated.AddListener(_ => Send(item, KitchenInputKind.Activate));
            item.Grab.deactivated.AddListener(_ => Send(item, KitchenInputKind.Deactivate));
        }
        if (item.Lid != null)
            item.Lid.selectEntered.AddListener(_ => Send(item, KitchenInputKind.ToggleLid));
    }

    void BeginLocalGrab(Item item)
    {
        item.LocalGrab = true;
        Send(item, KitchenInputKind.Grab);
    }

    void FinishLocalGrab(Item item)
    {
        if (item.LocalGrab)
            Send(item, KitchenInputKind.Release);
        item.LocalGrab = false;
    }

    void Send(Item item, KitchenInputKind type)
    {
        var player = LocalPlayer;
        if (player != null && player.IsSpawned && item.Object != null)
            player.KitchenInputServerRpc(new KitchenInput
            {
                Id = item.Id, Kind = type, Position = item.Object.transform.position,
                Rotation = item.Object.transform.rotation
            });
    }

    internal void EndLocalGrab(int id)
    {
        if (m_Items.TryGetValue(id, out var item) && item.LocalGrab)
            EndSelection(item);
    }

    internal void AddReceiver(ulong client)
    {
        if (m_Network.IsServer && client != m_Network.LocalClientId)
            m_NewReceivers.Add(client);
    }

    void RemoveReceiver(ulong client)
    {
        m_NewReceivers.Remove(client);
        m_Receivers.Remove(client);
        foreach (var item in m_Items.Values)
            if (item.RemoteHolder == client)
                Release(item, false);
    }

    internal void ApplyInput(ulong client, KitchenInput input)
    {
        if ((!m_Receivers.Contains(client) && !m_NewReceivers.Contains(client)) ||
            !m_Items.TryGetValue(input.Id, out var item) || item.Object == null ||
            !item.Object.activeInHierarchy || !input.IsFinite)
            return;

        if (input.Kind == KitchenInputKind.ToggleLid)
        {
            if (item.Lid != null && item.Lid.isActiveAndEnabled &&
                m_Network.ConnectedClients.TryGetValue(client, out var connection) && connection.PlayerObject != null)
                item.Lid.Toggle(connection.PlayerObject.GetComponent<NetworkKitchenPlayer>());
            return;
        }

        if (input.Kind == KitchenInputKind.Grab)
        {
            if (item.Grab == null || !item.Grab.isActiveAndEnabled || item.Grab.interactionManager == null || item.Grab.isSelected ||
                item.RemoteHolder != Nobody)
            {
                RejectGrab(item, client);
                return;
            }
            StartRemoteGrab(item, client);
        }
        if (item.RemoteHolder != client)
            return;

        switch (input.Kind)
        {
            case KitchenInputKind.Move:
            case KitchenInputKind.Release:
                MoveHeldItem(item, input.Position, input.Rotation);
                if (input.Kind == KitchenInputKind.Release)
                    Release(item, true);
                break;
            case KitchenInputKind.Activate:
            case KitchenInputKind.Deactivate:
                if (item.Extinguisher != null)
                    item.Extinguisher.SetSpraying(input.Kind == KitchenInputKind.Activate);
                break;
        }
    }

    void StartRemoteGrab(Item item, ulong client)
    {
        if (item.Interactor == null)
        {
            var remote = new GameObject($"Remote grab {item.Id}");
            remote.SetActive(false);
            remote.transform.SetParent(transform, false);
            item.Interactor = remote.AddComponent<KitchenRemoteInteractor>();
            item.Interactor.interactionManager = item.Grab.interactionManager;
            item.Interactor.interactionLayers = item.Grab.interactionLayers;
            remote.SetActive(true);
        }
        item.Interactor.transform.SetPositionAndRotation(item.Object.transform.position, item.Object.transform.rotation);
        item.TrackPosition = item.Grab.trackPosition;
        item.TrackRotation = item.Grab.trackRotation;
        item.TrackScale = item.Grab.trackScale;
        item.ThrowOnDetach = item.Grab.throwOnDetach;
        item.Grab.trackPosition = false;
        item.Grab.trackRotation = false;
        item.Grab.trackScale = false;
        item.Grab.throwOnDetach = false;
        item.RemoteHolder = client;
        item.LastMotion = Time.unscaledTime;
        item.Velocity = Vector3.zero;
        item.Interactor.StartManualInteraction((IXRSelectInteractable)item.Grab);
        if (!IsSelectedByRemote(item))
        {
            Release(item, false);
            RejectGrab(item, client);
        }
    }

    static bool IsSelectedByRemote(Item item) => item.Grab != null && item.Interactor != null &&
        ReferenceEquals(item.Grab.firstInteractorSelecting, item.Interactor);

    static void MoveHeldItem(Item item, Vector3 position, Quaternion rotation)
    {
        var target = item.Object.transform;
        Vector3 delta = position - target.position;
        if (delta.sqrMagnitude > 25f)
            return;

        float now = Time.unscaledTime;
        if (delta.sqrMagnitude > 0.000001f || now - item.LastMotion > 0.1f)
        {
            item.Velocity = Vector3.ClampMagnitude(delta / Mathf.Max(SendInterval, now - item.LastMotion), 10f);
            item.LastMotion = now;
        }
        item.Interactor.transform.SetPositionAndRotation(position, rotation);
        target.SetPositionAndRotation(position, rotation);
        if (item.Body != null)
        {
            item.Body.position = position;
            item.Body.rotation = rotation;
        }
    }

    void Release(Item item, bool throwItem)
    {
        item.RemoteHolder = Nobody;
        if (item.Interactor != null && item.Interactor.isPerformingManualInteraction)
            item.Interactor.EndManualInteraction();
        if (item.Grab != null)
        {
            item.Grab.trackPosition = item.TrackPosition;
            item.Grab.trackRotation = item.TrackRotation;
            item.Grab.trackScale = item.TrackScale;
            item.Grab.throwOnDetach = item.ThrowOnDetach;
        }
        if (item.Extinguisher != null)
            item.Extinguisher.SetSpraying(false);
        if (throwItem && item.ThrowOnDetach && item.Body != null && !item.Body.isKinematic &&
            Time.unscaledTime - item.LastMotion < 0.15f)
            item.Body.linearVelocity = item.Velocity;
    }

    void RejectGrab(Item item, ulong client)
    {
        var player = LocalPlayer;
        if (m_Network.ConnectedClients.ContainsKey(client) && player != null && player.IsSpawned)
            player.EndKitchenGrabClientRpc(item.Id, ToClients(new[] { client }));
    }

    void LateUpdate()
    {
        var player = LocalPlayer;
        if (player == null || !player.IsSpawned || Time.unscaledTime < m_NextSend)
            return;

        m_NextSend = Time.unscaledTime + SendInterval;
        if (IsReplica)
        {
            if (!m_HasBaseline && m_Network.IsConnectedClient && Time.unscaledTime >= m_NextBaselineRequest)
            {
                player.KitchenReadyServerRpc();
                m_NextBaselineRequest = Time.unscaledTime + 1f;
            }
            foreach (var item in m_Items.Values)
                if (item.LocalGrab)
                    Send(item, KitchenInputKind.Move);
            return;
        }

        Publish(player);
    }

    void Publish(NetworkKitchenPlayer player)
    {
        m_Changes.Clear();
        m_Baseline.Clear();
        m_Removed.Clear();
        foreach (var item in m_Items.Values)
        {
            if (item.RemoteHolder != Nobody && !IsSelectedByRemote(item))
            {
                ulong previous = item.RemoteHolder;
                Release(item, false);
                RejectGrab(item, previous);
            }
            KitchenItemState state = item.Capture(m_Network.LocalClientId);
            if (state.Flags == KitchenItemFlags.Destroyed)
            {
                if (item.Source < 0)
                    m_SceneTombstones.Add(state);
                if (item.Interactor != null)
                    Destroy(item.Interactor.gameObject);
                m_Removed.Add(item.Id);
            }
            else if (m_NewReceivers.Count > 0)
                m_Baseline.Add(state);

            if (!item.HasState || !state.SameAs(item.State))
            {
                item.State = state;
                item.HasState = true;
                m_Changes.Add(state);
            }
        }
        foreach (int id in m_Removed)
            m_Items.Remove(id);

        if (m_Receivers.Count > 0 && m_Changes.Count > 0)
            SendStates(player, m_Changes, ToClients(CopyClients(m_Receivers)));
        if (m_NewReceivers.Count > 0)
        {
            // New peers already have a copy of every scene object. Include tombstones for any
            // scene objects destroyed before they joined, as well as live spawned ingredients.
            m_Baseline.AddRange(m_SceneTombstones);
            SendStates(player, m_Baseline, ToClients(CopyClients(m_NewReceivers)));
            m_Receivers.UnionWith(m_NewReceivers);
            m_NewReceivers.Clear();
            m_NextOrders = 0f;
        }
        if (m_Orders != null && m_Receivers.Count > 0 && Time.unscaledTime >= m_NextOrders)
        {
            m_Orders.PublishRound(player, ToClients(CopyClients(m_Receivers)));
            m_NextOrders = Time.unscaledTime + 0.25f;
        }
    }

    readonly List<KitchenItemState> m_SceneTombstones = new List<KitchenItemState>();

    static ulong[] CopyClients(HashSet<ulong> source)
    {
        var clients = new ulong[source.Count];
        source.CopyTo(clients);
        return clients;
    }

    static ClientRpcParams ToClients(ulong[] clients) =>
        new ClientRpcParams { Send = new ClientRpcSendParams { TargetClientIds = clients } };

    static void SendStates(NetworkKitchenPlayer player, List<KitchenItemState> states, ClientRpcParams recipients)
    {
        for (int offset = 0; offset < states.Count; offset += ItemsPerMessage)
        {
            var batch = new KitchenItemState[Mathf.Min(ItemsPerMessage, states.Count - offset)];
            states.CopyTo(offset, batch, 0, batch.Length);
            player.KitchenItemsClientRpc(batch, recipients);
        }
    }

    internal void ApplyItems(KitchenItemState[] states)
    {
        m_HasBaseline = true;
        foreach (var state in states)
        {
            if (state.Flags == KitchenItemFlags.Destroyed)
            {
                if (m_Items.Remove(state.Id, out var removed))
                {
                    EndSelection(removed);
                    Destroy(removed.Object);
                }
                continue;
            }
            if (!m_Items.TryGetValue(state.Id, out var item))
            {
                if (state.Source < 0 || state.Source >= m_Prefabs.Count)
                    continue;
                Track(state.Id, state.Source, Instantiate(m_Prefabs[state.Source], state.Position, state.Rotation));
                item = m_Items[state.Id];
            }
            if (state.Holder != Nobody && state.Holder != m_Network.LocalClientId)
                EndSelection(item);
            item.Apply(state, m_Network.LocalClientId);
        }
    }

    static void EndSelection(Item item)
    {
        item.LocalGrab = false;
        if (item.Grab != null && item.Grab.isSelected && item.Grab.interactionManager != null)
            item.Grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)item.Grab);
    }

    internal void ApplyOrders(float remaining, int score, bool roundOver, int[] orders) =>
        m_Orders?.ApplyRound(remaining, score, roundOver, orders);

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
        if (m_Network != null)
            m_Network.OnClientDisconnectCallback -= RemoveReceiver;
    }

    sealed class Item
    {
        internal readonly int Id;
        internal readonly int Source;
        internal readonly GameObject Object;
        internal readonly Rigidbody Body;
        internal readonly XRGrabInteractable Grab;
        internal readonly IngredientBoxLid Lid;
        internal readonly FireExtinguisher Extinguisher;
        readonly IngredientPreparation m_Preparation;
        readonly IngredientType m_Ingredient;
        readonly BeefPattyCooking m_Patty;
        readonly BeefPattyPan m_Pan;
        readonly Choppable m_Choppable;
        readonly WashableDish m_Dish;
        readonly PlateController m_Plate;
        readonly BunAssembler m_Bun;
        internal ulong RemoteHolder = Nobody;
        internal KitchenRemoteInteractor Interactor;
        internal bool TrackPosition, TrackRotation, TrackScale, ThrowOnDetach, LocalGrab, HasState;
        internal Vector3 Velocity;
        internal float LastMotion;
        internal KitchenItemState State;

        internal Item(int id, int source, GameObject obj)
        {
            Id = id;
            Source = source;
            Object = obj;
            obj.TryGetComponent(out Body);
            obj.TryGetComponent(out Grab);
            obj.TryGetComponent(out Lid);
            obj.TryGetComponent(out Extinguisher);
            obj.TryGetComponent(out m_Preparation);
            obj.TryGetComponent(out m_Ingredient);
            obj.TryGetComponent(out m_Patty);
            obj.TryGetComponent(out m_Pan);
            obj.TryGetComponent(out m_Dish);
            obj.TryGetComponent(out m_Plate);
            obj.TryGetComponent(out m_Bun);
            m_Choppable = m_Ingredient != null ? obj.GetComponentInChildren<Choppable>(true) : null;
        }

        internal KitchenItemState Capture(ulong host)
        {
            var state = new KitchenItemState { Id = Id, Source = Source, Holder = Nobody };
            if (Object == null)
            {
                state.Flags = KitchenItemFlags.Destroyed;
                return state;
            }

            var target = Object.transform;
            state.Position = target.position;
            state.Rotation = target.rotation;
            if (Object.activeSelf) state.Flags |= KitchenItemFlags.Active;
            if (Grab != null && Grab.enabled) state.Flags |= KitchenItemFlags.Grabbable;
            if (Grab != null && Grab.isSelected) state.Holder = RemoteHolder == Nobody ? host : RemoteHolder;
            if (Lid != null) state.Progress = Lid.OpenProgress;
            if (m_Preparation != null && m_Preparation.IsPrepared) state.Flags |= KitchenItemFlags.Prepared;
            if (m_Ingredient != null && m_Ingredient.IsReady()) state.Flags |= KitchenItemFlags.IngredientReady;
            if (m_Choppable != null)
                state.Chopping = m_Choppable.ReplicaProgress;
            if (m_Patty != null)
            {
                state.VisualState = (int)m_Patty.State;
                state.Progress = m_Patty.CookingProgress;
                if (m_Patty.IsAttachedToPan) state.Flags |= KitchenItemFlags.OnPan;
            }
            if (m_Pan != null) state.VisualState = m_Pan.ReplicaEffects;
            if (m_Dish != null)
            {
                if (m_Dish.IsDirty) state.Flags |= KitchenItemFlags.Dirty;
                state.Progress = m_Dish.CleaningProgress;
            }
            if (m_Plate != null) state.Layers = m_Plate.ReplicaIngredients;
            if (m_Bun != null) state.Layers = m_Bun.ReplicaIngredients;
            if (Extinguisher != null && Extinguisher.IsSpraying) state.Flags |= KitchenItemFlags.Spraying;
            return state;
        }

        internal void Apply(KitchenItemState state, ulong client)
        {
            Object.SetActive(state.Has(KitchenItemFlags.Active));
            if (!LocalGrab)
            {
                Object.transform.SetPositionAndRotation(state.Position, state.Rotation);
                if (Body != null)
                {
                    Body.isKinematic = true;
                    Body.position = state.Position;
                    Body.rotation = state.Rotation;
                }
            }
            if (Lid != null) Lid.ApplyOpenProgress(state.Progress);
            if (m_Preparation != null && state.Has(KitchenItemFlags.Prepared)) m_Preparation.Prepare();
            if (m_Choppable != null)
                m_Choppable.ApplyReplicaProgress(state.Chopping, m_Preparation == null && m_Patty == null &&
                    state.Has(KitchenItemFlags.IngredientReady));
            if (m_Patty != null)
                m_Patty.ApplyReplicaState((BeefPattyState)state.VisualState, state.Progress, state.Has(KitchenItemFlags.OnPan));
            if (m_Pan != null) m_Pan.ApplyReplicaEffects(state.VisualState);
            if (m_Dish != null) m_Dish.ApplyReplicaState(state.Has(KitchenItemFlags.Dirty), state.Progress);
            if (m_Plate != null) m_Plate.ReplicaIngredients = state.Layers;
            if (m_Bun != null) m_Bun.ReplicaIngredients = state.Layers;
            if (Extinguisher != null && !LocalGrab) Extinguisher.SetSpraying(state.Has(KitchenItemFlags.Spraying));
            if (Grab != null)
                Grab.enabled = state.Has(KitchenItemFlags.Grabbable) && (state.Holder == Nobody || state.Holder == client);
        }
    }
}

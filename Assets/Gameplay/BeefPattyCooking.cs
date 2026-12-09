using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public enum BeefPattyState { Whole, Raw, Cooked, Burned }

/// <summary>Ingredient state and progress. The pan supplies heat explicitly.</summary>
[DisallowMultipleComponent]
public class BeefPattyCooking : MonoBehaviour
{
    [Header("Durations (seconds)")]
    [Min(0.01f)] [SerializeField] float m_CookDuration = 12f;
    [Min(0.01f)] [SerializeField] float m_BurnDuration = 8f;
    [Header("State Models (children of this object)")]
    [SerializeField] GameObject m_WholeVisual;
    [SerializeField] GameObject m_RawVisual;
    [SerializeField] GameObject m_CookedVisual;
    [SerializeField] GameObject m_BurnedVisual;
    [SerializeField] WorldProgressBar m_ProgressBarPrefab;
    [Header("Cooking Audio")]
    [SerializeField] AudioClip m_CookedClip;
    WorldProgressBar m_ProgressBar;

    public BeefPattyState State { get; private set; }
    public float CookingProgress => Mathf.Clamp01(m_CookTime / Mathf.Max(0.01f, m_CookDuration));
    public float BurnProgress => Mathf.Clamp01(m_BurnTime / Mathf.Max(0.01f, m_BurnDuration));
    public bool IsAttachedToPan => m_Pan != null;
    public bool IsReceivingHeat => IsAttachedToPan && m_ReceivingHeat;
    public bool CanTransferToPlateOrBun => IsAttachedToPan && State == BeefPattyState.Cooked;

    float m_CookTime, m_BurnTime;
    bool m_ReceivingHeat;
    bool m_ReplicaOnPan;
    bool m_HasReplicaState;
    Transform m_Pan;
    Transform m_PreviousParent;
    readonly List<XRGrabInteractable> m_PausedGrabs = new List<XRGrabInteractable>();
    readonly List<Rigidbody> m_PausedBodies = new List<Rigidbody>();
    Choppable m_WholeChoppable;

    void Awake()
    {
        State = m_WholeVisual != null ? BeefPattyState.Whole : BeefPattyState.Raw;
        if (m_WholeVisual != null)
        {
            m_WholeChoppable = m_WholeVisual.GetComponent<Choppable>();
            if (m_WholeChoppable != null)
                m_WholeChoppable.onChopped.AddListener(Mince);
        }
        RefreshAppearance();
    }

    void OnDestroy()
    {
        if (m_WholeChoppable != null)
            m_WholeChoppable.onChopped.RemoveListener(Mince);
    }

    void OnEnable() => RefreshProgressBar();

    void OnDisable()
    {
        if (m_ProgressBar != null)
            m_ProgressBar.gameObject.SetActive(false);
    }

    void RefreshProgressBar()
    {
        bool visible = isActiveAndEnabled && (IsAttachedToPan || m_ReplicaOnPan) && State == BeefPattyState.Raw;
        if (visible && m_ProgressBar == null && m_ProgressBarPrefab != null)
        {
            m_ProgressBar = Instantiate(m_ProgressBarPrefab, transform);
            m_ProgressBar.Follow(transform);
        }
        if (m_ProgressBar != null)
        {
            m_ProgressBar.SetProgress(CookingProgress);
            m_ProgressBar.gameObject.SetActive(visible);
        }
    }

    void Update()
    {
        if (KitchenReplication.IsReplica || !IsReceivingHeat)
            return;
        float remainingTime = Time.deltaTime;
        if (State == BeefPattyState.Raw)
        {
            float elapsed = Mathf.Min(remainingTime, Mathf.Max(0f, m_CookDuration - m_CookTime));
            m_CookTime += elapsed;
            remainingTime -= elapsed;
            if (m_CookTime >= m_CookDuration)
            {
                ChangeState(BeefPattyState.Cooked);
                PlayCookedCue();
            }
        }
        if (State == BeefPattyState.Cooked)
        {
            m_BurnTime = Mathf.Min(m_BurnDuration, m_BurnTime + remainingTime);
            if (m_BurnTime >= m_BurnDuration)
                ChangeState(BeefPattyState.Burned);
        }
        RefreshProgressBar();
    }

    /// <summary>Preparation gameplay calls this when whole beef has been minced.</summary>
    public void Mince()
    {
        if (State == BeefPattyState.Whole && !IsAttachedToPan)
            ChangeState(BeefPattyState.Raw);
    }

    internal void ApplyReplicaState(BeefPattyState state, float progress, bool onPan)
    {
        // An already-cooked patty in the initial snapshot should stay quiet for a late joiner.
        bool justCooked = m_HasReplicaState && State == BeefPattyState.Raw && state == BeefPattyState.Cooked;
        m_HasReplicaState = true;
        m_ReplicaOnPan = onPan;
        m_CookTime = progress * m_CookDuration;
        ChangeState(state);
        if (justCooked)
            PlayCookedCue();
        RefreshProgressBar();
    }

    void PlayCookedCue()
    {
        if (isActiveAndEnabled && m_CookedClip != null)
            AudioSource.PlayClipAtPoint(m_CookedClip, transform.position, 0.7f);
    }

    /// <summary>Call after releasing from the hand. The anchor defines the patty pose.</summary>
    public bool TryAttachToPan(Transform panAnchor)
    {
        if (panAnchor == null || panAnchor == transform || panAnchor.IsChildOf(transform) ||
            IsAttachedToPan || State != BeefPattyState.Raw)
            return false;
        // MeatContainer owns state, but the model children may own XR/physics components.
        var grabs = GetComponentsInChildren<XRGrabInteractable>(true);
        foreach (var grab in grabs)
            if (grab.isSelected)
                return false;
        m_Pan = panAnchor;
        m_PreviousParent = transform.parent;
        m_ReceivingHeat = false;
        foreach (var grab in grabs)
        {
            if (!grab.enabled)
                continue;
            grab.enabled = false;
            m_PausedGrabs.Add(grab);
        }
        foreach (var body in GetComponentsInChildren<Rigidbody>(true))
        {
            if (body.isKinematic)
                continue;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.isKinematic = true;
            m_PausedBodies.Add(body);
        }
        transform.SetParent(panAnchor, true);
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
        RefreshProgressBar();
        return true;
    }

    internal void ReleaseCookedPatty()
    {
        if (!CanTransferToPlateOrBun)
            return;

        m_ReceivingHeat = false;
        m_Pan = null;
        transform.SetParent(m_PreviousParent, true);
        m_PreviousParent = null;
        foreach (var body in m_PausedBodies)
            if (body != null)
                body.isKinematic = false;
        foreach (var grab in m_PausedGrabs)
            if (grab != null)
                grab.enabled = true;
        m_PausedBodies.Clear();
        m_PausedGrabs.Clear();
    }

    /// <summary>The pan calls this when entering/leaving an active burner.</summary>
    public void SetReceivingHeat(bool receivingHeat)
    {
        bool newValue = IsAttachedToPan && receivingHeat;
        if (m_ReceivingHeat == newValue)
            return;
        m_ReceivingHeat = newValue;
    }

    void ChangeState(BeefPattyState state)
    {
        if (State == state)
            return;
        State = state;
        RefreshAppearance();
        RefreshProgressBar();
        Debug.Log($"{name}: beef is now {State}.", this);
    }

    void RefreshAppearance()
    {
        SetVisual(m_WholeVisual, State == BeefPattyState.Whole);
        SetVisual(m_RawVisual, State == BeefPattyState.Raw);
        SetVisual(m_CookedVisual, State == BeefPattyState.Cooked);
        SetVisual(m_BurnedVisual, State == BeefPattyState.Burned);
    }

    void SetVisual(GameObject visual, bool active)
    {
        if (visual != null && visual != gameObject && visual.transform.IsChildOf(transform))
            visual.SetActive(active);
    }

}

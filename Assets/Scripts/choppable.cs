using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class Choppable : MonoBehaviour
{
    [Header("Chop Settings")]
    [Min(1)] public int chopsRequired = 6;
    [Min(0.01f)] public float minSwingSpeed = 1.25f;
    public float chopCooldown = 0.35f;

    [Header("References")]
    public GameObject slicedPrefab;
    public UnityEvent onChopped = new UnityEvent();
    [SerializeField] WorldProgressBar m_ProgressBarPrefab;

    private int currentChops;
    private float nextChopTime;
    private bool isChopped = false;

    readonly HashSet<ChoppingBoard> m_Boards = new HashSet<ChoppingBoard>();
    readonly HashSet<Collider> m_KnifeTriggers = new HashSet<Collider>();
    readonly HashSet<Collider> m_KnifeCollisions = new HashSet<Collider>();
    WorldProgressBar m_ProgressBar;
    float m_ReplicaProgress = -1f;

    public float ChoppingProgress => Mathf.Clamp01((float)currentChops / Mathf.Max(1, chopsRequired));
    internal float ReplicaProgress => isActiveAndEnabled && m_Boards.Count > 0 && !isChopped ? ChoppingProgress : -1f;

    internal void ApplyReplicaProgress(float progress, bool complete)
    {
        if (complete && !isChopped)
        {
            CompleteChop();
            return;
        }
        m_ReplicaProgress = progress;
        RefreshProgressBar();
    }

    public void SetOnBoard(ChoppingBoard board, bool onBoard)
    {
        if (onBoard)
            m_Boards.Add(board);
        else
            m_Boards.Remove(board);
        RefreshProgressBar();
    }

    void Update()
    {
        m_KnifeTriggers.RemoveWhere(IsInactive);
        m_KnifeCollisions.RemoveWhere(IsInactive);
        RefreshProgressBar();
    }

    static bool IsInactive(Collider collider) =>
        collider == null || !collider.enabled || !collider.gameObject.activeInHierarchy;

    void RefreshProgressBar()
    {
        bool replica = KitchenReplication.IsReplica;
        bool visible = replica ? isActiveAndEnabled && m_ReplicaProgress >= 0f && !isChopped
            : isActiveAndEnabled && m_Boards.Count > 0 && !isChopped;
        if (visible && m_ProgressBar == null && m_ProgressBarPrefab != null)
        {
            m_ProgressBar = Instantiate(m_ProgressBarPrefab, transform);
            m_ProgressBar.Follow(transform);
        }
        if (m_ProgressBar != null)
        {
            m_ProgressBar.SetProgress(replica ? m_ReplicaProgress : ChoppingProgress);
            m_ProgressBar.gameObject.SetActive(visible);
        }
    }

    void OnDisable()
    {
        m_KnifeTriggers.Clear();
        m_KnifeCollisions.Clear();
        m_Boards.Clear();
        RefreshProgressBar();
    }

    void OnCollisionEnter(Collision collision) =>
        BeginKnifeContact(collision.collider, m_KnifeCollisions, m_KnifeTriggers);

    void OnCollisionExit(Collision collision) => m_KnifeCollisions.Remove(collision.collider);

    void OnTriggerEnter(Collider other) => BeginKnifeContact(other, m_KnifeTriggers, m_KnifeCollisions);

    void OnTriggerExit(Collider other) => m_KnifeTriggers.Remove(other);

    void BeginKnifeContact(Collider other, HashSet<Collider> contacts, HashSet<Collider> otherContacts)
    {
        if (KitchenReplication.IsReplica || isChopped || !isActiveAndEnabled)
            return;

        var knife = other.GetComponentInParent<ChoppingKnife>();
        if (knife != null && contacts.Add(other) && !otherContacts.Contains(other) && knife.CanChop(minSwingSpeed))
            RegisterChopHit(knife);
    }

    void RegisterChopHit(ChoppingKnife knife)
    {
        if (isChopped || Time.time < nextChopTime) return;

        nextChopTime = Time.time + chopCooldown;
        currentChops++;
        knife.PlayChopFeedback();
        RefreshProgressBar();

        if (currentChops >= chopsRequired)
        {
            CompleteChop();
        }
    }

    private void CompleteChop()
    {
        isChopped = true;
        RefreshProgressBar();
        onChopped.Invoke();

        if (slicedPrefab != null && !KitchenReplication.IsReplica)
        {
            KitchenReplication.Spawn(slicedPrefab, transform.position, transform.rotation);
        }

        Destroy(gameObject);
    }
}

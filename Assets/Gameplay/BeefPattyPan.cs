using System.Collections.Generic;
using UnityEngine;

/// <summary>Holds one raw patty and passes burner heat to it.</summary>
[DisallowMultipleComponent]
public class BeefPattyPan : MonoBehaviour
{
    [SerializeField] Transform m_PattyAnchor;
    [SerializeField] Collider m_LoadingZone;
    [SerializeField] PanSmokeEffect m_SmokeEffect;
    [Tooltip("Off by default. Burner gameplay calls SetOnHeatSource on enter/exit.")]
    [SerializeField] bool m_OnHeatSource;

    [Header("Overcook Fire")]
    [SerializeField] GameObject m_FirePrefab;
    [SerializeField] float m_BurnDelayAfterBurned = 5f;

    public BeefPattyCooking Patty => m_Patty;
    public bool IsOccupied => m_Patty != null;
    public bool IsOnHeatSource => m_OnHeatSource || m_HeatSources.Count > 0;

    readonly HashSet<StoveHeatZone> m_HeatSources = new HashSet<StoveHeatZone>();
    BeefPattyCooking m_Patty;
    Rigidbody m_PanRb;
    Collider[] m_PanColliders;
    Collider[] m_PattyColliders;

    float m_FireTimer = 0f;
    bool m_HasIgnited = false;

    void Awake()
    {
        m_PanRb = GetComponent<Rigidbody>();
        m_PanColliders = GetComponentsInChildren<Collider>();
    }

    // Stay also handles releasing a held ingredient while it is already over the pan.
    void OnTriggerStay(Collider other)
    {
        if (IsOccupied || m_PattyAnchor == null || m_LoadingZone == null ||
            !m_LoadingZone.enabled || !m_LoadingZone.bounds.Intersects(other.bounds))
            return;

        var patty = other.GetComponentInParent<BeefPattyCooking>();
        if (patty != null && patty.TryAttachToPan(m_PattyAnchor))
        {
            m_Patty = patty;
            m_FireTimer = 0f;
            m_HasIgnited = false;

            // Stop pan and patty colliders from fighting and launching into the air
            SetPattyCollisionIgnored(m_Patty, true);
            ZeroPanVelocity();

            m_Patty.SetReceivingHeat(isActiveAndEnabled && IsOnHeatSource);
        }
    }

    void Update()
    {
        bool isBurned = m_Patty != null && m_Patty.State == BeefPattyState.Burned;

        // Stop heating and smoking once ignited (and after extinguished) until the burnt patty is removed
        bool shouldHeat = isActiveAndEnabled && IsOnHeatSource && m_Patty != null && !m_HasIgnited;

        if (m_SmokeEffect != null)
            m_SmokeEffect.SetSmoke(shouldHeat, isBurned);

        if (m_Patty == null)
        {
            m_FireTimer = 0f;
            m_HasIgnited = false;
            return;
        }

        if (!m_Patty.transform.IsChildOf(transform))
        {
            SetPattyCollisionIgnored(m_Patty, false);
            m_Patty.SetReceivingHeat(false);
            m_Patty = null;
            m_PattyColliders = null;
            m_FireTimer = 0f;
            m_HasIgnited = false;
            return;
        }

        // Keeps Inspector changes useful when previewing heat in Play mode.
        m_HeatSources.RemoveWhere(source => source == null || !source.isActiveAndEnabled);
        m_Patty.SetReceivingHeat(shouldHeat);

        // Start fire countdown once the patty is already Burned and still on the heat.
        if (!m_HasIgnited && IsOnHeatSource && isBurned)
        {
            m_FireTimer += Time.deltaTime;
            if (m_FireTimer >= m_BurnDelayAfterBurned && m_FirePrefab != null)
            {
                m_HasIgnited = true;
                Vector3 pattyPosition = m_PattyAnchor != null ? m_PattyAnchor.position : transform.position;
                StoveHeatZone burner = FindClosestBurner(pattyPosition);
                Vector3 firePosition = burner != null ? burner.BurnerPosition : pattyPosition;
                Instantiate(m_FirePrefab, firePosition, Quaternion.identity);
                if (burner != null)
                    FireSpreadManager.Instance?.StartSpreading(firePosition, burner.AisleDirection);
            }
        }
        else if (!IsOnHeatSource || !isBurned)
        {
            m_FireTimer = 0f;
        }
    }

    StoveHeatZone FindClosestBurner(Vector3 pattyPosition)
    {
        StoveHeatZone closestBurner = null;
        float closestDistance = float.PositiveInfinity;
        foreach (StoveHeatZone source in m_HeatSources)
        {
            float distance = (source.BurnerPosition - pattyPosition).sqrMagnitude;
            if (distance < closestDistance)
            {
                closestDistance = distance;
                closestBurner = source;
            }
        }
        return closestBurner;
    }

    void SetPattyCollisionIgnored(BeefPattyCooking patty, bool ignore)
    {
        if (patty == null || m_PanColliders == null) return;

        if (ignore)
            m_PattyColliders = patty.GetComponentsInChildren<Collider>();

        if (m_PattyColliders == null) return;

        foreach (Collider panCol in m_PanColliders)
        {
            if (panCol == null || panCol.isTrigger) continue;
            foreach (Collider pattyCol in m_PattyColliders)
            {
                if (pattyCol == null || pattyCol.isTrigger) continue;
                Physics.IgnoreCollision(panCol, pattyCol, ignore);
            }
        }
    }

    void ZeroPanVelocity()
    {
        if (m_PanRb != null && !m_PanRb.isKinematic)
        {
            m_PanRb.linearVelocity = Vector3.zero;
            m_PanRb.angularVelocity = Vector3.zero;
        }
    }

    public void SetOnHeatSource(bool onHeatSource)
    {
        m_OnHeatSource = onHeatSource;
        if (m_Patty != null)
            m_Patty.SetReceivingHeat(isActiveAndEnabled && IsOnHeatSource && !m_HasIgnited);
    }

    public void AddHeatSource(StoveHeatZone source)
    {
        if (source != null)
            m_HeatSources.Add(source);
        if (m_Patty != null)
            m_Patty.SetReceivingHeat(isActiveAndEnabled && IsOnHeatSource && !m_HasIgnited);
    }

    public void RemoveHeatSource(StoveHeatZone source)
    {
        m_HeatSources.Remove(source);
        if (m_Patty != null)
            m_Patty.SetReceivingHeat(isActiveAndEnabled && IsOnHeatSource && !m_HasIgnited);
    }

    void OnEnable()
    {
        if (m_Patty != null)
            m_Patty.SetReceivingHeat(IsOnHeatSource && !m_HasIgnited);
    }

    void OnDisable()
    {
        if (m_SmokeEffect != null)
            m_SmokeEffect.SetSmoke(false, false);
        if (m_Patty != null)
            m_Patty.SetReceivingHeat(false);
        m_FireTimer = 0f;
        m_HasIgnited = false;
    }
}

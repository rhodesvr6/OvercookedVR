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
    float m_FireTimer = 0f;
    bool m_HasIgnited = false;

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
            m_Patty.SetReceivingHeat(isActiveAndEnabled && IsOnHeatSource);
        }
    }

    void Update()
    {
        bool isBurned = m_Patty != null && m_Patty.State == BeefPattyState.Burned;

        if (m_SmokeEffect != null)
            m_SmokeEffect.SetSmoke(isActiveAndEnabled && IsOnHeatSource && m_Patty != null, isBurned);

        if (m_Patty == null)
        {
            m_FireTimer = 0f;
            m_HasIgnited = false;
            return;
        }

        if (!m_Patty.transform.IsChildOf(transform))
        {
            m_Patty.SetReceivingHeat(false);
            m_Patty = null;
            m_FireTimer = 0f;
            m_HasIgnited = false;
            return;
        }

        // Keeps Inspector changes useful when previewing heat in Play mode.
        m_HeatSources.RemoveWhere(source => source == null || !source.isActiveAndEnabled);
        m_Patty.SetReceivingHeat(IsOnHeatSource);

        // Start fire countdown once the patty is already Burned and still on the heat.
        if (!m_HasIgnited && IsOnHeatSource && isBurned)
        {
            m_FireTimer += Time.deltaTime;
            if (m_FireTimer >= m_BurnDelayAfterBurned && m_FirePrefab != null)
            {
                m_HasIgnited = true;
                Vector3 spawnPos = m_PattyAnchor != null ? m_PattyAnchor.position : transform.position;
                Instantiate(m_FirePrefab, spawnPos, Quaternion.identity);
                FireSpreadManager.Instance?.StartSpreading();
            }

        }
        else if (!IsOnHeatSource || !isBurned)
        {
            m_FireTimer = 0f;
        }
    }

    public void SetOnHeatSource(bool onHeatSource)
    {
        m_OnHeatSource = onHeatSource;
        if (m_Patty != null)
            m_Patty.SetReceivingHeat(isActiveAndEnabled && IsOnHeatSource);
    }

    public void AddHeatSource(StoveHeatZone source)
    {
        if (source != null)
            m_HeatSources.Add(source);
        if (m_Patty != null)
            m_Patty.SetReceivingHeat(isActiveAndEnabled && IsOnHeatSource);
    }

    public void RemoveHeatSource(StoveHeatZone source)
    {
        m_HeatSources.Remove(source);
        if (m_Patty != null)
            m_Patty.SetReceivingHeat(isActiveAndEnabled && IsOnHeatSource);
    }

    void OnEnable()
    {
        if (m_Patty != null)
            m_Patty.SetReceivingHeat(IsOnHeatSource);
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
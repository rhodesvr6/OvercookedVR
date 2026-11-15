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

    public BeefPattyCooking Patty => m_Patty;
    public bool IsOccupied => m_Patty != null;
    public bool IsOnHeatSource => m_OnHeatSource || m_HeatSources.Count > 0;
    readonly HashSet<StoveHeatZone> m_HeatSources = new HashSet<StoveHeatZone>();
    BeefPattyCooking m_Patty;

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
            m_Patty.SetReceivingHeat(isActiveAndEnabled && IsOnHeatSource);
        }
    }

    void Update()
    {
        if (m_SmokeEffect != null)
            m_SmokeEffect.SetSmoke(isActiveAndEnabled && IsOnHeatSource && m_Patty != null,
                m_Patty != null && m_Patty.State == BeefPattyState.Burned);
        if (m_Patty == null)
            return;
        if (!m_Patty.transform.IsChildOf(transform))
        {
            m_Patty.SetReceivingHeat(false);
            m_Patty = null;
            return;
        }
        // Keeps Inspector changes useful when previewing heat in Play mode.
        m_HeatSources.RemoveWhere(source => source == null || !source.isActiveAndEnabled);
        m_Patty.SetReceivingHeat(IsOnHeatSource);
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
    }
}

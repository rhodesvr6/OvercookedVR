using System.Collections.Generic;
using UnityEngine;

/// <summary>Supplies heat while a pan's solid collider overlaps this trigger.</summary>
[RequireComponent(typeof(BoxCollider))]
[DisallowMultipleComponent]
public class StoveHeatZone : MonoBehaviour
{
    readonly Dictionary<Collider, BeefPattyPan> m_Contacts = new Dictionary<Collider, BeefPattyPan>();
    readonly List<Collider> m_Expired = new List<Collider>();
    BoxCollider m_Zone;

    public Vector3 BurnerPosition => transform.TransformPoint(m_Zone.center);
    // The stove model faces local -Y because its local Z axis points up.
    public Vector3 AisleDirection => -transform.up;

    void Awake()
    {
        m_Zone = GetComponent<BoxCollider>();
        m_Zone.isTrigger = true;
    }

    void OnTriggerEnter(Collider other) => Register(other);
    void OnTriggerStay(Collider other) => Register(other);

    void Register(Collider other)
    {
        if (!isActiveAndEnabled || other.isTrigger || m_Contacts.ContainsKey(other))
            return;
        var body = other.attachedRigidbody;
        var pan = body != null ? body.GetComponent<BeefPattyPan>() : null;
        if (pan == null)
            return;
        m_Contacts.Add(other, pan);
        pan.AddHeatSource(this);
    }

    void OnTriggerExit(Collider other) => Remove(other);

    void Remove(Collider collider)
    {
        if (!m_Contacts.TryGetValue(collider, out var pan))
            return;
        m_Contacts.Remove(collider);
        if (pan != null && !m_Contacts.ContainsValue(pan))
            pan.RemoveHeatSource(this);
    }

    void FixedUpdate()
    {
        if (!m_Zone.enabled)
        {
            Clear();
            return;
        }
        // Disabled/destroyed colliders do not always receive an exit callback.
        m_Expired.Clear();
        foreach (var contact in m_Contacts)
            if (contact.Key == null || !contact.Key.enabled || !contact.Key.gameObject.activeInHierarchy || contact.Value == null)
                m_Expired.Add(contact.Key);
        foreach (var collider in m_Expired)
            Remove(collider);
    }

    void OnDisable() => Clear();

    void Clear()
    {
        foreach (var pan in m_Contacts.Values)
            if (pan != null)
                pan.RemoveHeatSource(this);
        m_Contacts.Clear();
    }
}

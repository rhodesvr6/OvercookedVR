using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class DishSponge : MonoBehaviour
{
    internal static readonly List<DishSponge> ActiveSponges = new List<DishSponge>();

    [SerializeField] Collider m_ScrubContact;

    internal bool Touches(BoxCollider plate)
    {
        if (m_ScrubContact == null || !m_ScrubContact.enabled)
            return false;

        Transform contact = m_ScrubContact.transform;
        return Physics.ComputePenetration(plate, plate.transform.position, plate.transform.rotation,
            m_ScrubContact, contact.position, contact.rotation, out _, out _);
    }

    void OnEnable() => ActiveSponges.Add(this);
    void OnDisable() => ActiveSponges.Remove(this);
}

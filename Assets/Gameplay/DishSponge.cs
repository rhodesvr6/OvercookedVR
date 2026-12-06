using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

[DisallowMultipleComponent]
[RequireComponent(typeof(XRGrabInteractable))]
public sealed class DishSponge : MonoBehaviour
{
    internal static readonly List<DishSponge> ActiveSponges = new List<DishSponge>();

    [SerializeField] Collider m_ScrubContact;
    XRGrabInteractable m_Grab;

    void Awake() => m_Grab = GetComponent<XRGrabInteractable>();

    internal bool CanScrub(BoxCollider plate)
    {
        if (!isActiveAndEnabled || m_Grab.firstInteractorSelecting is not XRBaseInputInteractor ||
            m_ScrubContact == null || !m_ScrubContact.enabled)
            return false;

        Transform contact = m_ScrubContact.transform;
        return Physics.ComputePenetration(plate, plate.transform.position, plate.transform.rotation,
            m_ScrubContact, contact.position, contact.rotation, out _, out _);
    }

    void OnEnable() => ActiveSponges.Add(this);
    void OnDisable() => ActiveSponges.Remove(this);
}

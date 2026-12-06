using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider), typeof(XRGrabInteractable))]
public sealed class ChoppingKnife : MonoBehaviour
{
    BoxCollider m_KnifeCollider;
    XRGrabInteractable m_Grab;
    XRBaseInputInteractor m_Holder;
    Vector3 m_PreviousPosition;
    float m_SwingSpeed;

    void Awake()
    {
        m_KnifeCollider = GetComponent<BoxCollider>();
        m_Grab = GetComponent<XRGrabInteractable>();
    }

    void FixedUpdate()
    {
        var holder = m_Grab.firstInteractorSelecting as XRBaseInputInteractor;
        Vector3 position = transform.TransformPoint(m_KnifeCollider.center);

        // Instantaneous XR grabs move the transform directly, so Rigidbody velocity can be zero.
        m_SwingSpeed = holder != null && holder == m_Holder
            ? Vector3.Distance(m_PreviousPosition, position) / Time.fixedDeltaTime
            : 0f;
        m_PreviousPosition = position;
        m_Holder = holder;
    }

    void OnDisable()
    {
        m_Holder = null;
        m_SwingSpeed = 0f;
    }

    public bool CanChop(float minimumSpeed)
    {
        return isActiveAndEnabled && m_Holder != null &&
            ReferenceEquals(m_Grab.firstInteractorSelecting, m_Holder) && m_SwingSpeed >= minimumSpeed;
    }
}

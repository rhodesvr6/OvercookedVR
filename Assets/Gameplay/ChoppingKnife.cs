using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider), typeof(XRGrabInteractable))]
public sealed class ChoppingKnife : MonoBehaviour
{
    [SerializeField, Range(0f, 1f)] float m_ChopHapticAmplitude = 0.35f;
    [SerializeField, Min(0f)] float m_ChopHapticDuration = 0.06f;
    [SerializeField] AudioClip[] m_ChopClips;
    [SerializeField, Range(0f, 1f)] float m_ChopVolume = 0.7f;

    AudioSource m_ChopAudio;
    int m_LastChopClip = -1;

    BoxCollider m_KnifeCollider;
    XRGrabInteractable m_Grab;
    IXRSelectInteractor m_Holder;
    Vector3 m_PreviousPosition;
    float m_SwingSpeed;

    void Awake()
    {
        m_KnifeCollider = GetComponent<BoxCollider>();
        m_Grab = GetComponent<XRGrabInteractable>();
        m_ChopAudio = gameObject.AddComponent<AudioSource>();
        m_ChopAudio.playOnAwake = false;
        m_ChopAudio.spatialBlend = 1f;
        m_ChopAudio.dopplerLevel = 0f;
        m_ChopAudio.minDistance = 0.5f;
        m_ChopAudio.maxDistance = 12f;
    }

    void FixedUpdate()
    {
        var holder = KitchenReplication.IsHeld(m_Grab) ? m_Grab.firstInteractorSelecting : null;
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
        if (m_ChopAudio != null)
            m_ChopAudio.Stop();
    }

    public bool CanChop(float minimumSpeed)
    {
        return isActiveAndEnabled && m_Holder != null &&
            ReferenceEquals(m_Grab.firstInteractorSelecting, m_Holder) && m_SwingSpeed >= minimumSpeed;
    }

    public void PlayChopFeedback()
    {
        if (!isActiveAndEnabled)
            return;

        int index = -1;
        if (m_ChopClips != null && m_ChopClips.Length > 0)
        {
            // Avoid repeating the same take on consecutive chops.
            index = m_LastChopClip < 0 || m_ChopClips.Length == 1
                ? Random.Range(0, m_ChopClips.Length)
                : (m_LastChopClip + Random.Range(1, m_ChopClips.Length)) % m_ChopClips.Length;
            m_LastChopClip = index;
        }

        PlayChopFeedback(index, true);
        KitchenReplication.Instance?.SendFeedback(this, KitchenFeedback.Chop, index);
    }

    internal void PlayChopFeedback(int index, bool haptics)
    {
        if (!isActiveAndEnabled)
            return;

        if (m_ChopClips != null && index >= 0 && index < m_ChopClips.Length && m_ChopClips[index] != null)
            m_ChopAudio.PlayOneShot(m_ChopClips[index], m_ChopVolume);

        if (haptics && m_ChopHapticAmplitude > 0f && m_ChopHapticDuration > 0f &&
            m_Grab.firstInteractorSelecting is XRBaseInputInteractor holder)
            holder.SendHapticImpulse(m_ChopHapticAmplitude, m_ChopHapticDuration);
    }
}

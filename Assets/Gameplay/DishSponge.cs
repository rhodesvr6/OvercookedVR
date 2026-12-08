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
    [SerializeField] AudioClip m_ScrubClip;
    [SerializeField, Range(0f, 1f)] float m_ScrubVolume = 0.7f;
    AudioSource m_ScrubAudio;
    float m_LastScrubTime = float.NegativeInfinity;
    [SerializeField, Range(0f, 1f)] float m_ScrubHapticAmplitude = 0.12f;
    [SerializeField, Min(0f)] float m_ScrubHapticDuration = 0.035f;
    [SerializeField, Min(0.05f)] float m_ScrubHapticInterval = 0.12f;
    float m_NextHapticTime;
    XRGrabInteractable m_Grab;

    void Awake()
    {
        m_Grab = GetComponent<XRGrabInteractable>();
        m_ScrubAudio = gameObject.AddComponent<AudioSource>();
        m_ScrubAudio.playOnAwake = false;
        m_ScrubAudio.loop = true;
        m_ScrubAudio.clip = m_ScrubClip;
        m_ScrubAudio.volume = m_ScrubVolume;
        m_ScrubAudio.spatialBlend = 1f;
        m_ScrubAudio.dopplerLevel = 0f;
        m_ScrubAudio.minDistance = 1.5f;
        m_ScrubAudio.maxDistance = 8f;
    }

    void Update()
    {
        // A short grace period bridges frame ordering and small gaps between scrub strokes.
        if (m_ScrubAudio.isPlaying && (Time.time - m_LastScrubTime > 0.08f ||
            m_Grab.firstInteractorSelecting is not XRBaseInputInteractor))
            m_ScrubAudio.Stop();
    }

    internal bool CanScrub(BoxCollider plate)
    {
        if (!isActiveAndEnabled || m_Grab.firstInteractorSelecting is not XRBaseInputInteractor ||
            m_ScrubContact == null || !m_ScrubContact.enabled)
            return false;

        Transform contact = m_ScrubContact.transform;
        return Physics.ComputePenetration(plate, plate.transform.position, plate.transform.rotation,
            m_ScrubContact, contact.position, contact.rotation, out _, out _);
    }

    internal void PlayScrubFeedback()
    {
        if (!isActiveAndEnabled || m_Grab.firstInteractorSelecting is not XRBaseInputInteractor)
            return;
        m_LastScrubTime = Time.time;
        if (m_ScrubAudio.clip != null && !m_ScrubAudio.isPlaying)
            m_ScrubAudio.Play();

        if (!isActiveAndEnabled || Time.time < m_NextHapticTime ||
            m_ScrubHapticAmplitude <= 0f || m_ScrubHapticDuration <= 0f ||
            m_Grab.firstInteractorSelecting is not XRBaseInputInteractor holder)
            return;

        m_NextHapticTime = Time.time + Mathf.Max(0.05f, m_ScrubHapticInterval, m_ScrubHapticDuration);
        holder.SendHapticImpulse(m_ScrubHapticAmplitude, m_ScrubHapticDuration);
    }

    void OnEnable()
    {
        m_NextHapticTime = 0f;
        ActiveSponges.Add(this);
    }
    void OnDisable()
    {
        ActiveSponges.Remove(this);
        m_LastScrubTime = float.NegativeInfinity;
        if (m_ScrubAudio != null)
            m_ScrubAudio.Stop();
    }
}

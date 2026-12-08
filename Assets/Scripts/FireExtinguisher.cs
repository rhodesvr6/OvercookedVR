using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

[RequireComponent(typeof(XRGrabInteractable))]
public class FireExtinguisher : MonoBehaviour
{
    [Header("Nozzle & Spray")]
    [SerializeField] Transform m_NozzlePoint;
    [SerializeField] ParticleSystem m_FoamParticles;
    [SerializeField] float m_SprayRange = 3f;
    [SerializeField] float m_SprayRadius = 0.35f;
    [SerializeField] AudioClip m_SprayClip;
    [SerializeField, Range(0f, 1f)] float m_SprayVolume = 0.5f;
    AudioSource m_SprayAudio;

    XRGrabInteractable m_Grab;
    bool m_IsSpraying;
    internal bool IsSpraying => m_IsSpraying;

    void Awake()
    {
        m_Grab = GetComponent<XRGrabInteractable>();
        m_SprayAudio = gameObject.AddComponent<AudioSource>();
        m_SprayAudio.playOnAwake = false;
        m_SprayAudio.loop = true;
        m_SprayAudio.clip = m_SprayClip;
        m_SprayAudio.volume = m_SprayVolume;
        m_SprayAudio.spatialBlend = 1f;
        m_SprayAudio.dopplerLevel = 0f;
        m_SprayAudio.minDistance = 0.5f;
        m_SprayAudio.maxDistance = 10f;
    }

    void OnEnable()
    {
        m_Grab.activated.AddListener(OnStartSpray);
        m_Grab.deactivated.AddListener(OnStopSpray);
        m_Grab.selectExited.AddListener(OnDropped);
    }

    void OnDisable()
    {
        StopSpray();
        m_Grab.activated.RemoveListener(OnStartSpray);
        m_Grab.deactivated.RemoveListener(OnStopSpray);
        m_Grab.selectExited.RemoveListener(OnDropped);
    }

    void OnStartSpray(ActivateEventArgs args) => SetSpraying(true);

    internal void SetSpraying(bool spraying)
    {
        if (spraying == m_IsSpraying)
            return;
        if (!spraying)
        {
            StopSpray();
            return;
        }
        m_IsSpraying = true;
        if (m_SprayAudio.clip != null)
            m_SprayAudio.Play();
        if (m_FoamParticles != null)
            m_FoamParticles.Play();
    }

    void OnStopSpray(DeactivateEventArgs args)
    {
        StopSpray();
    }

    void OnDropped(SelectExitEventArgs args)
    {
        StopSpray();
    }

    void StopSpray()
    {
        m_IsSpraying = false;
        if (m_SprayAudio != null)
            m_SprayAudio.Stop();
        if (m_FoamParticles != null)
            m_FoamParticles.Stop();
    }

    void Update()
    {
        if (KitchenReplication.IsReplica || !m_IsSpraying || m_NozzlePoint == null)
            return;

        RaycastHit[] hits = Physics.SphereCastAll(
            m_NozzlePoint.position,
            m_SprayRadius,
            m_NozzlePoint.forward,
            m_SprayRange,
            ~0,
            QueryTriggerInteraction.Collide
        );

        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.CompareTag("Fire"))
            {
                KitchenReplication.Extinguish(hit.collider.gameObject);

                if (FireSpreadManager.Instance != null)
                    FireSpreadManager.Instance.StopSpreading();
            }
        }
    }
}

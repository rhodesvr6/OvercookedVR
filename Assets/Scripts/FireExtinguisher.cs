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

    XRGrabInteractable m_Grab;
    bool m_IsSpraying;

    void Awake()
    {
        m_Grab = GetComponent<XRGrabInteractable>();
    }

    void OnEnable()
    {
        m_Grab.activated.AddListener(OnStartSpray);
        m_Grab.deactivated.AddListener(OnStopSpray);
        m_Grab.selectExited.AddListener(OnDropped);
    }

    void OnDisable()
    {
        m_Grab.activated.RemoveListener(OnStartSpray);
        m_Grab.deactivated.RemoveListener(OnStopSpray);
        m_Grab.selectExited.RemoveListener(OnDropped);
    }

    void OnStartSpray(ActivateEventArgs args)
    {
        m_IsSpraying = true;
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
        if (m_FoamParticles != null)
            m_FoamParticles.Stop();
    }

    void Update()
    {
        if (!m_IsSpraying || m_NozzlePoint == null)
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
                hit.collider.gameObject.SetActive(false);

                if (FireSpreadManager.Instance != null)
                    FireSpreadManager.Instance.StopSpreading();
            }
        }
    }
}
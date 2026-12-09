using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public class PlayerFireDisable : MonoBehaviour
{
    [Header("Fire Detection")]
    [SerializeField, Min(0.01f)] float m_FireCheckRadius = 0.24f;
    [SerializeField] float m_TimeToDisable = 2f;

    [Header("Interaction Lock")]
    [SerializeField] InteractionLayerMask m_ExtinguisherOnlyLayer;

    readonly Dictionary<XRBaseInteractor, InteractionLayerMask> m_OriginalLayers =
        new Dictionary<XRBaseInteractor, InteractionLayerMask>();

    float m_FireTimer;
    bool m_IsDisabled;

    void Start()
    {
        foreach (var interactor in GetComponentsInChildren<XRBaseInteractor>(true))
            m_OriginalLayers[interactor] = interactor.interactionLayers;
    }

    void Update()
    {
        var camera = Camera.main;
        Vector3 head = camera != null ? camera.transform.position : transform.position;
        var fireSpread = FireSpreadManager.Instance;
        float floorHeight = fireSpread != null ? fireSpread.GetFloorHeight(transform.position.y) : transform.position.y;
        var feet = new Vector3(head.x, Mathf.Min(head.y, floorHeight + m_FireCheckRadius), head.z);
        bool inFire = IsNearActiveFire(feet, head);

        if (inFire)
        {
            m_FireTimer += Time.deltaTime;
            if (!m_IsDisabled && m_FireTimer >= m_TimeToDisable)
                SetPlayerDisabled(true);
        }
        else
        {
            m_FireTimer = 0f;
            if (m_IsDisabled)
                SetPlayerDisabled(false);
        }
    }

    bool IsNearActiveFire(Vector3 feet, Vector3 head)
    {
        Collider[] hits = Physics.OverlapCapsule(feet, head, m_FireCheckRadius, ~0, QueryTriggerInteraction.Collide);
        foreach (Collider hit in hits)
        {
            if (hit.CompareTag("Fire"))
                return true;
        }
        return false;
    }

    void SetPlayerDisabled(bool disabled)
    {
        m_IsDisabled = disabled;
        Debug.Log(disabled ? "Player DISABLED by fire! Grab the extinguisher or move to safety." : "Player RE-ENABLED in safe area.");

        foreach (var pair in m_OriginalLayers)
        {
            XRBaseInteractor interactor = pair.Key;
            if (interactor == null) continue;

            if (disabled)
            {
                // Drop anything currently held unless it is the fire extinguisher
                if (interactor.hasSelection && interactor.interactionManager != null)
                {
                    var held = interactor.firstInteractableSelected as MonoBehaviour;
                    if (held == null || held.GetComponent<FireExtinguisher>() == null)
                        interactor.interactionManager.CancelInteractorSelection((IXRSelectInteractor)interactor);
                }

                interactor.interactionLayers = m_ExtinguisherOnlyLayer;
            }
            else
            {
                interactor.interactionLayers = pair.Value;
            }
        }
    }
}

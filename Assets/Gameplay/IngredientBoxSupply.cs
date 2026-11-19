using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>Stocks one complete ingredient root and refills after it is carried away.</summary>
public sealed class IngredientBoxSupply : MonoBehaviour
{
    [Tooltip("Assign the complete ingredient container prefab, including its state script and root grab components.")]
    [SerializeField] GameObject m_IngredientPrefab;
    [SerializeField] Transform m_SpawnPoint;
    [SerializeField] IngredientBoxLid m_Lid;
    [Tooltip("Distance in metres the taken ingredient must move before another is supplied.")]
    [Min(0.05f)] [SerializeField] float m_RefillDistance = 0.4f;

    GameObject m_Stock;
    XRGrabInteractable m_Grab;
    Rigidbody m_Body;
    bool m_Taken;
    bool m_OriginalKinematic;
    bool m_OriginalGravity;
    bool m_InvalidSetup;

    void Awake()
    {
        if (m_IngredientPrefab == null)
            return;
        if (m_SpawnPoint == null || m_Lid == null ||
            !m_IngredientPrefab.TryGetComponent<XRGrabInteractable>(out _) ||
            !m_IngredientPrefab.TryGetComponent<Rigidbody>(out _))
        {
            Debug.LogError($"{name}: assign a spawn point, lid, and ingredient prefab with XR Grab Interactable and Rigidbody on its root.", this);
            m_InvalidSetup = true;
            return;
        }
        StockIngredient();
    }

    void Update()
    {
        if (m_InvalidSetup || m_IngredientPrefab == null || m_Lid == null || m_SpawnPoint == null)
            return;

        if (m_Stock == null)
        {
            if (m_Lid.IsFullyOpen)
                StockIngredient();
            return;
        }

        if (!m_Taken && m_Grab.isSelected)
        {
            m_Taken = true;
            m_Body.isKinematic = m_OriginalKinematic;
            m_Body.useGravity = m_OriginalGravity;
        }

        if (m_Taken)
        {
            // Keep tracking the taken item until it clears the pickup area.
            // Closing the lid must never disable or reset an item in the hand.
            if (Vector3.Distance(m_Stock.transform.position, m_SpawnPoint.position) >= m_RefillDistance)
            {
                m_Stock = null;
                m_Grab = null;
                m_Body = null;
            }
            return;
        }

        m_Grab.enabled = m_Lid.IsFullyOpen;
        m_Stock.transform.SetPositionAndRotation(m_SpawnPoint.position, m_SpawnPoint.rotation);
    }

    void StockIngredient()
    {
        // Instantiate the entire root, unparented, preserving the prefab's size.
        // Its own Awake initializes Whole and selects the matching child model.
        m_Stock = Instantiate(m_IngredientPrefab, m_SpawnPoint.position, m_SpawnPoint.rotation);
        m_Grab = m_Stock.GetComponent<XRGrabInteractable>();
        m_Body = m_Stock.GetComponent<Rigidbody>();
        m_OriginalKinematic = m_Body.isKinematic;
        m_OriginalGravity = m_Body.useGravity;
        m_Body.isKinematic = true;
        m_Body.useGravity = false;
        m_Grab.enabled = m_Lid.IsFullyOpen;
        m_Taken = false;
        var body = m_Body;
        var grab = m_Grab;
        bool kinematic = m_OriginalKinematic;
        bool gravity = m_OriginalGravity;
        grab.selectExited.AddListener(_ =>
        {
            if (isActiveAndEnabled)
                StartCoroutine(RestoreReleasedPhysics(body, grab, kinematic, gravity));
        });
    }

    static IEnumerator RestoreReleasedPhysics(Rigidbody body, XRGrabInteractable grab, bool kinematic, bool gravity)
    {
        // XR restores its cached pre-grab physics during its deferred detach.
        yield return null;
        if (body != null && grab != null && !grab.isSelected && grab.enabled)
        {
            body.isKinematic = kinematic;
            body.useGravity = gravity;
        }
    }
}

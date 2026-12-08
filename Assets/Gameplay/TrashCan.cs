using UnityEngine;

/// <summary>Disposes of marked food overlapping the can's trigger box.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider))]
public sealed class TrashCan : MonoBehaviour
{
    [SerializeField] BoxCollider m_SolidBody;
    BoxCollider m_Zone;
    Collider[] m_Hits = new Collider[16];

    void Awake()
    {
        m_Zone = GetComponent<BoxCollider>();
        m_Zone.isTrigger = true;
    }

    void FixedUpdate()
    {
        if (KitchenReplication.IsReplica || !m_Zone.enabled)
            return;

        if (m_SolidBody != null && m_SolidBody.enabled)
        {
            int nearbyCount = FindOverlaps(m_SolidBody, 0.02f);
            for (int i = 0; i < nearbyCount; i++)
            {
                Collider hit = m_Hits[i];
                if (!hit.isTrigger && hit.GetComponentInParent<TrashableFood>() != null)
                    Physics.IgnoreCollision(m_SolidBody, hit);
            }
        }

        // A query also detects stationary and kinematic food without a Rigidbody on the can.
        int count = FindOverlaps(m_Zone);
        for (int i = 0; i < count; i++)
        {
            if (m_Hits[i] == null)
                continue;

            // State visuals can be nested ingredient prefabs. Remove the outer ingredient,
            // while leaving its plate, pan, or controller intact.
            var ingredients = m_Hits[i].GetComponentsInParent<TrashableFood>();
            if (ingredients.Length > 0)
                ingredients[ingredients.Length - 1].Discard();
        }
    }

    int FindOverlaps(BoxCollider box, float padding = 0f)
    {
        Transform boxTransform = box.transform;
        Vector3 halfSize = Vector3.Scale(box.size * 0.5f, boxTransform.lossyScale) + Vector3.one * padding;
        int count;
        do
        {
            count = Physics.OverlapBoxNonAlloc(boxTransform.TransformPoint(box.center), halfSize, m_Hits,
                boxTransform.rotation, Physics.AllLayers, QueryTriggerInteraction.Collide);
            if (count < m_Hits.Length)
                return count;
            System.Array.Resize(ref m_Hits, count * 2);
        } while (true);
    }
}

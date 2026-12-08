using System.Collections.Generic;
using UnityEngine;

/// <summary>Finds ingredients on the board surface, including compound colliders.</summary>
[DisallowMultipleComponent]
public sealed class ChoppingBoard : MonoBehaviour
{
    [SerializeField] BoxCollider m_SurfaceZone;
    Collider[] m_Hits = new Collider[16];
    HashSet<Choppable> m_Previous = new HashSet<Choppable>();
    HashSet<Choppable> m_Current = new HashSet<Choppable>();

    void FixedUpdate()
    {
        if (KitchenReplication.IsReplica)
            return;
        m_Current.Clear();
        if (m_SurfaceZone != null && m_SurfaceZone.enabled)
        {
            Transform zone = m_SurfaceZone.transform;
            int count;
            do
            {
                count = Physics.OverlapBoxNonAlloc(zone.TransformPoint(m_SurfaceZone.center),
                    Vector3.Scale(m_SurfaceZone.size * 0.5f, zone.lossyScale), m_Hits,
                    zone.rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
                if (count < m_Hits.Length)
                    break;
                System.Array.Resize(ref m_Hits, count * 2);
            } while (true);
            for (int i = 0; i < count; i++)
            {
                var ingredient = m_Hits[i].GetComponentInParent<Choppable>();
                if (ingredient == null && m_Hits[i].attachedRigidbody != null)
                    ingredient = m_Hits[i].attachedRigidbody.GetComponentInChildren<Choppable>();
                if (ingredient != null && ingredient.isActiveAndEnabled && m_Current.Add(ingredient))
                    ingredient.SetOnBoard(this, true);
            }
        }
        foreach (var ingredient in m_Previous)
            if (ingredient != null && !m_Current.Contains(ingredient))
                ingredient.SetOnBoard(this, false);
        var previous = m_Previous;
        m_Previous = m_Current;
        m_Current = previous;
    }

    void OnDisable()
    {
        foreach (var ingredient in m_Previous)
            if (ingredient != null)
                ingredient.SetOnBoard(this, false);
        m_Previous.Clear();
    }
}

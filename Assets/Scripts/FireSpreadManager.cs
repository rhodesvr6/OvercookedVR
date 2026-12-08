using System.Collections;
using UnityEngine;

public class FireSpreadManager : MonoBehaviour
{
    public static FireSpreadManager Instance { get; private set; }

    [Header("Spread Settings")]
    [SerializeField] GameObject m_GroundFirePrefab;
    [Min(0.5f)] [SerializeField] float m_SpreadInterval = 5f;
    internal GameObject GroundFirePrefab => m_GroundFirePrefab;

    static readonly Vector2[] s_SpreadOffsets =
    {
        new Vector2(0f, 1.4f),
        new Vector2(-0.65f, 2f),
        new Vector2(0.65f, 2.6f),
        new Vector2(0f, 3.2f)
    };

    void Awake()
    {
        Instance = this;
    }

    public void StartSpreading(Vector3 origin, Vector3 aisleDirection)
    {
        if (!KitchenReplication.IsReplica && m_GroundFirePrefab != null)
            StartCoroutine(SpreadFireRoutine(origin, aisleDirection));
    }

    public void StopSpreading()
    {
        StopAllCoroutines();
    }

    IEnumerator SpreadFireRoutine(Vector3 origin, Vector3 aisleDirection)
    {
        Vector3 forward = Vector3.ProjectOnPlane(aisleDirection, Vector3.up).normalized;
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        var wait = new WaitForSeconds(m_SpreadInterval);
        foreach (Vector2 offset in s_SpreadOffsets)
        {
            yield return wait;

            Vector3 position = origin + right * offset.x + forward * offset.y;
            if (Physics.Raycast(position, Vector3.down, out RaycastHit surface, 3f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                KitchenReplication.Spawn(m_GroundFirePrefab, surface.point + Vector3.up * 0.05f, Quaternion.identity, transform);
            }
        }
    }
}

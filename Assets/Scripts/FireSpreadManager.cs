using System.Collections;
using UnityEngine;

public class FireSpreadManager : MonoBehaviour
{
    public static FireSpreadManager Instance { get; private set; }

    [Header("Spread Settings")]
    [SerializeField] GameObject m_GroundFirePrefab;
    [SerializeField] Transform m_RoomRoot;
    [SerializeField] Collider m_FloorCollider;
    [SerializeField] Renderer m_FloorVisual;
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

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    internal static void SpawnFire(GameObject prefab, Vector3 position)
    {
        Transform room = Instance != null ? Instance.m_RoomRoot : null;
        var fire = KitchenReplication.Spawn(prefab, position, Quaternion.identity, room);
        fire.transform.localScale = prefab.transform.localScale;
    }

    internal float GetFloorHeight(float fallback)
    {
        if (m_FloorVisual != null)
            return m_FloorVisual.bounds.max.y;
        return m_FloorCollider != null ? m_FloorCollider.bounds.max.y : fallback;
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

            Vector3 step = right * offset.x + forward * offset.y;
            if (m_RoomRoot != null)
                step = m_RoomRoot.TransformVector(m_RoomRoot.InverseTransformDirection(step));
            Vector3 position = origin + step;
            if (m_FloorVisual != null)
            {
                Bounds floor = m_FloorVisual.bounds;
                if (!floor.Contains(new Vector3(position.x, floor.center.y, position.z)))
                    continue;
            }
            if (Physics.Raycast(position, Vector3.down, out RaycastHit surface, 3f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                (m_FloorCollider == null || surface.collider == m_FloorCollider))
            {
                float clearance = m_RoomRoot != null ? 0.05f * m_RoomRoot.lossyScale.y : 0.05f;
                Vector3 firePosition = surface.point;
                firePosition.y = GetFloorHeight(firePosition.y) + clearance;
                SpawnFire(m_GroundFirePrefab, firePosition);
            }
        }
    }
}

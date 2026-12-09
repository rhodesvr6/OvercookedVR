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
        if (m_RoomRoot != null)
        {
            forward = m_RoomRoot.TransformVector(m_RoomRoot.InverseTransformDirection(forward));
            right = m_RoomRoot.TransformVector(m_RoomRoot.InverseTransformDirection(right));
        }

        float verticalScale = m_RoomRoot != null ? Mathf.Abs(m_RoomRoot.lossyScale.y) : 1f;
        var wait = new WaitForSeconds(m_SpreadInterval);
        foreach (Vector2 offset in s_SpreadOffsets)
        {
            yield return wait;

            // If the default spot is occupied, look a little farther into the aisle.
            for (int attempt = 0; attempt < 3; attempt++)
            {
                Vector3 position = origin + right * offset.x + forward * (offset.y + attempt * 0.8f);
                if (TryPlaceOnFloor(position, verticalScale, out var firePosition))
                {
                    SpawnFire(m_GroundFirePrefab, firePosition);
                    break;
                }
            }
        }
    }

    bool TryPlaceOnFloor(Vector3 position, float verticalScale, out Vector3 firePosition)
    {
        firePosition = position;
        if (m_FloorVisual != null)
        {
            // The room's visible floor sits above the collision plane. Check clearance at
            // the flame instead of casting from the burner through countertops and props.
            Bounds floor = m_FloorVisual.bounds;
            if (!floor.Contains(new Vector3(position.x, floor.center.y, position.z)))
                return false;
            firePosition = new Vector3(position.x, floor.max.y, position.z);
        }
        else
        {
            var ray = new Ray(position, Vector3.down);
            bool hitFloor = m_FloorCollider != null
                ? m_FloorCollider.Raycast(ray, out RaycastHit hit, 3f)
                : Physics.Raycast(ray, out hit, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (!hitFloor)
                return false;
            firePosition = hit.point;
        }

        firePosition += Vector3.up * (0.05f * verticalScale);
        float clearanceRadius = 0.25f * verticalScale;
        return !Physics.CheckSphere(firePosition + Vector3.up * clearanceRadius, clearanceRadius,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }
}

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider))]
public sealed class WashableDish : MonoBehaviour
{
    internal const float PlateTransferCooldown = 0.5f;

    [Tooltip("Check to soil this dish. This also works in Play mode.")]
    [SerializeField] bool m_IsDirty;
    [SerializeField] Renderer m_DishRenderer;
    [SerializeField] Material m_DirtyMaterial;
    [Tooltip("Cumulative scrubbing distance in meters.")]
    [SerializeField, Min(0.01f)] float m_RequiredDistance = 3f;
    [Tooltip("Ignore relative movement smaller than this many meters per frame.")]
    [SerializeField, Min(0f)] float m_JitterThreshold = 0.002f;

    public bool IsDirty => m_IsDirty;
    public bool CanAcceptFood => !IsDirty;
    public float CleaningProgress => IsDirty ? Mathf.Clamp01(m_Distance / m_RequiredDistance) : 1f;
    internal bool IsHeld => KitchenReplication.IsHeld(m_Grab);
    internal bool HasPlatedFood => m_PlacedFood.Count > 0;

    Collider[] m_FoodHits = new Collider[16];
    readonly List<PlatedFood> m_PlacedFood = new List<PlatedFood>();
    int m_FoodHitCount;
    Vector3 FoodSurface => transform.TransformPoint(m_Plate.center + Vector3.forward * (m_Plate.size.z * 0.5f));
    BoxCollider m_Plate;
    XRGrabInteractable m_Grab;
    Material m_CleanMaterial;
    bool m_AppliedDirty;
    float m_Distance;
    DishSponge m_PreviousSponge;
    Vector3 m_PreviousPosition;
    RectTransform m_ProgressBar;
    RectTransform m_ProgressFill;

    void Awake()
    {
        m_Plate = GetComponent<BoxCollider>();
        m_Grab = GetComponent<XRGrabInteractable>();
        m_CleanMaterial = m_DishRenderer != null ? m_DishRenderer.sharedMaterial : null;
        ApplyDirtyState();
    }

    public void SetDirty(bool dirty)
    {
        m_IsDirty = dirty;
        if (m_Plate != null && m_AppliedDirty != dirty)
            ApplyDirtyState();
    }

    internal void ApplyReplicaState(bool dirty, float progress)
    {
        SetDirty(dirty);
        m_Distance = progress * m_RequiredDistance;
        if (dirty && progress > 0f && isActiveAndEnabled)
            ShowProgress();
    }

    internal void AddPlatedFood(PlatedFood food) => m_PlacedFood.Add(food);

    internal void RemovePlatedFood(PlatedFood food) => m_PlacedFood.Remove(food);

    internal bool TakeFoodForServing(List<IngredientKind> ingredients) => RemoveFood(ingredients);

    internal void DiscardFood() => RemoveFood(null);

    bool RemoveFood(List<IngredientKind> ingredients)
    {
        bool recognized = true;
        for (int i = m_PlacedFood.Count - 1; i >= 0; i--)
        {
            PlatedFood food = m_PlacedFood[i];
            if (food == null)
                continue;

            if (ingredients != null && !food.AddIngredientsForServing(ingredients))
                recognized = false;
            food.gameObject.SetActive(false);
            Destroy(food.gameObject);
        }
        m_PlacedFood.Clear();
        return recognized;
    }

    void ApplyDirtyState()
    {
        m_AppliedDirty = m_IsDirty;
        m_Distance = 0f;
        m_PreviousSponge = null;
        if (m_DishRenderer != null)
            m_DishRenderer.sharedMaterial = m_IsDirty && m_DirtyMaterial != null ? m_DirtyMaterial : m_CleanMaterial;
        if (m_ProgressBar != null)
            m_ProgressBar.gameObject.SetActive(false);
    }

    void OnDisable()
    {
        m_PreviousSponge = null;
        if (m_ProgressBar != null)
            m_ProgressBar.gameObject.SetActive(false);
    }

    void LateUpdate()
    {
        if (KitchenReplication.IsReplica)
            return;
        // Inspector edits update the serialized field directly.
        if (m_IsDirty != m_AppliedDirty)
            ApplyDirtyState();
        if (!IsDirty)
            return;

        DishSponge sponge = FindTouchingSponge();
        if (sponge != null)
        {
            Vector3 position = transform.InverseTransformPoint(sponge.transform.position);
            if (sponge == m_PreviousSponge)
            {
                Vector3 relativeDelta = Vector3.Scale(position - m_PreviousPosition, transform.lossyScale);
                float distance = relativeDelta.magnitude;
                if (distance > m_JitterThreshold)
                {
                    m_Distance += distance;
                    sponge.PlayScrubFeedback();
                }
            }
            m_PreviousPosition = position;
        }
        m_PreviousSponge = sponge;

        if (CleaningProgress >= 1f)
            SetDirty(false);
        else if (sponge != null || m_Distance > 0f)
            ShowProgress();
        else if (m_ProgressBar != null)
            m_ProgressBar.gameObject.SetActive(false);
    }

    DishSponge FindTouchingSponge()
    {
        if (!m_Plate.enabled)
            return null;
        if (m_PreviousSponge != null && m_PreviousSponge.CanScrub(m_Plate))
            return m_PreviousSponge;

        foreach (DishSponge sponge in DishSponge.ActiveSponges)
            if (sponge.CanScrub(m_Plate))
                return sponge;
        return null;
    }

    void FixedUpdate()
    {
        if (KitchenReplication.IsReplica)
            return;
        m_FoodHitCount = 0;
        if (!m_Plate.enabled)
            return;

        // Local +Z is the serving side of the plate.
        Vector3 surface = FoodSurface;
        Vector3 normal = transform.forward;
        Vector3 halfSize = Vector3.Scale(m_Plate.size * 0.5f, transform.lossyScale);
        halfSize.z = 0.04f;
        int count;
        do
        {
            count = Physics.OverlapBoxNonAlloc(surface + normal * 0.02f, halfSize, m_FoodHits,
                transform.rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count == m_FoodHits.Length)
                System.Array.Resize(ref m_FoodHits, count * 2);
            else
                break;
        } while (true);

        m_FoodHitCount = count;
        for (int i = 0; i < count; i++)
        {
            Collider hit = m_FoodHits[i];
            Rigidbody food = hit.attachedRigidbody;
            if (food == null)
                continue;

            var patty = food.GetComponentInParent<BeefPattyCooking>();
            if (patty != null ? patty.State != BeefPattyState.Cooked : !food.CompareTag("Food"))
                continue;

            Bounds bounds = hit.bounds;
            float centerHeight = Vector3.Dot(bounds.center - surface, normal);
            if (centerHeight < 0f)
                continue;

            if (CanAcceptFood)
            {
                // Use the contacting collider's bottom to settle the food on the surface.
                float offset = FoodHalfThickness(hit, normal) - centerHeight;
                if (patty != null && patty.CanTransferToPlateOrBun)
                    patty.ReleaseCookedPatty();
                if (food.isKinematic && (!food.TryGetComponent(out XRGrabInteractable grab) || !grab.isSelected))
                    continue;
                if (!food.TryGetComponent(out PlatedFood plating))
                    plating = food.gameObject.AddComponent<PlatedFood>();
                plating.TryPlate(this, normal * offset);
            }
            else
            {
                RejectFood(food);
            }
        }
    }

    internal bool IsTouchingFood(Rigidbody food)
    {
        if (!isActiveAndEnabled)
            return false;
        for (int i = 0; i < m_FoodHitCount; i++)
            if (m_FoodHits[i] != null && m_FoodHits[i].attachedRigidbody == food)
                return true;
        return false;
    }

    static float FoodHalfThickness(Collider collider, Vector3 normal)
    {
        if (collider is BoxCollider box)
        {
            Transform boxTransform = box.transform;
            Vector3 halfSize = Vector3.Scale(box.size * 0.5f, boxTransform.lossyScale);
            Vector3 localNormal = boxTransform.InverseTransformDirection(normal);
            return halfSize.x * Mathf.Abs(localNormal.x) +
                halfSize.y * Mathf.Abs(localNormal.y) +
                halfSize.z * Mathf.Abs(localNormal.z);
        }

        Vector3 absoluteNormal = new Vector3(Mathf.Abs(normal.x), Mathf.Abs(normal.y), Mathf.Abs(normal.z));
        return Vector3.Dot(collider.bounds.extents, absoluteNormal);
    }

    internal void RejectFood(Rigidbody food)
    {
        if (food.isKinematic || (food.TryGetComponent(out XRGrabInteractable grab) && grab.isSelected))
            return;

        Vector3 normal = transform.forward;
        Vector3 outward = Vector3.ProjectOnPlane(food.worldCenterOfMass - FoodSurface, normal);
        outward = outward.sqrMagnitude > 0.0001f ? outward.normalized : transform.right;
        Vector3 velocity = food.linearVelocity;
        Vector3 reject = outward * Mathf.Max(0f, 1.8f - Vector3.Dot(velocity, outward));
        reject += normal * Mathf.Max(0f, 1.65f - Vector3.Dot(velocity, normal));
        food.linearVelocity = velocity + reject;
    }
    void ShowProgress()
    {
        if (m_ProgressBar == null)
            CreateProgressBar();

        m_ProgressFill.anchorMax = new Vector2(CleaningProgress, 1f);
        Vector3 position = m_Plate.bounds.center + Vector3.up * (m_Plate.bounds.extents.y + 0.16f);
        Camera camera = Camera.main;
        Quaternion rotation = camera != null
            ? Quaternion.LookRotation(position - camera.transform.position, camera.transform.up)
            : Quaternion.identity;
        m_ProgressBar.SetPositionAndRotation(position, rotation);
        m_ProgressBar.gameObject.SetActive(true);
    }

    void CreateProgressBar()
    {
        var bar = new GameObject("Wash Progress", typeof(RectTransform), typeof(Canvas));
        m_ProgressBar = (RectTransform)bar.transform;
        m_ProgressBar.SetParent(transform, false);
        m_ProgressBar.sizeDelta = new Vector2(160f, 16f);
        m_ProgressBar.localScale = new Vector3(0.002f / transform.lossyScale.x,
            0.002f / transform.lossyScale.y, 0.002f / transform.lossyScale.z);
        bar.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        RectTransform background = AddBarImage(m_ProgressBar, "Background", new Color(0.06f, 0.08f, 0.11f), 0f);
        var track = new GameObject("Track", typeof(RectTransform));
        var trackRect = (RectTransform)track.transform;
        StretchRect(trackRect, background, 2f);
        m_ProgressFill = AddBarImage(trackRect, "Fill", new Color(0.23f, 0.9f, 0.72f), 0f);
    }

    static RectTransform AddBarImage(RectTransform parent, string label, Color color, float inset)
    {
        var graphic = new GameObject(label, typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)graphic.transform;
        StretchRect(rect, parent, inset);
        Image image = graphic.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return rect;
    }

    static void StretchRect(RectTransform rect, RectTransform parent, float inset)
    {
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(inset, inset);
        rect.offsetMax = -rect.offsetMin;
    }
}

using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider))]
public sealed class ServingConveyor : MonoBehaviour
{
    const float ReturnDelay = 10f;
    const float StackGap = 0.002f;
    static readonly Quaternion PlateRotation = Quaternion.Euler(-90f, 0f, 0f);

    [SerializeField] CustomerOrders m_Orders;
    [SerializeField] Transform m_ReturnTable;
    [SerializeField] AudioClip m_OrderSuccessClip;
    [SerializeField] AudioClip m_OrderErrorClip;
    [SerializeField, Range(0f, 1f)] float m_OrderVolume = 0.7f;
    AudioSource m_OrderAudio;

    readonly List<IngredientKind> m_ServedIngredients = new List<IngredientKind>();
    readonly List<StackedPlate> m_ReturnStack = new List<StackedPlate>();
    readonly List<Collider> m_DepartingPlates = new List<Collider>();
    BoxCollider m_ServingZone;
    Collider m_TableSurface;

    readonly struct StackedPlate
    {
        public readonly Rigidbody Body;
        public readonly Collider Base;
        public readonly RigidbodyConstraints OriginalConstraints;
        public readonly float Bottom;
        public readonly float Top;

        public StackedPlate(Rigidbody body, Collider plateBase)
        {
            Body = body;
            Base = plateBase;
            OriginalConstraints = body.constraints;
            // With the dish face up, its local +Z points along world +Y.
            float scale = body.transform.lossyScale.z;
            var box = plateBase as BoxCollider;
            Bottom = box != null ? (box.center.z - box.size.z * 0.5f) * scale : -0.04f;
            Top = box != null ? (box.center.z + box.size.z * 0.5f) * scale : 0.04f;
        }
    }

    void Awake()
    {
        m_ServingZone = GetComponent<BoxCollider>();
        m_TableSurface = m_ReturnTable != null ? m_ReturnTable.GetComponent<Collider>() : null;
        m_OrderAudio = gameObject.AddComponent<AudioSource>();
        m_OrderAudio.playOnAwake = false;
        m_OrderAudio.spatialBlend = 0f;
        m_OrderAudio.priority = 64;
    }

    void OnTriggerStay(Collider other)
    {
        if (KitchenReplication.IsReplica)
            return;
        Rigidbody body = other.attachedRigidbody;
        if (m_TableSurface == null || other.isTrigger || body == null ||
            !body.TryGetComponent(out WashableDish dish) || !dish.isActiveAndEnabled || dish.IsDirty ||
            (body.TryGetComponent(out XRGrabInteractable grab) && grab.isSelected))
            return;

        Vector3 plateCenter = transform.InverseTransformPoint(other.bounds.center);
        if (!new Bounds(m_ServingZone.center, m_ServingZone.size).Contains(plateCenter))
            return;

        var plate = dish.GetComponent<PlateController>();
        if (!dish.HasPlatedFood && (plate == null || !plate.HasFood))
            return;

        m_ServedIngredients.Clear();
        if (plate != null)
            plate.TakeFoodForServing(m_ServedIngredients);
        bool foodRecognized = dish.TakeFoodForServing(m_ServedIngredients);
        if (m_Orders != null)
        {
            bool accepted = foodRecognized && m_Orders.TryServe(m_ServedIngredients);
            PlayOrderFeedback(accepted);
            KitchenReplication.Instance?.SendFeedback(this, KitchenFeedback.Order, accepted ? 1 : 0);
        }

        dish.SetDirty(true);
        dish.gameObject.SetActive(false);
        StartCoroutine(ReturnPlate(dish, new StackedPlate(body, other)));
    }

    internal void PlayOrderFeedback(bool accepted)
    {
        AudioClip clip = accepted ? m_OrderSuccessClip : m_OrderErrorClip;
        if (isActiveAndEnabled && clip != null)
            m_OrderAudio.PlayOneShot(clip, m_OrderVolume);
    }

    IEnumerator ReturnPlate(WashableDish dish, StackedPlate plate)
    {
        yield return new WaitForSeconds(ReturnDelay);
        if (dish == null)
            yield break;

        m_ReturnStack.RemoveAll(entry => entry.Body == null);
        Vector3 position = FindReturnSurface();
        if (m_ReturnStack.Count > 0)
        {
            var top = m_ReturnStack[m_ReturnStack.Count - 1];
            position.y = Mathf.Max(position.y, top.Body.position.y + top.Top);
        }

        // Keep returned plates settled until grabbed. XR keeps their original rigidbody mode.
        plate.Body.constraints = RigidbodyConstraints.FreezeAll;
        PositionPlate(plate, position);
        m_ReturnStack.Add(plate);
        if (plate.Body.TryGetComponent(out XRGrabInteractable grab))
            grab.selectEntered.AddListener(OnStackedPlateGrabbed);
        dish.gameObject.SetActive(true);
        if (!plate.Body.isKinematic)
        {
            plate.Body.linearVelocity = Vector3.zero;
            plate.Body.angularVelocity = Vector3.zero;
        }
    }

    Vector3 FindReturnSurface()
    {
        Physics.SyncTransforms();
        Bounds table = m_TableSurface.bounds;
        Vector3 position = new Vector3(table.center.x, table.max.y, table.center.z);
        const float stackCheckHeight = 1f;
        foreach (var hit in Physics.RaycastAll(position + Vector3.up * stackCheckHeight, Vector3.down,
            stackCheckHeight + 0.01f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.rigidbody == null || !m_ReturnStack.Exists(entry => entry.Body == hit.rigidbody))
                position.y = Mathf.Max(position.y, hit.point.y);
        }
        return position;
    }

    static void PositionPlate(StackedPlate plate, Vector3 surface)
    {
        surface.y += StackGap - plate.Bottom;
        plate.Body.transform.SetPositionAndRotation(surface, PlateRotation);
        plate.Body.position = surface;
        plate.Body.rotation = PlateRotation;
    }

    void OnStackedPlateGrabbed(SelectEnterEventArgs args)
    {
        Rigidbody body = args.interactableObject.transform.GetComponent<Rigidbody>();
        int index = m_ReturnStack.FindIndex(entry => entry.Body == body);
        if (index < 0)
            return;

        var plate = m_ReturnStack[index];
        m_ReturnStack.RemoveAt(index);
        ReleaseStackedPlate(plate);
        if (index < m_ReturnStack.Count)
            m_DepartingPlates.Add(plate.Base);
    }

    void FixedUpdate()
    {
        if (m_DepartingPlates.Count == 0)
            return;

        Bounds table = m_TableSurface.bounds;
        var column = new Bounds(new Vector3(table.center.x, table.max.y, table.center.z), Vector3.zero);
        foreach (var plate in m_ReturnStack)
            if (plate.Base != null)
                column.Encapsulate(plate.Base.bounds);

        // Wait for a plate taken from underneath to clear the space the rest of the stack will occupy.
        m_DepartingPlates.RemoveAll(plate => plate == null || !plate.enabled || !plate.gameObject.activeInHierarchy ||
            !column.Intersects(plate.bounds));
        if (m_DepartingPlates.Count > 0)
            return;

        Vector3 surface = FindReturnSurface();
        foreach (var plate in m_ReturnStack)
        {
            if (plate.Body == null)
                continue;
            PositionPlate(plate, surface);
            surface.y = plate.Body.position.y + plate.Top;
        }
    }

    void OnDisable()
    {
        if (m_OrderAudio != null)
            m_OrderAudio.Stop();
        foreach (var plate in m_ReturnStack)
            ReleaseStackedPlate(plate);
        m_ReturnStack.Clear();
        m_DepartingPlates.Clear();
    }

    void ReleaseStackedPlate(StackedPlate plate)
    {
        if (plate.Body == null)
            return;
        plate.Body.constraints = plate.OriginalConstraints;
        if (plate.Body.TryGetComponent(out XRGrabInteractable grab))
            grab.selectEntered.RemoveListener(OnStackedPlateGrabbed);
    }
}

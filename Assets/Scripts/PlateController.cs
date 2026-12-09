using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class PlateController : MonoBehaviour
{
    [Header("Burger Visuals (Children of this Plate)")]
    [SerializeField] GameObject m_BunVisual;
    [SerializeField] GameObject m_PattyVisual;
    [SerializeField] GameObject m_CheeseVisual;
    [SerializeField] GameObject m_TomatoVisual;

    readonly HashSet<IngredientKind> m_Ingredients = new HashSet<IngredientKind>();
    readonly Dictionary<PlateController, PlateContact> m_PlateContacts = new Dictionary<PlateController, PlateContact>();
    readonly List<PlateController> m_ExpiredContacts = new List<PlateController>();
    XRGrabInteractable m_Grab;
    WashableDish m_WashableDish;
    double m_NextTransferTime;

    struct PlateContact
    {
        public double LastSeen;
        public bool Transferred;
    }

    bool CanAcceptFood => m_WashableDish == null || m_WashableDish.CanAcceptFood;
    internal bool HasFood => m_Ingredients.Count > 0;
    bool IsHeld => KitchenReplication.IsHeld(m_Grab);
    internal int ReplicaIngredients
    {
        get => KitchenIngredientLayers.Encode(m_Ingredients);
        set
        {
            if (value == ReplicaIngredients)
                return;
            KitchenIngredientLayers.Apply(value, m_Ingredients);
            RefreshVisuals();
        }
    }

    void Awake()
    {
        m_Grab = GetComponent<XRGrabInteractable>();
        m_WashableDish = GetComponent<WashableDish>();
        RefreshVisuals();
    }

    void OnTriggerEnter(Collider other)
    {
        if (KitchenReplication.IsReplica)
            return;
        var otherPlate = other.GetComponentInParent<PlateController>();
        if (otherPlate != null)
        {
            TryTransferWith(otherPlate);
            return;
        }

        var body = other.attachedRigidbody;
        if (body != null && body.TryGetComponent(out PlatedFood plating) && !plating.CanBeAssembledOn(m_WashableDish))
            return;

        // 1. Check for a BunContainer (which may already hold patty/cheese/tomato)
        BunAssembler bun = other.GetComponentInParent<BunAssembler>();
        if (bun != null)
        {
            HashSet<IngredientKind> bunItems = bun.GetIngredients();
            if (CanAcceptAll(bunItems))
            {
                foreach (IngredientKind item in bunItems)
                    m_Ingredients.Add(item);

                RefreshVisuals();
                Destroy(bun.gameObject);
            }
            return;
        }

        // 2. Check for a single ready ingredient (cooked patty, chopped cheese, sliced tomato)
        IngredientType food = other.GetComponentInParent<IngredientType>();
        if (food != null && food.IsReady())
        {
            if (TryAddIngredient(food.type))
                Destroy(food.gameObject);
            return;
        }
    }

    void OnTriggerStay(Collider other) => TryTransferWith(other.GetComponentInParent<PlateController>());

    void TryTransferWith(PlateController otherPlate)
    {
        // One plate tracks each pair. Several collider pairs can report the same contact.
        if (KitchenReplication.IsReplica || otherPlate == null || GetInstanceID() >= otherPlate.GetInstanceID() ||
            !isActiveAndEnabled || !otherPlate.isActiveAndEnabled)
            return;

        m_PlateContacts.TryGetValue(otherPlate, out PlateContact contact);
        double now = Time.fixedTimeAsDouble;
        contact.LastSeen = now;
        if (!contact.Transferred)
        {
            PlateController source = FindTransferSource(otherPlate);
            if (source != null && now >= source.m_NextTransferTime)
            {
                source.TransferTo(source == this ? otherPlate : this);
                contact.Transferred = true;
            }
        }
        m_PlateContacts[otherPlate] = contact;
    }

    PlateController FindTransferSource(PlateController otherPlate)
    {
        bool held = IsHeld;
        if (!held && !otherPlate.IsHeld)
            return null;

        // A held plate pours its food, or scoops from the other plate when empty.
        PlateController source = m_Ingredients.Count > 0 && (held || otherPlate.m_Ingredients.Count == 0)
            ? this : otherPlate;
        PlateController target = source == this ? otherPlate : this;
        return source.m_Ingredients.Count > 0 && target.CanAcceptAll(source.m_Ingredients) ? source : null;
    }

    void FixedUpdate()
    {
        m_ExpiredContacts.Clear();
        double oldestContact = Time.fixedTimeAsDouble - Time.fixedDeltaTime * 1.5;
        foreach (var contact in m_PlateContacts)
            if (contact.Key == null || contact.Value.LastSeen < oldestContact)
                m_ExpiredContacts.Add(contact.Key);
        foreach (var plate in m_ExpiredContacts)
            m_PlateContacts.Remove(plate);
    }

    void OnDisable()
    {
        m_PlateContacts.Clear();
        m_ExpiredContacts.Clear();
    }

    public bool TryAddIngredient(IngredientKind type)
    {
        if (!CanAcceptFood || !m_Ingredients.Add(type))
            return false;

        RefreshVisuals();
        return true;
    }

    internal void TakeFoodForServing(List<IngredientKind> ingredients)
    {
        ingredients.AddRange(m_Ingredients);
        ClearFood();
    }

    internal void ClearFood()
    {
        m_Ingredients.Clear();
        m_NextTransferTime = 0;
        RefreshVisuals();
    }

    public bool CanAcceptAll(HashSet<IngredientKind> incoming)
    {
        if (!CanAcceptFood)
            return false;

        foreach (IngredientKind item in incoming)
        {
            if (m_Ingredients.Contains(item))
                return false; // Duplicate ingredient, cannot merge
        }
        return true;
    }

    void TransferTo(PlateController targetPlate)
    {
        targetPlate.m_Ingredients.UnionWith(m_Ingredients);
        targetPlate.m_NextTransferTime = Time.fixedTimeAsDouble + WashableDish.PlateTransferCooldown;
        m_Ingredients.Clear();
        targetPlate.RefreshVisuals();
        RefreshVisuals();
    }

    void RefreshVisuals()
    {
        if (m_BunVisual != null) m_BunVisual.SetActive(m_Ingredients.Contains(IngredientKind.Bun));
        if (m_PattyVisual != null) m_PattyVisual.SetActive(m_Ingredients.Contains(IngredientKind.CookedPatty));
        if (m_CheeseVisual != null) m_CheeseVisual.SetActive(m_Ingredients.Contains(IngredientKind.ChoppedCheese));
        if (m_TomatoVisual != null) m_TomatoVisual.SetActive(m_Ingredients.Contains(IngredientKind.SlicedTomato));
    }

    public bool HasFullBurger()
    {
        return m_Ingredients.Contains(IngredientKind.Bun) &&
               m_Ingredients.Contains(IngredientKind.CookedPatty);
    }
}

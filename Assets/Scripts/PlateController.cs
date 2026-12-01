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
    XRGrabInteractable m_Grab;
    WashableDish m_WashableDish;

    bool CanAcceptFood => m_WashableDish == null || m_WashableDish.CanAcceptFood;

    void Awake()
    {
        m_Grab = GetComponent<XRGrabInteractable>();
        m_WashableDish = GetComponent<WashableDish>();
        RefreshVisuals();
    }

    void OnTriggerEnter(Collider other)
    {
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

        // 3. Check for plate-to-plate transfer/merge (held plate transfers to touched plate)
        PlateController otherPlate = other.GetComponentInParent<PlateController>();
        if (otherPlate != null && otherPlate != this)
        {
            Debug.Log($"[Plate] {name} touched {otherPlate.name} | Held: {m_Grab != null && m_Grab.isSelected} | Items: {m_Ingredients.Count}");

            bool thisHeld = m_Grab != null && m_Grab.isSelected;
            bool otherHeld = otherPlate.m_Grab != null && otherPlate.m_Grab.isSelected;

            if (thisHeld && m_Ingredients.Count > 0)
            {
                // Held plate pours its food onto the touched plate
                TryTransferTo(otherPlate);
            }
            else if (thisHeld && m_Ingredients.Count == 0 && otherPlate.m_Ingredients.Count > 0)
            {
                // Empty held plate scoops food off the touched plate
                otherPlate.TryTransferTo(this);
            }
            else if (!thisHeld && !otherHeld && m_Ingredients.Count > 0 && GetInstanceID() < otherPlate.GetInstanceID())
            {
                // Dropped plate merges cleanly (InstanceID prevents both firing at once)
                TryTransferTo(otherPlate);
            }
        }
    }

    public bool TryAddIngredient(IngredientKind type)
    {
        if (!CanAcceptFood || !m_Ingredients.Add(type))
            return false;

        RefreshVisuals();
        return true;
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

    void TryTransferTo(PlateController targetPlate)
    {
        if (!targetPlate.CanAcceptAll(m_Ingredients))
            return;

        foreach (IngredientKind item in m_Ingredients)
            targetPlate.TryAddIngredient(item);

        m_Ingredients.Clear();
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

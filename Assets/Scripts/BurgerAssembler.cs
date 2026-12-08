using System.Collections.Generic;
using UnityEngine;

public class BunAssembler : MonoBehaviour
{
    [Header("Hidden Layer Visuals (Children of BunContainer)")]
    [SerializeField] GameObject m_PattyVisual;
    [SerializeField] GameObject m_CheeseVisual;
    [SerializeField] GameObject m_TomatoVisual;

    readonly HashSet<IngredientKind> m_Ingredients = new HashSet<IngredientKind> { IngredientKind.Bun };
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
        RefreshVisuals();
    }

    void OnTriggerEnter(Collider other)
    {
        if (KitchenReplication.IsReplica)
            return;
        IngredientType food = other.GetComponentInParent<IngredientType>();
        if (food == null || !food.IsReady())
            return;

        if (food.type == IngredientKind.Bun || m_Ingredients.Contains(food.type))
            return;

        m_Ingredients.Add(food.type);
        RefreshVisuals();
        Destroy(food.gameObject);
    }

    void RefreshVisuals()
    {
        if (m_PattyVisual != null) m_PattyVisual.SetActive(m_Ingredients.Contains(IngredientKind.CookedPatty));
        if (m_CheeseVisual != null) m_CheeseVisual.SetActive(m_Ingredients.Contains(IngredientKind.ChoppedCheese));
        if (m_TomatoVisual != null) m_TomatoVisual.SetActive(m_Ingredients.Contains(IngredientKind.SlicedTomato));
    }

    public HashSet<IngredientKind> GetIngredients()
    {
        return new HashSet<IngredientKind>(m_Ingredients);
    }
}

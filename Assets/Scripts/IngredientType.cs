using UnityEngine;

public enum IngredientKind
{
    CookedPatty,
    ChoppedCheese,
    SlicedTomato,
    Bun
}

public class IngredientType : MonoBehaviour
{
    public IngredientKind type;

    [Tooltip("Leave empty for Buns. Drag cooked/sliced child here so raw food won't snap.")]
    public GameObject requiredActiveChild;

    public bool IsReady()
    {
        if (requiredActiveChild == null)
            return true;

        return requiredActiveChild.activeSelf;
    }
}
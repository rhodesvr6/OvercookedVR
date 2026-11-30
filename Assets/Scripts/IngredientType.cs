using UnityEngine;

public enum IngredientKind
{
    CookedPatty,
    ChoppedCheese,
    SlicedTomato,
    TopBun
}

public class IngredientType : MonoBehaviour
{
    public IngredientKind type;
}
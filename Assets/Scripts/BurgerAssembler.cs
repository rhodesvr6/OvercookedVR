using UnityEngine;

public class BurgerAssembler : MonoBehaviour
{
    public GameObject pattyLayer;
    public GameObject cheeseLayer;
    public GameObject tomatoLayer;
    public GameObject topBunLayer;

    private void OnTriggerEnter(Collider other)
    {
        IngredientType item = other.GetComponentInParent<IngredientType>();

        if (item == null) return;

        if (item.type == IngredientKind.CookedPatty)
            TryAddLayer(pattyLayer, item.gameObject);
        else if (item.type == IngredientKind.ChoppedCheese)
            TryAddLayer(cheeseLayer, item.gameObject);
        else if (item.type == IngredientKind.SlicedTomato)
            TryAddLayer(tomatoLayer, item.gameObject);
        else if (item.type == IngredientKind.TopBun)
            TryAddLayer(topBunLayer, item.gameObject);
    }

    private void TryAddLayer(GameObject layer, GameObject looseItem)
    {
        if (layer != null && !layer.activeSelf)
        {
            layer.SetActive(true);
            Destroy(looseItem);
        }
    }
}
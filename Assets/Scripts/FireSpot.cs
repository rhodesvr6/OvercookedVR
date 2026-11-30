using UnityEngine;

public class FireSpot : MonoBehaviour
{
    public GameObject fireVisual;
    public bool isBurning = false;

    private void Start()
    {
        if (fireVisual != null)
            fireVisual.SetActive(isBurning);
    }

    public void Ignite()
    {
        if (isBurning) return;

        isBurning = true;

        if (fireVisual != null)
            fireVisual.SetActive(true);
    }

    public void Extinguish()
    {
        if (!isBurning) return;

        isBurning = false;

        if (fireVisual != null)
            fireVisual.SetActive(false);
    }
}
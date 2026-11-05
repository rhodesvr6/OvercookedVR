using UnityEngine;
using UnityEngine.UI;

public class Choppable : MonoBehaviour
{
    public float chopTimeRequired = 4f; 
    private float currentChopTime = 0f;
    private bool isBeingChopped = false;

    public GameObject slicedPrefab;
    public Image loadingBar; 

    void Update()
    {
        if (isBeingChopped)
        {
            currentChopTime += Time.deltaTime;
            
            if (loadingBar != null)
            {
                loadingBar.fillAmount = currentChopTime / chopTimeRequired;
            }

            if (currentChopTime >= chopTimeRequired)
            {
                Instantiate(slicedPrefab, transform.position, transform.rotation);
                Destroy(gameObject);
            }
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Knife"))
        {
            isBeingChopped = true;
        }
    }

    void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Knife"))
        {
            // We only set this to false to pause it. We do NOT reset the timer to 0!
            isBeingChopped = false;
        }
    }
}
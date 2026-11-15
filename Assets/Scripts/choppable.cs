using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;

public class Choppable : MonoBehaviour
{
    public float chopTimeRequired = 4f; 
    private float currentChopTime = 0f;
    private bool isBeingChopped = false;
    private bool isChopped = false;

    public GameObject slicedPrefab;
    public Image loadingBar; 
    public UnityEvent onChopped = new UnityEvent();

    void Update()
    {
        if (isBeingChopped && !isChopped)
        {
            currentChopTime += Time.deltaTime;
            
            if (loadingBar != null)
            {
                loadingBar.fillAmount = Mathf.Clamp01(currentChopTime / Mathf.Max(0.01f, chopTimeRequired));
            }

            if (currentChopTime >= chopTimeRequired)
            {
                isChopped = true;
                isBeingChopped = false;
                onChopped.Invoke();
                // Existing prefabs can still use the replacement workflow.
                if (slicedPrefab != null)
                {
                    Instantiate(slicedPrefab, transform.position, transform.rotation);
                    Destroy(gameObject);
                }
            }
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Knife"))
        {
            isBeingChopped = !isChopped;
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

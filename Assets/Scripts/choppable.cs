using System.Collections.Generic;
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
    [SerializeField] WorldProgressBar m_ProgressBarPrefab;
    readonly HashSet<ChoppingBoard> m_Boards = new HashSet<ChoppingBoard>();
    readonly HashSet<Collider> m_Knives = new HashSet<Collider>();
    WorldProgressBar m_ProgressBar;

    public float ChoppingProgress => Mathf.Clamp01(currentChopTime / Mathf.Max(0.01f, chopTimeRequired));

    public void SetOnBoard(ChoppingBoard board, bool onBoard)
    {
        if (onBoard)
            m_Boards.Add(board);
        else
            m_Boards.Remove(board);
        RefreshProgressBar();
    }

    void Update()
    {
        m_Knives.RemoveWhere(knife => knife == null || !knife.enabled || !knife.gameObject.activeInHierarchy);
        isBeingChopped = m_Knives.Count > 0 && (m_ProgressBarPrefab == null || m_Boards.Count > 0);
        if (isBeingChopped && !isChopped)
        {
            currentChopTime += Time.deltaTime;
            
            if (loadingBar != null)
            {
                loadingBar.fillAmount = ChoppingProgress;
            }

            if (currentChopTime >= chopTimeRequired)
            {
                isChopped = true;
                isBeingChopped = false;
                RefreshProgressBar();
                onChopped.Invoke();
                // Existing prefabs can still use the replacement workflow.
                if (slicedPrefab != null)
                {
                    Instantiate(slicedPrefab, transform.position, transform.rotation);
                    Destroy(gameObject);
                }
            }
        }
        RefreshProgressBar();
    }

    void RefreshProgressBar()
    {
        bool visible = isActiveAndEnabled && m_Boards.Count > 0 && !isChopped;
        if (visible && m_ProgressBar == null && m_ProgressBarPrefab != null)
        {
            m_ProgressBar = Instantiate(m_ProgressBarPrefab, transform);
            m_ProgressBar.Follow(transform);
        }
        if (m_ProgressBar != null)
        {
            m_ProgressBar.SetProgress(ChoppingProgress);
            m_ProgressBar.gameObject.SetActive(visible);
        }
    }

    void OnDisable()
    {
        m_Knives.Clear();
        m_Boards.Clear();
        isBeingChopped = false;
        RefreshProgressBar();
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Knife"))
        {
            m_Knives.Add(other);
        }
    }

    void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Knife"))
        {
            m_Knives.Remove(other);
        }
    }
}

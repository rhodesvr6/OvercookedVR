using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class Choppable : MonoBehaviour
{
    [Min(1)] public int chopsRequired = 10;
    private int currentChops;
    private float nextChopTime;
    private bool isChopped = false;

    public GameObject slicedPrefab;
    public UnityEvent onChopped = new UnityEvent();
    [SerializeField] WorldProgressBar m_ProgressBarPrefab;
    readonly HashSet<ChoppingBoard> m_Boards = new HashSet<ChoppingBoard>();
    readonly HashSet<Collider> m_Knives = new HashSet<Collider>();
    WorldProgressBar m_ProgressBar;

    public float ChoppingProgress => Mathf.Clamp01((float)currentChops / Mathf.Max(1, chopsRequired));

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
        RefreshProgressBar();
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Knife"))
        {
            // All knife colliders must leave before another stroke can count.
            bool newStroke = m_Knives.Count == 0;
            m_Knives.Add(other);
            if (!newStroke || isChopped || Time.time < nextChopTime ||
                (m_ProgressBarPrefab != null && m_Boards.Count == 0))
                return;

            nextChopTime = Time.time + 0.15f;
            currentChops++;
            if (currentChops >= Mathf.Max(1, chopsRequired))
            {
                isChopped = true;
                RefreshProgressBar();
                onChopped.Invoke();
                // Existing standalone ingredients can still use replacement prefabs.
                if (slicedPrefab != null)
                {
                    Instantiate(slicedPrefab, transform.position, transform.rotation);
                    Destroy(gameObject);
                }
            }
            else
                RefreshProgressBar();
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

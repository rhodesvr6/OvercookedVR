using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

public class Choppable : MonoBehaviour
{
    [Header("Chop Settings")]
    [Min(1)] public int chopsRequired = 3;
    public float minSwingSpeed = 0.1f;
    public float chopCooldown = 0.35f;

    [Header("Laptop Testing")]
    public bool allowKeyboardTest = true;

    [Header("References")]
    public GameObject slicedPrefab;
    public UnityEvent onChopped = new UnityEvent();
    [SerializeField] WorldProgressBar m_ProgressBarPrefab;

    private int currentChops;
    private float nextChopTime;
    private bool isChopped = false;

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
        m_Knives.RemoveWhere(Knife => Knife == null || !Knife.enabled || !Knife.gameObject.activeInHierarchy);
        RefreshProgressBar();

        // Works with Unity 6 New Input System
        if (allowKeyboardTest && !isChopped && Keyboard.current != null && Keyboard.current.cKey.wasPressedThisFrame)
        {
            RegisterChopHit();
        }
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

    private void OnCollisionEnter(Collision collision)
    {
        if (isChopped) return;
        if (!collision.gameObject.CompareTag("Knife") && !collision.gameObject.CompareTag("Chopper")) return;

        float speed = collision.relativeVelocity.magnitude;
        if (speed >= minSwingSpeed)
        {
            RegisterChopHit();
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (isChopped) return;
        if (!other.CompareTag("Knife") && !other.CompareTag("Chopper")) return;

        m_Knives.Add(other);
        RegisterChopHit();
    }

    void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Knife") || other.CompareTag("Chopper"))
        {
            m_Knives.Remove(other);
        }
    }

    public void RegisterChopHit()
    {
        if (isChopped || Time.time < nextChopTime) return;

        nextChopTime = Time.time + chopCooldown;
        currentChops++;
        RefreshProgressBar();

        if (currentChops >= chopsRequired)
        {
            CompleteChop();
        }
    }

    private void CompleteChop()
    {
        isChopped = true;
        RefreshProgressBar();
        onChopped.Invoke();

        if (slicedPrefab != null)
        {
            Instantiate(slicedPrefab, transform.position, transform.rotation);
        }

        Destroy(gameObject);
    }
}
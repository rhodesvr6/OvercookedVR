using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public enum IngredientPreparationState { Whole, Prepared }

/// <summary>Owns Whole/Prepared visuals while the ingredient root stays in place.</summary>
[DisallowMultipleComponent]
public sealed class IngredientPreparation : MonoBehaviour
{
    [SerializeField] GameObject m_WholeVisual;
    [SerializeField] GameObject m_PreparedVisual;
    [SerializeField] Transform m_WholeGrabAnchor;
    [SerializeField] Transform m_PreparedGrabAnchor;

    public IngredientPreparationState State { get; private set; }
    public bool IsPrepared => State == IngredientPreparationState.Prepared;
    Choppable m_Choppable;

    void Awake()
    {
        State = m_WholeVisual != null ? IngredientPreparationState.Whole : IngredientPreparationState.Prepared;
        if (m_WholeVisual != null)
        {
            m_Choppable = m_WholeVisual.GetComponent<Choppable>();
            if (m_Choppable != null)
            {
                // This container owns the transition; avoid a second spawned ingredient.
                m_Choppable.slicedPrefab = null;
                m_Choppable.onChopped.AddListener(Prepare);
            }
        }
        RefreshAppearance();
    }

    void OnDestroy()
    {
        if (m_Choppable != null)
            m_Choppable.onChopped.RemoveListener(Prepare);
    }

    public void Prepare()
    {
        if (IsPrepared || m_PreparedVisual == null)
            return;
        State = IngredientPreparationState.Prepared;
        RefreshAppearance();
    }

    void RefreshAppearance()
    {
        var grab = GetComponent<XRGrabInteractable>();
        bool restoreGrab = grab != null && grab.enabled;
        // Refresh XR's collider registration when the visible model changes.
        if (restoreGrab)
            grab.enabled = false;
        SetVisual(m_WholeVisual, !IsPrepared);
        SetVisual(m_PreparedVisual, IsPrepared);
        if (grab != null)
        {
            if (m_WholeGrabAnchor != null || m_PreparedGrabAnchor != null)
                grab.attachTransform = IsPrepared ? m_PreparedGrabAnchor : m_WholeGrabAnchor;

            grab.colliders.Clear();
            foreach (var collider in GetComponentsInChildren<Collider>())
                if (collider.enabled && !collider.isTrigger)
                    grab.colliders.Add(collider);
            if (restoreGrab)
                grab.enabled = true;
        }
    }

    void SetVisual(GameObject visual, bool active)
    {
        if (visual != null && visual != gameObject && visual.transform.IsChildOf(transform))
            visual.SetActive(active);
    }
}

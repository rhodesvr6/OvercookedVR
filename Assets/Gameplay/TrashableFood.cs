using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>Marks the complete ingredient that should be removed when discarded.</summary>
[DisallowMultipleComponent]
public sealed class TrashableFood : MonoBehaviour
{
    public void Discard()
    {
        if (!gameObject.activeInHierarchy)
            return;

        // Release controller selection before removing a held ingredient.
        foreach (var grab in GetComponentsInChildren<XRGrabInteractable>(true))
        {
            var manager = grab.interactionManager;
            if (manager == null)
                continue;
            for (int i = grab.interactorsSelecting.Count - 1; i >= 0; i--)
                manager.SelectExit(grab.interactorsSelecting[i], grab);
        }

        gameObject.SetActive(false);
        Destroy(gameObject);
    }
}

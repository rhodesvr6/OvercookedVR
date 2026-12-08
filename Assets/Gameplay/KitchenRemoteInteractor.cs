using System.Collections.Generic;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// A host-side selection runs the existing grab, unplate, and return-stack callbacks.
internal sealed class KitchenRemoteInteractor : XRBaseInteractor
{
    public override void GetValidTargets(List<IXRInteractable> targets)
    {
        targets.Clear();
        if (firstInteractableSelected != null)
            targets.Add(firstInteractableSelected);
    }
}

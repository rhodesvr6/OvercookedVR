using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody))]
[DefaultExecutionOrder(100)]
internal sealed class PlatedFood : MonoBehaviour
{
    Rigidbody m_Body;
    XRGrabInteractable m_Grab;
    WashableDish m_Dish;
    WashableDish m_UnplatedFrom;
    WashableDish m_TransferBlockedDish;
    double m_NextTransferTime;
    bool m_HasTransferredSincePlating;
    Vector3 m_LocalPosition;
    Quaternion m_LocalRotation;
    RigidbodyConstraints m_PreviousConstraints;

    void Awake()
    {
        m_Body = GetComponent<Rigidbody>();
        m_Grab = GetComponent<XRGrabInteractable>();
    }

    void OnEnable()
    {
        if (m_Grab != null)
            m_Grab.selectEntered.AddListener(OnGrabbed);
    }

    void OnDisable()
    {
        if (m_Grab != null)
            m_Grab.selectEntered.RemoveListener(OnGrabbed);
        Unplate();
    }

    internal bool CanBeAssembledOn(WashableDish dish) =>
        m_Dish == null || (m_Dish == dish && !m_HasTransferredSincePlating);

    internal bool AddIngredientsForServing(List<IngredientKind> ingredients)
    {
        if (TryGetComponent(out BunAssembler bun))
        {
            ingredients.AddRange(bun.GetIngredients());
            return true;
        }
        if (TryGetComponent(out IngredientType food) && food.IsReady())
        {
            ingredients.Add(food.type);
            return true;
        }
        if (TryGetComponent(out BeefPattyCooking patty) && patty.State == BeefPattyState.Cooked)
        {
            ingredients.Add(IngredientKind.CookedPatty);
            return true;
        }
        return false;
    }

    internal void TryPlate(WashableDish dish, Vector3 surfaceOffset)
    {
        if (!isActiveAndEnabled || !dish.CanAcceptFood)
            return;

        if (m_Dish != null)
        {
            TryTransfer(dish, surfaceOffset);
            return;
        }

        if (m_Grab != null && m_Grab.isSelected)
        {
            if (m_UnplatedFrom == dish || m_Grab.interactionManager == null)
                return;

            var manager = m_Grab.interactionManager;
            for (int i = m_Grab.interactorsSelecting.Count - 1; i >= 0; i--)
                manager.SelectExit(m_Grab.interactorsSelecting[i], m_Grab);
        }
        if (m_Body.isKinematic)
            return;

        m_UnplatedFrom = null;
        SetDishPose(dish, surfaceOffset);
        m_PreviousConstraints = m_Body.constraints;
        StopMotion();
        // XRI leaves constraints alone when grabbing. Restore them on selection while retaining the original body mode.
        m_Body.constraints = RigidbodyConstraints.FreezeAll;
        FollowDish();
    }

    void TryTransfer(WashableDish target, Vector3 surfaceOffset)
    {
        double now = Time.fixedTimeAsDouble;
        if (now < m_NextTransferTime || target == m_Dish || target == m_TransferBlockedDish ||
            !m_Dish.isActiveAndEnabled || !m_Dish.CanAcceptFood || (!m_Dish.IsHeld && !target.IsHeld))
            return;

        m_TransferBlockedDish = m_Dish;
        SetDishPose(target, surfaceOffset);
        m_NextTransferTime = now + WashableDish.PlateTransferCooldown;
        m_HasTransferredSincePlating = true;
    }

    void SetDishPose(WashableDish dish, Vector3 surfaceOffset)
    {
        if (m_Dish != null)
            m_Dish.RemovePlatedFood(this);
        m_Dish = dish;
        m_Dish.AddPlatedFood(this);
        m_LocalPosition = dish.transform.InverseTransformPoint(transform.position + surfaceOffset);
        m_LocalRotation = Quaternion.Inverse(dish.transform.rotation) * transform.rotation;
    }

    void OnGrabbed(SelectEnterEventArgs args)
    {
        if (m_Dish == null)
            return;

        m_UnplatedFrom = m_Dish;
        Unplate();
    }

    void Unplate()
    {
        if (ReferenceEquals(m_Dish, null))
            return;

        if (m_Dish != null)
            m_Dish.RemovePlatedFood(this);
        m_Dish = null;
        m_TransferBlockedDish = null;
        m_HasTransferredSincePlating = false;
        m_Body.constraints = m_PreviousConstraints;
    }

    void FixedUpdate()
    {
        if (m_UnplatedFrom != null && (m_Grab == null || !m_Grab.isSelected ||
            !m_UnplatedFrom.IsTouchingFood(m_Body)))
            m_UnplatedFrom = null;

        if (m_TransferBlockedDish != null && !m_TransferBlockedDish.IsTouchingFood(m_Body))
            m_TransferBlockedDish = null;

        FollowDish();
    }

    void LateUpdate() => FollowDish();

    void FollowDish()
    {
        if (m_Dish == null || !m_Dish.isActiveAndEnabled)
        {
            Unplate();
            return;
        }

        if (!m_Dish.CanAcceptFood)
        {
            WashableDish dish = m_Dish;
            Unplate();
            dish.RejectFood(m_Body);
            return;
        }

        // Keep the plate-local pose while leaving the food available to either controller.
        Vector3 position = m_Dish.transform.TransformPoint(m_LocalPosition);
        Quaternion rotation = m_Dish.transform.rotation * m_LocalRotation;
        m_Body.position = position;
        m_Body.rotation = rotation;
        transform.SetPositionAndRotation(position, rotation);
        StopMotion();
    }

    void StopMotion()
    {
        m_Body.linearVelocity = Vector3.zero;
        m_Body.angularVelocity = Vector3.zero;
    }
}

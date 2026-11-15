# Ingredient visual states

Use one root GameObject for an ingredient. The root owns its current state, XR Grab Interactable, Rigidbody, and a solid collider. Put each appearance under it as a child model. Grabbing the root moves every model together.

## Beef example

See `Assets/Models/Burger Ingredients/Container/MeatContainer.prefab` for the ingredient hierarchy and `Assets/Gameplay/BeefPattyCooking.cs` for the state transitions.

`BeefPattyCooking` owns `Whole → Raw → Cooked → Burned`. Its Inspector takes two durations and four child GameObjects:

| Field | Child model |
| --- | --- |
| Whole Visual | `raw_meat` |
| Raw Visual | `raw patty` |
| Cooked Visual | `cooked patty` |
| Burned Visual | `burnt patty` |

On startup and after each state change, `RefreshAppearance()` activates the matching child and deactivates the other three. Set the prefab's initial active children to match its starting state as well, so it looks right in Edit mode. The child models should not have their own Rigidbody or XR Grab Interactable.

`raw_meat` keeps `Choppable` and a **trigger** collider for the knife. The root listens to `onChopped` and changes from Whole to Raw. Leave Choppable's **Sliced Prefab** empty; otherwise it also spawns a separate object. A separate solid collider on `raw_meat` is unnecessary when the root already has one.

Only Raw beef can attach to `BeefPattyPan`. The pan supplies heat. After Cook Duration, the root changes to Cooked; after Burn Duration more heat, it changes to Burned. The pan attachment and heat logic are specific to beef.

## Cheese and tomato

Follow the same ownership pattern, but define only the states that ingredient needs, such as `Whole → Sliced`. Let the ingredient's root script handle the transition and switch its assigned child models. Keep chopping on the whole child and grabbing on the root. Do not copy beef's pan or burn rules unless that ingredient actually uses them.

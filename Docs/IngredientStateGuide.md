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

Choppable requires **10 separate knife contacts** by default (Chops Required in the Inspector). The knife must leave the trigger before the next chop; holding it against the ingredient adds no progress. Progress increases by one tenth per chop and completion invokes onChopped once. A short debounce prevents rapid contact jitter from adding extra chops.

Only Raw beef can attach to `BeefPattyPan`. The pan supplies heat. After Cook Duration, the root changes to Cooked; after Burn Duration more heat, it changes to Burned. The pan attachment and heat logic are specific to beef.

## Cheese and tomato

`IngredientPreparation` is attached to CheeseContainer and TomatoContainer. It starts Whole, listens to the whole child's `Choppable.onChopped`, then switches to Prepared (chopped cheese or sliced tomato). Assign **Whole Visual** and **Prepared Visual** to children of the root. Chopping toggles those children in place; it does not spawn or destroy the container. Choppable's Sliced Prefab is empty and the component also clears it at startup to prevent duplicate spawning.

BunContainer uses the same component with only Prepared Visual assigned, so it starts Prepared and needs no chopping. Beef keeps its separate cooking states and pan rules.

Keep the Rigidbody and XR Grab Interactable on the root. Each model may have its own fitted solid collider; the preparation component refreshes the root grab collider list to include only the active model's solid colliders. The whole child's knife collider remains a trigger and is excluded from grabbing.

## Ingredient boxes

`IngredientBoxSupply` on the box root takes an **Ingredient Prefab**: assign the complete container prefab with its state script, root Rigidbody, root XR Grab Interactable, solid collider, and assigned state children. Save these components on the ingredient prefab itself; scene-only components are not included when the box spawns it. Each new instance initializes its own starting state.

The box stocks its first ingredient in `Awake`. It stays at `IngredientSpawnPoint` until grabbed, and cannot be grabbed while the lid is closed. After pickup it becomes an independent object; the box never resets its state or hides it. Moving it 0.4 metres from the spawn point allows a replacement while the box is open. Set Ingredient Prefab separately on each box instance for beef, cheese, tomato, etc., and position IngredientSpawnPoint to fit that ingredient inside the box. To lower the spawn location, decrease IngredientSpawnPoint's local Position Y in the Inspector.

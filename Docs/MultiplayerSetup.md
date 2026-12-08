# Kitchen start menu and connections

Open `Assets/Scenes/StartScene.unity` and enter Play mode. It contains the start menu and a scene-local menu XR rig. Its session controller creates a NetworkManager with Unity Transport at runtime and persists across scene changes. Editor Play mode and builds both start here; OvercookedScene is the second enabled build scene.

The kitchen is not loaded while choosing a mode or waiting for the host. UI, headset tracking, and networking remain active. Single Player loads OvercookedScene locally; multiplayer's host uses Netcode scene loading to bring connected clients into OvercookedScene. The kitchen's own XR rig replaces the menu rig, and gameplay starts after the scene loads. Reopening the in-game session menu with Esc does not pause gameplay.

- **Single Player** enters the kitchen without sign-in or an internet connection.
- **Multiplayer → Host kitchen** signs in anonymously and creates a private four-player Sessions/Relay connection. Share the displayed join code.
- On a second copy of the same build, choose **Multiplayer**, enter the code (or use the VR keypad), then **Join kitchen**. Both players should see 2/4 in the waiting room. The host selects **Start kitchen**, and clients follow automatically. Late joiners synchronize directly into the host's current scene.
- **Esc** on desktop or the left XR controller's **Menu** button reopens the menu. **Return to start menu** leaves the connection, unloads the kitchen, and loads StartScene. Starting another game loads a fresh kitchen.

## Unity services

The project is already linked to a Unity Cloud project. That project's administrators must permit Authentication anonymous sign-in, Lobby, and Relay for the default `production` environment. An unauthorized or unconfigured service produces an error in the menu and Console; the player can retry. This implementation uses a separate temporary anonymous identity for each application run so an Editor and standalone build can join each other.

The packages are pinned in `Packages/manifest.json`, and Unity resolves their dependencies in `packages-lock.json`: Netcode for GameObjects 2.14.0, Multiplayer Services 2.5.1, and Unity Transport 2.7.5. Build profiles using their own scene lists must include StartScene first and OvercookedScene second.

## Test a shared kitchen

1. For standalone Quest, select **File → Build Profiles → Meta Quest**, build one APK, and install that same APK on both headsets. Use matching project revisions on all players.
2. Run one player in the Editor and one standalone build (or two builds on separate devices). Use the XR Interaction Simulator for desktop input as needed.
3. Check Single Player starts offline.
4. Host on player one, join with the displayed code on player two, and confirm 2/4 on both menus. Press Start kitchen on the host and verify both load the kitchen with exactly one local XR rig each.
5. Move each controller and squeeze the grip. The other player should see both paws move and close. Take turns grabbing the same knife or pan, and try grabbing it at the same time. Only one player should be able to move it.
6. Have the joining player open a box, take and chop an ingredient, cook a patty, and serve an order. Verify both players see the same ingredients, cooking state, plates, order queue, countdown, and score. Also check throwing food away and extinguishing a fire.
7. Have the joining player disconnect while holding a tool. The host should see the tool drop. Rejoin and verify the kitchen still shows the current objects, dishes, timer, and score.
8. Try an invalid code and confirm the menu reports failure and lets the player retry. Leave on the host and verify the client returns to the menu.

The host runs kitchen physics, ingredient supplies, preparation, cooking, plating, washing, fires, and order scoring. A joining player's grabs are applied to that shared kitchen, and the latest kitchen state is sent to players who join during the round. The session ends when the host leaves.

## Player bodies

The four models are imported under `Assets/Models/PlayerBodies`. After import, KitchenAvatarPrefabBuilder creates `Assets/Resources/NetworkKitchenPlayer.prefab` once. The session controller loads this prefab as NetworkManager's Player Prefab. The generated prefab is included in builds through Resources and should be committed with its meta file. The builder leaves an existing prefab alone so Inspector adjustments survive recompilation.

The host assigns the first unused slot: 0 Mori Calliope, 1 Amelia Watson, 2 Gawr Gura, 3 Takanashi Kiara. Disconnecting despawns that player's body and frees the slot. Avatar selection is a server-written NetworkVariable, so late joiners receive the current selection. The owner sends headset position and yaw at 20 updates per second; remote bodies interpolate movement. Models are uniformly scaled to about 1.31 metres tall, matching the kitchen rig's configured CharacterController height (0.77 times world Y scale 1.7070756). Head Offset defaults to about 1.36 metres below the headset so each model's top sits 5 cm below it. This is a visual baseline based on the saved rig, not automatic calibration to a user's tracked height. Head tilt does not tilt the body.

The local player's own body is hidden. Each player uses the existing kitchen XR rig, camera, and controller paws. Other players see a copy of both paw models driven by that player's controller positions, rotations, and grip weights. Single player continues using the existing local rig.

For testing, wait for **Kitchen avatars ready** in the Console, then use matching builds on both players. Move apart from the common starting position: each player should see the other's assigned body following headset movement. Add a third player to check unique slots and late-join visibility, then disconnect and rejoin to verify slot reuse. Inspect the prefab to adjust body scale, orientation, or Head Offset if needed.

### Adjust bodies in the scene

In OvercookedScene, select **Avatar Setup Preview** and press **F** to frame all four models. Expand a display anchor and adjust its **Body - ...** child Transform to change that body's position, rotation, or scale. Its pivot is at the visual bottom center. The **Imported Visual** child contains the offset needed to center the source GLB; leave that child in place. The anchors only separate the models for display. Cyan spheres mark the headset position; adjust Head Offset on the preview root for the shared headset-to-body offset.

Select Avatar Setup Preview again and click **Save offsets to player prefab** in its Inspector to copy the body transforms and Head Offset into NetworkKitchenPlayer.prefab. Save the scene to retain the preview setup. Preview objects hide in Play mode and are excluded from builds; their placement in the scene does not change multiplayer spawn positions.

Reference: [Unity Sessions with Netcode](https://docs.unity.com/en-us/mps-sdk/tutorials/build-your-first-session).

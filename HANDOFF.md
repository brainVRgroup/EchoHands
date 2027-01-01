# Codex Handoff

Date: 2026-03-24
Project: `bakalarka`
Primary scene: `Assets/_Scenes/MainScene.unity`
Unity version: `6000.3.2f1`
Latest headless compile log: `unity_batchcheck.log`

## Read this first
- This project has already been scanned broadly.
- The important architectural fact is that `MainScene` mixes the newer experiment system with leftover legacy components.
- Before changing behavior, check whether the issue belongs to:
  - modern experiment flow
  - legacy pagoda/loop remnants still present in `MainScene`
  - Manus interaction/plugin behavior
  - latency/session UI behavior

## High-level project map
- Active intended flow: `Pagoda -> PoolParty -> ColumnBalance`
- Main modern orchestration:
  - `Assets/_Scripts/ExperimentGames/Core/ExperimentSequenceManager.cs`
  - `Assets/_Scripts/ExperimentGames/Core/ExperimentSessionManager.cs`
  - `Assets/_Scripts/ExperimentGames/Core/MiniGameController.cs`
- Active scene:
  - `Assets/_Scenes/MainScene.unity`
- Important prefabs:
  - `Assets/_Prefabs/Experiment/PagodaGame Variant.prefab`
  - `Assets/_Prefabs/Experiment/PoolPartyGame Variant.prefab`
  - `Assets/_Prefabs/Experiment/Sphere/ExperimentSphere.prefab`
  - `Assets/_Prefabs/VR/Manus_VRPlayer.prefab`

## Modern gameplay understanding

### Pagoda
- Player places colored spheres into matching pagoda slots.
- Slot colors can be randomized between rounds.
- At the end of Pagoda, the middle persistent slot/sphere is carried into Pool Party.
- Main file:
  - `Assets/_Scripts/ExperimentGames/Pagoda/PagodaGameController.cs`

### Pool Party
- First round can inherit the middle Pagoda sphere/slot.
- Goal is to throw/place spheres into colored lifebuoy target zones.
- There is additional logic for:
  - ring appearance timing
  - ring readiness before scoring
  - early return / invalid early throw handling
  - persistent pagoda carryover for round 1
- Main file:
  - `Assets/_Scripts/ExperimentGames/PoolParty/PoolPartyGameController.cs`

### Column Balance
- Final game is a 3-column balancing task.
- Player physically pushes columns until top markers align within tolerance.
- Supports lever-triggered round start and reset button.
- Main files:
  - `Assets/_Scripts/ExperimentGames/ColumnBalance/ColumnBalanceGameController.cs`
  - `Assets/_Scripts/ExperimentGames/ColumnBalance/ColumnPushHandle.cs`

## Manus interaction understanding
- Manus gloves are actively used in the real scene.
- Gloves should currently support:
  - grabbing/releasing/throwing experiment spheres
  - pulling the round-start lever
  - pressing the reset button
  - pushing/grabbing the column handles
- Relevant files:
  - `Assets/_Scripts/ExperimentGames/Core/ExperimentSphereManusBridge.cs`
  - `Assets/_Scripts/ExperimentGames/Core/RoundStartTrigger.cs`
  - `Assets/_Scripts/ExperimentGames/Core/SphereResetButton.cs`
  - `Assets/_Scripts/ExperimentGames/ColumnBalance/ColumnPushHandle.cs`

### Important Manus note
- Columns originally were not on the same Manus-native interaction path as the other objects.
- They were updated so they can now use Manus grab interaction instead of only generic overlap-based push logic.
- If columns regress, re-check:
  - `ColumnPushHandle.cs`
  - Manus `Grabbable`/grab pipeline assumptions

## Sensorimotor delay / experimenter UI
- Delay is a core experiment feature, not a side tool.
- Session/operator UI and delay logic live in:
  - `Assets/_Scripts/ExperimentGames/Core/ExperimentSessionManager.cs`
- This manager handles:
  - pilot/test vs participant session setup
  - block conditions / counterbalancing
  - operator hold/pause
  - session logging
  - delayed Manus hand playback / latency manipulation
- Treat any change that affects hand interaction as potentially delay-sensitive.

## Keyboard shortcuts (checked in code, 2026-04-01)

### Active experiment/operator shortcuts
- `F1`
  - Toggles the operator panel during a running session.
  - Only works while `sessionRunning` is true.
  - Opening the panel applies the normal participant hold / `Please wait` pause.
  - Main file:
    - `Assets/_Scripts/ExperimentGames/Core/ExperimentSessionManager.cs`
- `F8`
  - Operator `Skip Current Game`.
  - Only works while a block is actively running (`sessionRunning` and `activeBlockRecord != null`).
  - Also appears as `Skip Current Game (F8)` inside the running-session operator panel.
  - Logs an operator note into the active session/block record.
  - Main file:
    - `Assets/_Scripts/ExperimentGames/Core/ExperimentSessionManager.cs`
- `P`
  - Toggles sequence pause in `ExperimentSequenceManager`.
  - Active in `MainScene` because `enableOperatorControls` is enabled on the scene instance.
  - Uses the normal operator pause/overlay path.
  - Main file:
    - `Assets/_Scripts/ExperimentGames/Core/ExperimentSequenceManager.cs`
- `Escape`
  - Toggles emergency stop in `ExperimentSequenceManager`.
  - Active in `MainScene` because `enableOperatorControls` is enabled on the scene instance.
  - Main file:
    - `Assets/_Scripts/ExperimentGames/Core/ExperimentSequenceManager.cs`
- `T`
  - Keyboard round-start / lever fallback.
  - Active only while the current minigame is in `WaitingForTrigger`.
  - Wired in two places:
    - `MiniGameController` keyboard fallback
    - `RoundStartTrigger` testing key
  - This looks redundant, but the actual round-start handler guards on state, so the same press should not start the round twice once state leaves `WaitingForTrigger`.
  - Main files:
    - `Assets/_Scripts/ExperimentGames/Core/MiniGameController.cs`
    - `Assets/_Scripts/ExperimentGames/Core/RoundStartTrigger.cs`
- `R`
  - Keyboard reset for the current round sphere(s).
  - Active only while the current minigame is in `Spawning` or `Active`.
  - Still subject to game-specific reset rules; for example Pool Party can block manual reset after a throw becomes meaningful.
  - Main file:
    - `Assets/_Scripts/ExperimentGames/Core/MiniGameController.cs`

### Vendor/debug shortcut note
- The old Manus `HandGrab` `UpArrow` / `DownArrow` keyboard test-grab path was removed on `2026-04-01`.
- Grabbing should now be driven only by real Manus gesture data, not those arrow-key debug toggles.
- Relevant file:
  - `Assets/Manus/unity-plugin/Scripts/Interaction/HandGrab.cs`

### Present in code but not currently active in the main workflow
- `F9`
  - Manual snapshot trigger for `ManusRuntimeDiagnostics`.
  - The script exists, but it is not currently attached to the live player prefab/scene, so this key is inactive unless the diagnostic component is attached again.
  - File:
    - `Assets/_Scripts/Diagnostics/ManusRuntimeDiagnostics.cs`
- `` ` `` (BackQuote)
  - Sample Manus networking spawn key in `SimpleInterface`.
  - No active `SimpleInterface` usage was found in the current scene/prefab path, so this should not affect the current experiment.
  - File:
    - `Assets/Manus/unity-plugin/Scripts/Networking/SimpleInterface.cs`

### Legacy/inactive keyboard controls still present in old code
- `Space`
  - Legacy debug grab key for the right-hand `HandSimulator` / `ExperimentHandGrabber`.
- `RightShift`
  - Legacy debug grab key for the left-hand `HandSimulator`.
- `Q` / `E`
  - Legacy right-hand vertical movement in `HandSimulator`.
- `I` / `J` / `K` / `L` / `U` / `O`
  - Legacy left-hand movement in `HandSimulator`.
- `Arrow keys`
  - Legacy `HandSimulator` rotation controls.
- Important note:
  - On `2026-04-01`, the inactive `KeyboardPlayer` branch was removed from `Assets/_Scenes/MainScene.unity`.
  - These keys now matter mainly when testing old scenes such as `Old_logic.unity` / `OldPagodaGame_logic.unity`, or backups that still contain the legacy keyboard-hand branch.

## Legacy overlap still present
- `MainScene` is not fully cleanly migrated.
- Legacy systems still present/enabled in the scene include files such as:
  - `Assets/_Scripts/PagodaGame/PagodaGameManager.cs`
  - `Assets/_Scripts/PagodaGame/PagodaSlot.cs`
  - `Assets/_Scripts/Scripts_new/ExperimentLoopManager.cs`
  - `Assets/_Scripts/Scripts_new/PsychedelicManager.cs`
  - `Assets/_Scripts/Scripts_new/SimulationEffectController.cs`
  - `Assets/_Scripts/Scripts_new/HandSimulator.cs`
  - `Assets/_Scripts/Scripts_new/Levitate.cs`
- Legacy scenes also exist:
  - `Assets/_Scenes/Old_logic.unity`
  - `Assets/_Scenes/OldPagodaGame_logic.unity`
- Imported/vendor content exists beyond the active gameplay stack. `Manus` is active; other packs may just be leftover/demo content.

## Pilot/testing shortcuts added
- Pilot/test launch mode selector exists in `ExperimentSessionManager.cs`.
- Supported modes:
  - `Full Sequence`
  - `Pagoda Only`
  - `Pool Party Only`
  - `Column Balance Only`
- Participant/replacement sessions should still default to the full sequence.

### Pool Party Only behavior
- A randomized fake pagoda carryover is injected for testing.
- Only the middle persistent pagoda should remain visible.
- Side pagodas should be hidden in this mode.

## Shared popup text changes
- Shared participant-facing popup wording was neutralized:
  - `ROUND WON` -> `NEXT ROUND`
  - `GAME WON` -> `TASK COMPLETE`
- Relevant file:
  - `Assets/_Scripts/ExperimentGames/Core/ExperimentSequenceManager.cs`

## Current Pool Party behavior to preserve

### Retry / non-meaningful throw behavior
- Close accidental drops should be treated as non-meaningful.
- Non-meaningful drops should show `TRY AGAIN`.
- While `TRY AGAIN` is active, the pushbutton reset is allowed.
- Relevant files:
  - `Assets/_Scripts/ExperimentGames/PoolParty/PoolPartyGameController.cs`
  - `Assets/_Scripts/ExperimentGames/Core/MiniGameController.cs`

### Committed meaningful throw behavior
- Once a throw becomes meaningful:
  - reset button should no longer produce a retry sphere for that round
  - the sphere should not be re-grabbable for retry
  - if it misses, the round should resolve as a miss after a short delay
  - the next sphere should come from the lever on the next round

### Feedback behavior
- `NEXT ROUND` should not flash immediately on release.
- It should flash only after the committed sphere first makes contact.
- Contact-based flash depends on colliders/triggers existing on what the sphere hits.
- A sphere contact event was added in:
  - `Assets/_Scripts/ExperimentGames/Core/ExperimentSphere.cs`

### Important current limitation
- If some environmental mesh has no collider, Unity cannot report that impact.
- In that case, the contact-based flash will not trigger from that object.

## Pool Party tuning notes
- Current meaningful-throw detection is still distance-based from the current home/start anchor.
- Main tuning field:
  - `meaningfulThrowDistanceFromHomeThreshold`
- Other related tuning fields:
  - `nonMeaningfulThrowDecisionDelaySeconds`
  - `throwRegisteredPopupDurationSeconds`
  - `throwLimitAdvanceDelaySeconds`
- Based on latest testing, meaningful throw threshold likely needs to be increased because placing the sphere near the pagoda still counted as meaningful.
- Recommended first tuning attempt:
  - raise `meaningfulThrowDistanceFromHomeThreshold` into roughly `0.7` to `0.9`
- Do not add an empty GameObject alone for thresholding. That would not do anything by itself.
- If a spatial threshold object is ever desired, it would need:
  - a collider
  - explicit code that checks overlap/exit against it
- For now, inspector tuning of the existing threshold is the simpler and better path.

## Pool Party resolve checklist

### Preserve this behavior when debugging
1. Start with `Pilot/Test`.
2. Use `Pool Party Only`.
3. Verify fake pagoda carryover setup:
   - only the middle pagoda remains visible
   - side pagodas are hidden
   - first-round sphere/pagoda color pairing is valid
4. Verify early-round ring logic:
   - no win should register before rings are ready
   - invalid early throw should return the sphere home
5. Verify non-meaningful throw behavior:
   - close accidental drops should show `TRY AGAIN`
   - pushbutton reset should still be allowed during `TRY AGAIN`
6. Verify meaningful committed throw behavior:
   - once the throw becomes meaningful, reset should no longer create a retry sphere
   - if it misses, the round should resolve as a miss after the configured delay
   - the next sphere should come from the lever on the next round
7. Verify popup timing:
   - `NEXT ROUND` should not flash on release
   - it should appear only after first impact/contact
8. If contact-based resolve fails, check colliders first:
   - missing colliders on pool/environment meshes will prevent contact reporting
9. If meaningful throws are being detected too easily, raise:
   - `meaningfulThrowDistanceFromHomeThreshold`
   - recommended first tuning range: `0.7` to `0.9`

### Files to inspect first for Pool Party resolve issues
- `Assets/_Scripts/ExperimentGames/PoolParty/PoolPartyGameController.cs`
- `Assets/_Scripts/ExperimentGames/PoolParty/PoolPartyTargetZone.cs`
- `Assets/_Scripts/ExperimentGames/PoolParty/PoolPartyTargetZoneTrigger.cs`
- `Assets/_Scripts/ExperimentGames/PoolParty/PoolPartyEarlyReturnVolume.cs`
- `Assets/_Scripts/ExperimentGames/Core/ExperimentSphere.cs`
- `Assets/_Scripts/ExperimentGames/Core/MiniGameController.cs`

## Files most likely to matter next time

### Core orchestration
- `Assets/_Scripts/ExperimentGames/Core/ExperimentSessionManager.cs`
- `Assets/_Scripts/ExperimentGames/Core/ExperimentSequenceManager.cs`
- `Assets/_Scripts/ExperimentGames/Core/MiniGameController.cs`

### Pool Party
- `Assets/_Scripts/ExperimentGames/PoolParty/PoolPartyGameController.cs`
- `Assets/_Scripts/ExperimentGames/PoolParty/PoolPartyTargetZone.cs`
- `Assets/_Scripts/ExperimentGames/PoolParty/PoolPartyTargetZoneTrigger.cs`
- `Assets/_Scripts/ExperimentGames/PoolParty/PoolPartyEarlyReturnVolume.cs`

### Shared sphere interaction
- `Assets/_Scripts/ExperimentGames/Core/ExperimentSphere.cs`
- `Assets/_Scripts/ExperimentGames/Core/ExperimentSphereManusBridge.cs`
- `Assets/_Scripts/ExperimentGames/Core/ExperimentSphereMouseDrag.cs`

### Column interaction
- `Assets/_Scripts/ExperimentGames/ColumnBalance/ColumnPushHandle.cs`

## Build/check status
- Headless Unity compile check was run successfully with `6000.3.2f1`.
- Final state: compile passes.
- Log:
  - `unity_batchcheck.log`

## Floor shader build issue (resolved on 2026-04-05)

### Symptom
- In the built app, the floor looked dark / close to the original material instead of showing the expected psychedelic floor shader.
- In the Unity editor and Play mode, the shader looked correct.

### What was initially suspected
- Possible runtime script overwrite in `Assets/_Scripts/Scripts_new/PsychedelicManager.cs`
- Possible unsupported Shader Graph nodes in:
  - `Assets/Materials_new/PsychedelicFragmentsTEST.shadergraph`

### What the actual cause was
- The issue was **not** an obviously unsupported shader graph node.
- The real cause was a duplicate overlapping floor mesh in `Assets/_Scenes/MainScene.unity`.
- There were two active floor objects with the same mesh and transform:
  - `SM_Floor_exterior5 (1)`
    - material: `Assets/UE_Export/Materials/M_Concrete_Tiles_Inst.mat`
  - `SM_Floor_exterior5`
    - material: `Assets/Materials_new/PsychedelicFragments_FloorTEST.mat`
- Because they were stacked on top of each other, the build could end up showing the darker concrete floor instead of the psychedelic one.

### Resolution
- The duplicate concrete floor object was disabled in `MainScene`:
  - disabled: `SM_Floor_exterior5 (1)`
  - kept active: `SM_Floor_exterior5`
- After that change, the build showed the intended floor shader correctly.

### Important current material state
- During diagnosis, `Assets/Materials_new/PsychedelicFragments_FloorTEST.mat` was changed from its original default values:
  - original:
    - `_ColorStrength = 0`
    - `_EffectOpacity = 0`
  - current:
    - `_ColorStrength = 0.45`
    - `_EffectOpacity = 0.8`
- The user liked this stronger default look and it was intentionally left this way for now.
- This means the floor now starts visibly psychedelic before runtime fade logic pulls it down.

### Runtime behavior note
- `Assets/_Scripts/Scripts_new/PsychedelicManager.cs` still drives the floor at runtime using:
  - `currentIntensity * floorMaxColor`
  - `currentIntensity * floorMaxOpacity`
- Since `currentIntensity` starts at `0`, the floor can still fade down when play begins.
- That fade-down is expected current behavior and is separate from the build visibility bug.

### Extra wiring note found during diagnosis
- `SimulationEffectController` in `MainScene` points at the inactive `ExperimentBrain` `PsychedelicManager`, not the active `PsychadelicManager` object.
- This looks like legacy/miswired scene data, but it did **not** appear to be the root cause of the floor build issue because that whole branch is inactive.
- Do not treat that as the first floor-shader fix next time.

## Non-blocking warnings currently known
- `CS8785` source-generator warning from `AttributeBasedFieldGenerator`
- obsolete API warnings in:
  - `Assets/_Scripts/PagodaGame/PagodaGameManager.cs`
  - `Assets/Manus/unity-plugin/Scripts/Utility/ComponentUtil.cs`
- unused-field warnings in:
  - `Assets/_Scripts/ExperimentGames/PoolParty/PoolPartyGameController.cs`
  - `Assets/Manus/unity-plugin/Scripts/Interaction/MovableObject.cs`
  - `Assets/_Scripts/PagodaGame/SpherePiece.cs`

## Known project caveats
- Build settings previously appeared mismatched with actual active scene usage. Re-check before any real build/export.
- `MainScene` is the practical working scene even though legacy scenes and old systems still exist.
- Do not assume a bug is purely in the new system without checking legacy scene objects/components still active in `MainScene`.

## Practical resume plan
1. Open `MainScene`.
2. Start with `Pilot/Test`.
3. Use `Pool Party Only` when tuning throw behavior.
4. Check:
   - meaningful throw threshold feel
   - `TRY AGAIN` on close drops
   - pushbutton reset only during retry state
   - `NEXT ROUND` flash after first impact, not release
5. If behavior feels wrong, inspect `PoolPartyGameController.cs` before changing global/shared systems.

## Inverted Manus hands investigation

### Current conclusion
- The inverted-hand issue is more likely caused by `Manus_VRPlayer.prefab` orientation/basis changes than by the latency system.
- The latency system in `ExperimentSessionManager.cs` does not add any extra rotation offset. It buffers and replays the current local transforms of the selected hand hierarchy.
- Because the inversion also appears in condition `A` (`0 ms` delay), latency is not the strongest root-cause candidate.

### Relevant files
- `Assets/_Prefabs/VR/Manus_VRPlayer.prefab`
- `Assets/_Scenes/MainScene.unity`
- `Assets/_Scripts/RotateHand.cs`
- `Assets/_Scripts/ExperimentGames/Core/ExperimentSessionManager.cs`
- `Assets/Manus/unity-plugin/Scenes/InteractionScene.unity`

### Important prefab history finding
- Older working `Manus_VRPlayer.prefab` version (`65a2ff2`) used an extra intermediate hand parent transform with approximately `-90` yaw.
- In the newer prefab, that helper transform was removed.
- Both hands were reparented directly under the player root.
- The left hand root was forced to `180` degrees on X.
- The right hand root stayed identity.
- This is a strong basis/orientation change and is a plausible direct cause of the hand inversion.

### Why latency is probably not the root cause
- `ExperimentInteractionLatencyManager` installs `ExperimentDelayedHierarchyPose` on active hand skeletons.
- `ExperimentDelayedHierarchyPose` only captures and reapplies:
  - `localPosition`
  - `localRotation`
  - `localScale`
- With `0 ms` delay, it clears frame history and does nothing else.
- Therefore, if hands are already facing the wrong way in condition `A`, the delay code is preserving a bad basis, not creating it.

### Rotation workaround note
- `Assets/_Scripts/RotateHand.cs` was added as a workaround and simply does:
  - world rotation to `Quaternion.Euler(180, 0, 0)`
- This is not a robust fix for a hierarchy-basis problem.
- Commit history already indicates this workaround failed:
  - `3764a44 Hand Rotation Fix`
  - `19c24e4 Lab PC Work - Rotate fix not working`

### Demo scene comparison
- `Assets/Manus/unity-plugin/Scenes/InteractionScene.unity` also instantiates the same `Manus_VRPlayer` prefab guid.
- If hands are inverted there too, the problem is very likely in the shared prefab, not only in `MainScene`.
- This should be rechecked in the lab.

### Stale scene override note
- `MainScene.unity` still contains prefab-instance overrides that refer to an older removed helper transform from `Manus_VRPlayer`.
- Even if Unity tolerates them, this is not clean and may contribute to confusing runtime behavior.

### Recommended fix order on the lab PC
1. Revert `Assets/_Prefabs/VR/Manus_VRPlayer.prefab` hand hierarchy/orientation to the older working basis from commit `65a2ff2`.
2. Remove or disable the ad hoc `RotateHand` workaround from the active hand path.
3. Clean/reapply the `Manus_VRPlayer` instance in `MainScene` so stale overrides are not carried forward.
4. Retest both:
   - `Assets/_Scenes/MainScene.unity`
   - `Assets/Manus/unity-plugin/Scenes/InteractionScene.unity`
5. Only if inversion still remains after the prefab cleanup, inspect Manus plugin-side hand basis assumptions.

### Exact older `Manus_VRPlayer` values to restore first
- Source commit for reference: `65a2ff2`

#### Intermediate helper transform
- Restore the extra intermediate transform under the player root.
- Older values:
  - `m_LocalRotation = {x: 0, y: -0.7071068, z: 0, w: 0.7071068}`
  - `m_LocalPosition = {x: 0.025970772, y: 0, z: -3.0612772}`
  - `m_LocalScale = {x: 1, y: 1, z: 1}`
  - `m_LocalEulerAnglesHint = {x: 0, y: -90, z: 0}`
- In the older working prefab this helper was the parent of both hands.

#### Left hand root under that helper
- Parent:
  - old parent was the intermediate helper transform, not the player root
- Older values:
  - `m_LocalPosition = {x: 3.05992, y: 0, z: 0.09500003}`
  - `m_LocalRotation = {x: 0.70710784, y: 0, z: 0.70710576, w: 0}`
  - `m_LocalEulerAnglesHint = {x: 180, y: 0, z: 0}`

#### Right hand root under that helper
- Parent:
  - old parent was the intermediate helper transform, not the player root
- Older values:
  - `m_LocalPosition = {x: 3.05992, y: 0, z: 0.09500003}`
  - `m_LocalRotation = {x: 0, y: -0.70710576, z: 0, w: 0.70710784}`
  - `m_LocalEulerAnglesHint = {x: 0, y: 0, z: 0}`

#### Newer suspicious values to compare against
- Current/newer prefab direction to avoid if restoring the old basis:
  - helper transform removed
  - hands parented directly under player root
  - left hand root effectively `180` on X at zeroed local position
  - right hand root identity at zeroed local position

### Lab recheck instruction
- Recheck thoroughly before changing anything else.
- The lab-side pass should verify, in this order:
  1. `InteractionScene` with condition-equivalent baseline behavior
  2. `MainScene` in condition `A` (`0 ms`)
  3. only after hand orientation is correct, retest delay conditions `B` and `C`
- If hands are still inverted in both `InteractionScene` and `MainScene` after restoring the old prefab basis, then escalate to Manus plugin-side investigation.
- Do not assume the delay system is responsible unless the baseline `A` condition is clean and inversion appears only after delay is enabled.

### Practical caution
- Prefer fixing this at prefab/scene wiring level first.
- Do not patch Manus plugin logic unless the prefab cleanup fails.
- If sensorimotor delay still feels too heavy after orientation is fixed, inspect the interaction latency system separately. That is likely a different problem.

## Manus instructions (working baseline, 2026-03-31)

### What actually fixed the hand orientation
- The hand orientation problem was resolved in practice by rotating the hands in Manus Dev Tools.
- The historical commit/prefab rollback experiments were useful for diagnosis, but they were not the final practical fix.
- Do not assume the old commit mix is the real solution. Treat Manus Dev Tools orientation as part of the current working lab setup.

### Current MainScene note to preserve
- A separate left-hand issue remained after the Manus Dev Tools adjustment: on Play, the left hand could drop underground in `MainScene`.
- The concrete fix for that was in `Assets/_Scenes/MainScene.unity` only.
- `MainScene` had been overriding the left outer hand root to identity rotation, while the current shared player prefab expected that left root to be flipped on X.
- The working left-hand root override in `MainScene` is:
  - target `234285477318716455`
  - `m_LocalRotation.w = 0`
  - `m_LocalRotation.x = 1`
  - `m_LocalRotation.y = 0`
  - `m_LocalRotation.z = 0`
  - `m_LocalEulerAnglesHint.x = 180`
- After that change, the left-hand underground issue was resolved.

### Hand motion mode note
- Hand motion was left on `Auto` in `MainScene` because that is what the user wanted to keep.
- Current `MainScene` values still use `handMotion = 4` (`Auto`) on the active hand skeleton overrides.
- Do not change this casually if the current tracker/glove behavior is working.

### If Manus hands break again, use this order
1. Check whether the Manus Dev Tools hand rotation adjustment is still applied.
2. Test `Assets/Manus/unity-plugin/Scenes/InteractionScene.unity` first.
3. Then test `Assets/_Scenes/MainScene.unity`.
4. If the problem appears only in `MainScene`, inspect scene-instance overrides before touching the shared prefab or Manus plugin.
5. Check the left outer hand root override in `MainScene` first. It should not be identity if using the current shared player prefab.
6. Only if both scenes are wrong again, revisit shared prefab basis and Manus-side calibration.

### What not to blame first
- Do not blame the latency system first for baseline hand orientation or underground-hand issues.
- `ExperimentSessionManager.cs` delay logic buffers and reapplies the current transforms; it is more likely to preserve a bad basis than create one from nothing.
- Always compare baseline/no-delay behavior before changing latency code.

### Useful files for future Manus debugging
- `Assets/_Scenes/MainScene.unity`
- `Assets/_Prefabs/VR/Manus_VRPlayer.prefab`
- `Assets/Manus/unity-plugin/Scenes/InteractionScene.unity`
- `Assets/_Scripts/ExperimentGames/Core/ExperimentSessionManager.cs`
- `Assets/_Scripts/Diagnostics/ManusRuntimeDiagnostics.cs`

### Useful reminder
- There are still stale-looking scene overrides in `MainScene` that refer to older helper-transform history.
- Do not clean those blindly if the current lab setup is working.
- If a Manus issue returns, make one minimal scene-level change at a time and retest immediately.

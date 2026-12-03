# AvernesTreiner v0.9.37 — regression checklist

Target: GTA V Legacy Story Mode build 1.0.2245.0, ScriptHookVDotNet 2.10.13, NativeUI 1.9.0.

## Appearance editor
- Drawable and texture lists contain only indices reported by the active protagonist model.
- Invalid drawable/texture combinations are rejected without a success notification.
- Prop texture list contains only the available textures; None removes the prop and does not expose phantom texture indices.
- Reset Appearance restores the model default outfit and clears supported props.
- Change Tops/Undershirt repeatedly and confirm masks, armor, bags and decals do not accumulate; check all three protagonists.

## Nitro and vehicle protection
- Hold NumPad 0 and verify the handling-derived top-speed modifier raises the vehicle beyond its stock 260–300 km/h ceiling; release it and verify both the original handling top speed and MaxSpeed are restored.
- Switch vehicles and exit the vehicle while Nitro is active; confirm no speed override leaks to the next vehicle.
- Vehicle God Mode: collide repeatedly at low/high speed; verify scratches/deformation are repaired quickly and normal damage returns when disabled.

## Aim Bot and weapons
- Aim at ordinary neutral civilians, hostile NPCs, mission enemies, friends, bodyguards and animals. Only eligible human NPCs should be tracked.
- Give All Weapons skips hashes unavailable on build 1.0.2245.0; verify no repeated false verification warnings.

## Teleport and respawn
- Use 3m Forward repeatedly; movement must remain controllable and must not snap back.
- Test waypoint and named destinations; verify no repeated teleport after completion.
- Test Mount Chiliad summit and Humane Labs main laboratory interior; confirm arrival in the main hall past the elevator.
- Die/respawn after teleporting and verify nearby ground collision and textures load.
- Confirm focus/scene streaming is released after success, timeout, cancellation and script unload.

## Diagnostics and lifecycle
- Trigger appearance, teleport, Nitro and Vehicle God Mode actions; verify their areas appear in AvernesBags\Logs.
- Confirm module initialization and feature events are recorded in the diagnostics log.
- Reload/unload the script cleanly; inspect Session.active and prior-session warnings. A marker after a forced process kill/crash remains expected evidence, not proof of a trainer defect.

Static build/CI does not replace GTA V in-game testing.


## v0.9.37 regression additions

- [ ] Player God Mode is restored after death/respawn, including when GTA reuses the same ped handle.
- [ ] Reload Settings re-applies Player God Mode from Config.ini to the active protagonist.
- [ ] Skin Changer selector refreshes do not recursively trigger NativeUI change handlers.
- [ ] Clothing drawable/texture combinations are checked on Franklin, Michael and Trevor; no missing torso/legs/feet geometry.
- [ ] Teleport and respawn collision refresh do not clear each other's streaming focus.
- [ ] Failed spawned-vehicle deletion stops retrying after the bounded retry limit and leaves the entity tracked.
- [ ] Nitro on/off, water collisions and teleport do not leave vehicle damage protection enabled when Vehicle God Mode is off.
- [ ] Peaceful ambient NPCs are valid Aim Bot candidates; animals, friends and bodyguards remain excluded.

- [ ] Trailer/seatless vehicle models spawn without attempting to place the protagonist in a driver seat; ordinary cars and boats still enter the driver seat normally. Verify the same behavior when spawning a trailer/special vehicle from Saved Vehicles.

- [ ] Trigger a protagonist death/respawn or model switch while Vehicle God Mode, Nitro, and Drift Mode have been used; verify temporary vehicle proofs, strong state, speed limit, and reduced grip are restored when the player ped is unavailable.
- [ ] Confirm the pinned-build vehicle catalog contains 235 entries and does not offer `youga4` (The Contract, build 2545); validate every listed model in GTA V Legacy 1.0.2245.0 before release.
- [ ] Force a trainer-owned vehicle deletion failure (for example by keeping it occupied/mission-protected) and verify it is not retried in repeated five-attempt bursts; it remains tracked and is reconsidered after the 60-second cooldown.
- [ ] Switch between Michael, Franklin and Trevor with multiple owned weapons; verify all SHVDN2 `WeaponHash` entries and locally catalogued DLC weapons survive the swap, including non-selected weapons.
- [ ] Corrupt the primary Favorites.json while keeping a valid .bak; verify favorites recover and the corrupt primary is preserved as a .corrupt-* file.
- [ ] Corrupt both Favorites.json and Favorites.json.bak; verify existing files remain untouched and adding/removing favorites cannot overwrite them.
- [ ] Add/remove several favorites across repeated saves; verify each save succeeds, Favorites.json remains valid, and the previous valid catalog is retained in .bak (with .bak.previous as an older recovery point).
- [ ] Start saving a vehicle, enter its name, then exit or switch vehicles before confirming; verify the operation is cancelled and no different vehicle is saved.
- [ ] Start changing a vehicle plate, enter text, then exit or switch vehicles before confirming; verify the plate change is cancelled and no other vehicle is modified.
- [ ] Keep a valid SavedVehicles.json.bak while making the primary unreadable/locked; verify backup entries remain available in memory and automatic writes stay disabled if restoration cannot safely complete.
- [ ] Request a saved-vehicle spawn, then die before model streaming completes; verify the request is cancelled and no vehicle is spawned for a dead protagonist.

## Additional audit regressions

- [ ] Franklin: verify the newly excluded Tops, Torso, Legs, Undershirt and Armor drawable IDs cannot be selected; verify safe neighboring variants still apply without mesh clipping.
- [ ] Spawn several cars and motorcycles on level ground; verify the vehicle is settled before driver entry and does not vibrate or bounce after spawning.
- [ ] Drive a trainer-spawned vehicle into water; verify the trainer does not remove it during the first 10 seconds after submersion, and that normal cleanup occurs only after the delay when the vehicle is destroyed.
- [ ] Bodyguards: verify accuracy, combat ability and sustained fire improve against hostile NPCs; enter and exit the player's vehicle repeatedly and verify guards do not repeatedly cancel/reissue entry tasks or spam doors.
- [ ] Change tops and undershirts while wearing bags, armor and decals; verify the appearance editor preserves each independently selected component instead of resetting it to drawable 0.
- [ ] Exit the player's vehicle while a bodyguard is mid-entry; verify the guard completes the native entry transition and then exits once, without repeatedly reopening/cancelling the door task.
- [ ] Aim Bot: test peaceful relationship states 0 and 1, LIKE (2), NEUTRAL (3), hostile NPCs, player allies, bodyguards and wildlife. Peaceful/neutral humans should be eligible; explicit squad/friend groups and wildlife must remain excluded.
- [ ] Nitro: test sustained acceleration beyond 300 km/h across several vehicle classes; confirm no sudden speed wall and that original handling top speed and MaxSpeed are restored after release, vehicle switch, death and script unload.
- [ ] Double-Action Revolver and other affected pistols: compare first-shot input latency and subsequent cadence with trainer weapon options both enabled and disabled.
- [ ] Teleport: verify LSIA main terminal entrance and Humane Labs main hall coordinates in-game; confirm no rooftop spawn, closed-elevator obstruction or fall-through. Humane Labs now uses the lower tunnel/hall anchor beyond the elevator (3525.495, 3705.301, 20.992); confirm it places the player in the requested hall.

These checks are not marked passed by CI. Gameplay verification on GTA V Legacy build 1.0.2245.0 remains required.


## v0.9.37 targeted regression additions

- [ ] Change Tops and Undershirt repeatedly; verify masks, bags, armor and decals retain their exact prior drawable/texture after torso fallback validation.
- [ ] Change Tops/Undershirt with Franklin; verify excluded broken drawable IDs remain unavailable and safe neighboring variants still render without clipping.
- [ ] Spawn cars, motorcycles and large vehicles; verify collision is requested before creation settles, driver entry occurs after the 300 ms physics-settle window, and the vehicle remains stable afterward.
- [ ] Change protagonist or unload the script during the delayed vehicle-entry window; verify the spawned vehicle is retained and no stale ped/vehicle handle is used.
- [ ] Drive a trainer-spawned vehicle partially into water; verify the submerged-level check starts the 10-second cleanup delay before the vehicle is removed.
- [ ] Hold Position with bodyguards near hostile NPCs; verify defensive threat scans react within approximately 250 ms without repeated door-entry tasks.
- [ ] LSIA: verify the player appears at the main terminal entrance, not on the roof.
- [ ] Humane Labs: verify the player appears in the lower hall/tunnel beyond the elevator, not above the blocked elevator entrance.
- [ ] Nitro: test several vehicle classes beyond 300 km/h; verify the native top-speed modifier is applied and restored after deactivation, vehicle switch and script unload.
- [ ] Double-Action Revolver: verify whether the remaining slow firing cadence is caused by the game's single-action weapon metadata. Trainer-only fire-rate settings do not replace the game weapon metadata.

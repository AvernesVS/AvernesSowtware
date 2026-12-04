# AvernesTreiner 0.9.30 — GTA V Legacy in-game regression checklist

**Target:** GTA V Legacy Story Mode, build 1.0.2245.0, Windows 7 Pro SP1 x64, .NET Framework 4.8, ScriptHookVDotNet 2.10.13, NativeUI 1.9.0.

This checklist is for manual testing. A successful CI build verifies compilation and packaging, not runtime behavior inside GTA V.

## Installation and data safety
- [ ] Installer rejects a folder without GTA5.exe.
- [ ] Installer detects missing Script Hook V, ScriptHookVDotNet2.dll/ASI loader, NativeUI.dll or .NET Framework 4.8 and explains the missing dependency.
- [ ] Installing under Program Files requests an elevated process.
- [ ] Existing Documents\AvernesTreiner data is backed up and not overwritten by installation.
- [ ] Config.ini, SavedVehicles.json and WeaponInventory.json load normally.
- [ ] With an invalid primary SavedVehicles.json and a valid .bak, the valid backup is restored and the invalid primary is preserved.
- [ ] With both saved-vehicle files invalid, the trainer refuses to overwrite either file.
- [ ] The same recovery behavior applies to WeaponInventory.json.
- [ ] Uninstaller backs up the full Documents\AvernesTreiner directory, including WeaponInventory.json, and leaves original user data untouched.

## Player, weapons and teardown
- [ ] Vehicle radio controls still work after unloading the trainer.
- [ ] Infinite Clip can be enabled and disabled through Reload Settings without restarting GTA.
- [ ] Increased Fire Rate works with supported weapons; no unknown native is invoked.
- [ ] Recommended scopes/suppressors are applied by default; disabling Auto Recommended Attachments prevents new automatic component changes.
- [ ] Super Damage, Infinite Clip and fire-rate state return to safe defaults when the script is unloaded.
- [ ] World time, gravity, time scale and visual filter return to normal after unload.
- [ ] No weapon inventory data is overwritten when its primary and backup files are unreadable.

## Bodyguards
- [ ] Spawn one guard and a batch of multiple guards using the same model.
- [ ] Spawn while standing outdoors and inside an interior; verify no guard appears inside a wall or below the ground.
- [ ] Hold Position, spawn another guard, and verify the new guard stays at its spawn position.
- [ ] Attack a hostile target, spawn another guard, and verify the new guard attacks the same target.
- [ ] Switch back to Follow and verify all guards rejoin the player group.
- [ ] Dismiss All, then spawn a new guard and verify Follow is the default.
- [ ] Drive away from guards; stalled guards regroup near the moving vehicle without repeated teleport stutter.
- [ ] Verify neutral NPCs are not treated as hostile by squad targeting.

## Vehicle and customization
- [ ] Safe autopilot obeys traffic lights; Fast and Aggressive modes retain their selected behavior when the destination task is reissued.
- [ ] Default autopilot cruise speed matches the displayed 90 km/h.
- [ ] Change KM/H/MPH in Settings, open Vehicle, and verify the selected unit matches; repeat in the opposite direction.
- [ ] Apply Max Tuning: verify pure-black tint, requested yellow/black plate style and all four white neon positions.
- [ ] Change plate style manually; reopen the menu and verify the displayed selection matches the current vehicle.
- [ ] Verify Blue on White 3 / SA Exempt and North Yankton plate labels match their actual indices.
- [ ] Select Purple paint and verify the resulting paint is purple, not blue.
- [ ] Switch vehicles and reopen customization menus; neon, tint, tire protection, turbo, xenon, wheel type and tire style reflect the current vehicle.
- [ ] Change turbo/xenon and bulletproof tire settings; verify checkbox states stay synchronized.
- [ ] Verify Nitro restores the vehicle's original max-speed limit after releasing the key.
- [ ] Verify Super Torque restores the stock engine-power multiplier after releasing acceleration, changing vehicles or unloading the script.
- [ ] Confirm train locomotives/carriages are not offered through the ordinary road-vehicle spawner.

## Teleportation and world
- [ ] Teleport to several outdoor locations, including a rooftop and an elevated location.
- [ ] Teleport into an interior and verify the scene/collision loads before movement.
- [ ] Start a direct teleport and unload the script while streaming is pending; verify focus and scene streaming are cleaned up.
- [ ] Verify a failed collision load cancels the teleport instead of dropping the player through unloaded terrain.
- [ ] Verify waypoint teleport still works on land and over water.
- [ ] Verify Black & White, Cinematic and Sepia/Vintage filters match their labels.

## Final checks
- [ ] No regressions in saved vehicles, vehicle spawning, autopilot, speedometer, player abilities, bodyguard combat or diagnostics.
- [ ] Check logs under scripts\AvernesBags and confirm there are no repeated per-frame exceptions.


## 0.9.30 bodyguard regression checks
- Spawn the first bodyguard when the player has no existing group followers.
- Spawn up to seven bodyguards, including while Hold Position or Attack is active; the eighth request must be rejected.
- Switch protagonist while guards follow; verify guards leave the old group and join/follow the new protagonist.
- Activate Hold Position, then Regroup and Follow; verify the command succeeds even if the player group was empty.
- Spawn a squad in an interior, on a rooftop, and beside/in a vehicle; verify safe ground fallback or a clear failure notification.
- Spawn multiple guards repeatedly; verify they do not occupy the same position.
- Order guards into a moving vehicle; verify a nearby stalled guard boards a free seat rather than repeatedly teleporting behind it.
- Equip another weapon during combat; verify the guard does not forcibly switch from its current weapon.
- Kill a bodyguard; verify its corpse remains for approximately four seconds before cleanup.
- Trigger a repeated bodyguard tick error in a diagnostic build; verify throttled logs include the number of suppressed exceptions.


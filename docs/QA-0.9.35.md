# QA checklist — AvernesTreiner 0.9.35

Target: GTA V Legacy Story Mode, build 1.0.2245.0, ScriptHookVDotNet v2, NativeUI 1.9.0, .NET Framework 4.8.

## v0.9.35 Aim Bot regression checks
- [ ] Trigger five controlled Aim Bot errors within ten seconds, allow automatic disable, then manually re-enable; previous errors must not cause immediate auto-disable.
- [ ] Acquire a target, move it beyond 140 m; Aim Bot must stop tracking before the next 100 ms scan.
- [ ] Acquire a target, move it outside the camera cone; Aim Bot must stop tracking immediately on the next tick.
- [ ] Aim at an ordinary civilian with Civilians disabled; it must not be selected.
- [ ] Enable Civilians; only ordinary civilian male/female peds may be selected by this category. Neutral relationship value 3 alone must not qualify.
- [ ] Confirm police are not selected by default; enabling Police allows police/SWAT targets.
- [ ] Confirm player peds and members of the player's group are never selected.
- [ ] Switch targets between on-foot peds and vehicle occupants; vehicle occupants must be tracked at the head bone (above the former Spine3 torso point), and vehicle-class cache must not become stale.
- [ ] Rebuild the trainer menu repeatedly through Settings → Load Settings; Aim Bot menu appears once and checkbox events do not multiply.
- [ ] Test targets at high and low elevations; vertical tracking must reach targets without the old +35°/-75° clamp.
- [ ] Confirm Aim Bot never fires automatically.


Target: GTA V Legacy Story Mode, build 1.0.2245.0, ScriptHookVDotNet v2, NativeUI 1.9.0, .NET Framework 4.8.

## Static / CI verification
- [ ] Pinned dependency hashes and NuGet restore pass.
- [ ] .NET Framework 4.8 compilation succeeds.
- [ ] Localization keys in English and Russian are identical and release markers match VERSION.
- [ ] Core, PlayerStateService, ModelStreamingService, ModuleExecutionGuard and FavoritesModule regression assertions pass.
- [ ] Vehicle spawner and ramp paths use asynchronous model streaming; no blocking Request(timeout) remains.
- [ ] Safe vehicle deletion, saved-vehicle protections and module teardown assertions pass.
- [ ] Installer ZIP and full source archive are generated, validated and uploaded.
- [ ] The installer/uninstaller preserve Documents/AvernesTreiner data, including Favorites.json and SavedVehicles.json.

## Aim Bot and NPC reactions
- [ ] Aim Bot acquires the exact free-aim target and smoothly tracks it without firing automatically.
- [ ] Aim Bot fallback scanning acquires eligible NPCs in the configured target categories.
- [ ] Civilians flee when directly aimed at with a firearm; armed NPCs and police engage the player.
- [ ] Bodyguards in the player's group do not become hostile targets.

## Nitro and speedometer
- [ ] Hold NumPad0 with Nitro enabled; verify the temporary speed ceiling is set to 416.67 m/s (1500 km/h).
- [ ] Verify Nitro accelerates beyond the former ~540 km/h ceiling on a suitable road and vehicle; do not test near dense traffic or buildings.
- [ ] Release NumPad0; verify the temporary speed ceiling resets to the vehicle's handling default and the vehicle is not forcibly slowed.
- [ ] Disable Nitro while the key is held; verify the temporary speed ceiling is restored on the next tick.
- [ ] Switch vehicles while Nitro is active; verify the previous vehicle's speed ceiling is restored and only the current vehicle receives the temporary limit.
- [ ] Exit the vehicle and unload/reload the script while Nitro is active; verify the temporary speed ceiling is restored.
- [ ] Repeat tests at low and high frame rates; verify no NaN/Infinity values, script errors, freezes or crashes occur.
- [ ] Speedometer speed/unit and gear labels remain separate and legible at 720p, 1080p and ultrawide resolutions.

## Favorites
- [ ] Select an ordinary action in a submenu and press F9; it appears once in Favorite Functions.
- [ ] Press F9 on the same action again; it is removed.
- [ ] Open a favorite; the trainer navigates to the original menu and selects the original action rather than duplicating the action handler.
- [ ] Close and reopen the trainer; Favorites.json persists.
- [ ] Rebuild menus with Settings → Load Settings; favorites still navigate correctly.
- [ ] Switch language; verify the favorite resolves by its saved menu/item identity or reports that it is unavailable without opening an unrelated action.
- [ ] Corrupt Favorites.json while retaining a valid .bak; verify the backup loads and the corrupt primary is preserved as a timestamped file.
- [ ] Clear the favorites list; the empty-state row and F9 hint remain usable.

## Core, module lifecycle and player state
- [ ] Open/close/rebuild the trainer menu repeatedly; no duplicated menu actions, orphaned event handlers or stuck input controls.
- [ ] Trigger a settings reload; every module rebuilds or reloads without losing existing settings or saved data.
- [ ] Switch protagonists while God Mode, Invisibility, Unlimited Oxygen, Fast Swim and weapon modifiers are active; verify effects do not remain on the previous protagonist.
- [ ] Reload settings immediately after a protagonist switch; verify prior-ped effects are restored and the new active ped receives only the configured states.
- [ ] Enable God Mode and use Suicide; confirm death occurs and God Mode remains disabled after respawn/reload.
- [ ] Enable Never Wanted, then disable it; verify the original maximum wanted level is restored, including when that original value is zero.
- [ ] Start the trainer with Max Stats already enabled in Config.ini; verify all three protagonists receive all eight skills at 100%. Switch among Michael, Franklin and Trevor; verify the active hero remains maxed and only its eight stats are refreshed on the 15-second maintenance interval.
- [ ] Reload settings with Player checkboxes enabled and disabled; reopen Player menu and verify labels match active state.
- [ ] Toggle Mobile Radio on/off while on foot, enter/exit several vehicles, and verify vehicle radio controls remain enabled in vehicles while the on-foot toggle is honored.
- [ ] Unload/reload the script while in a vehicle and on foot; verify the radio input is left in the normal usable state.
- [ ] Unload/reload the script while effects are active; verify radio input, proofs, visibility, oxygen, weapon modifiers and global world state are restored.

## Vehicle spawning, ramps and deletion
- [ ] Spawn common vehicles, large vehicles and several models in quick succession; the menu remains responsive while models stream.
- [ ] Try an invalid/non-vehicle model, a train model and a model that fails to stream; verify no entity is created and the request queue returns to its prior size.
- [ ] Change protagonist or unload the script while a model is pending; verify the pending request is cancelled and no late spawn occurs.
- [ ] Create and clear stunt ramps while in a valid vehicle; clear ramps during a pending load and verify no late ramp appears.
- [ ] Create more than ten ramps; the tracked set remains capped and old ramp props are removed.
- [ ] Attempt ramp creation during a mission; verify it is refused.
- [ ] Delete a current vehicle; verify GTA first performs a normal player exit, then deletion occurs only after the player and all NPC occupants have left.
- [ ] Try deletion during a mission, with a saved vehicle, and with an occupied vehicle; verify protected vehicles are retained.
- [ ] Cancel/interrupt the exit sequence or switch protagonist; verify the pending deletion times out or is cancelled and never deletes a different entity that reused the handle.
- [ ] Verify spawned-vehicle cleanup, radio, Nitro, Super Torque, Drift Mode, Vehicle God Mode, seatbelt and autopilot after vehicle switches and script unload.

## Saved Vehicles and existing functions
- [ ] Save a vehicle with tuning, wheels, colors, windows, plates, extras, livery, neon and tire settings; reload it and verify all supported customization remains intact.
- [ ] Spawn saved vehicles while model streaming is slow; verify menu responsiveness, player/vehicle revalidation and cancellation on protagonist switch or script unload.
- [ ] Confirm SavedVehicles.json and its backup are preserved across installer update and uninstall backup.
- [ ] Verify Bodyguard spawn, squad capacity, Hold/Follow/Attack/Regroup, vehicle entry and protagonist switching.
- [ ] Verify weapon inventory persistence, attachments, infinite ammo/clip and fire-rate state after protagonist switch and unload.
- [ ] Verify direct and waypoint teleport collision streaming, cancellation and safe placement.

## Not verified by CI
A successful compile and static regression suite do not establish GTA native behavior, animation/task behavior, physics, vehicle occupancy edge cases, radio behavior, or frame-time impact. No GTA V in-game testing is claimed until this checklist is run in the target game build.

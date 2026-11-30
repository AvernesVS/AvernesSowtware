# AvernesTreiner v0.9.27 — manual QA checklist

Target: GTA V Legacy Story Mode, build 1.0.2245.0, ScriptHookVDotNet2, NativeUI, .NET Framework 4.8.

## Safety and compatibility

- [ ] Load the trainer and confirm the startup version is v0.9.27.
- [ ] Open Character Appearance. Confirm the unsafe whole-ped model replacement options are unavailable and the Story Mode safety explanation is visible.
- [ ] Confirm Michael, Franklin, Trevor identity, map, property icons, owned properties, missions and character-specific stats remain unchanged after opening/closing that menu.
- [ ] Toggle Action Notifications off, perform several trainer actions, and confirm action popups are suppressed.
- [ ] Toggle Action Notifications on and confirm action popups return.
- [ ] Save settings, reload the script and confirm the notification preference persists.

## Vehicle spawning and tuning

- [ ] Spawn one vehicle while on foot; confirm it appears ahead with no overlap.
- [ ] Spawn several vehicles in succession; confirm each gets a clear, separated position.
- [ ] Stand in a congested area; confirm the trainer refuses to spawn when no clear position is found.
- [ ] Max-tune an off-road vehicle; verify available off-road wheel category and compatible armor/body upgrades.
- [ ] Max-tune a known drift model (Futo, ZR350, Remus or RT3000); verify tuner wheel category.
- [ ] Max-tune a sports car and a supercar; verify sport/high-end wheel categories and compatible upgrades.
- [ ] Before each max-tune test, note the current horn. Confirm the horn selection and sound remain exactly unchanged.
- [ ] Confirm max tuning does not throw errors on vehicles with missing or unsupported mod slots.

## Vehicle God Mode and radio

- [ ] Enable Vehicle God Mode, collide with traffic and barriers at low and high speed; inspect body, engine, tires and detachable parts; check that broken glass is restored on the next maintenance pass (about 250 ms).
- [ ] Drive through a train collision test; check whether all windows remain intact. Record any glass damage: the current implementation does not use the glass-processing suppression native.
- [ ] Enable Vehicle God Mode on a vehicle with existing visual damage and verify whether deformation marks are cleared or remain.
- [ ] Disable Vehicle God Mode and confirm normal vehicle damage behavior returns.
- [ ] Enter a personal vehicle and a trainer-spawned vehicle; confirm radio controls and Q station switching work immediately.
- [ ] Change stations repeatedly and confirm the trainer does not force the radio back to a preset station.

## Regression and performance

- [ ] Verify bodyguards, saved vehicles, teleport, weapons, player stats and all existing menu functions still work.
- [ ] Leave an unoccupied trainer-spawned vehicle more than 150 m away and wait through the cleanup delay; confirm only eligible trainer-managed vehicles are removed.
- [ ] Confirm saved vehicles, occupied vehicles, moving vehicles and unrelated world vehicles are never removed.
- [ ] Repeat the previous explosion/performance stress test and compare frame pacing with v0.9.26.
- [ ] Unload/reload the script while Vehicle God Mode, Drift Mode, Autopilot and spawned ramps are active; confirm temporary state is restored.

## Evidence required

Record the result for each item as Pass / Fail / Not tested. Attach the latest `AvernesBags` diagnostics log for any failure. CI compilation is not a substitute for in-game verification.

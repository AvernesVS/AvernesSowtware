# AvernesTreiner v0.9.28 — manual QA checklist

Target: GTA V Legacy Story Mode, build 1.0.2245.0, ScriptHookVDotNet2, NativeUI, .NET Framework 4.8.

## Installer and settings
- [ ] Installer title and banner both show v0.9.28.
- [ ] Settings speed-unit title and values do not overlap at the normal game resolution.
- [ ] Switch KM/H and MPH, save settings, reload the script and confirm the selected unit persists.

## Maximum vehicle tuning
- [ ] Test a sedan, off-road vehicle, sports car and supercar.
- [ ] Confirm maximum limo tint is visibly applied.
- [ ] Confirm the yellow/black plate style changes and remains selected after reopening the plate menu.
- [ ] Confirm the plate text remains valid and is not reset.
- [ ] Confirm all four neon tubes are enabled and the neon color is white.
- [ ] Record the horn before tuning and confirm its sound is unchanged.

## Vehicle God Mode — hard collision test
- [ ] Enable Vehicle God Mode and collide with a pole at 100–200 km/h, including a sideways impact.
- [ ] Confirm engine/body health do not decrease and cosmetic collision marks are removed on the next maintenance pass.
- [ ] Repeat with a train collision; inspect all windows and detachable parts.
- [ ] Disable God Mode and confirm normal damage behavior returns.
- [ ] Check that vehicle tuning, plate, tint and neon remain unchanged after automatic repair.

## Flooded trainer-spawned vehicle cleanup
- [ ] Spawn a trainer vehicle, drive it into deep water until the engine fails, then move/leave it on dry land.
- [ ] Exit the vehicle and confirm it is removed.
- [ ] Confirm an occupied vehicle is never deleted while a player or NPC remains inside.
- [ ] Confirm personal, saved and unrelated world vehicles are unaffected.

## Bodyguards
- [ ] In normal follow mode, let an NPC attack/shoot the player; confirm guards respond promptly without a manual command.
- [ ] Confirm neutral pedestrians are not attacked.
- [ ] Confirm explicit Assault Nearest and Hold Position commands still work and are not overridden.
- [ ] Confirm guards resume following after the threat is eliminated.

## Regression and performance
- [ ] Re-run the v0.9.27 vehicle spawn spacing, radio Q, action notification, saved vehicle and performance tests.
- [ ] Repeat the explosion stress test and compare frame pacing with v0.9.26.
- [ ] Check GTA V/scripts/AvernesBags/Logs after any failure.

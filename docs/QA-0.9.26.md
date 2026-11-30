# AvernesTreiner 0.9.26 — Manual Regression Checklist

Target: GTA V Legacy Story Mode, build 1.0.2245.0, ScriptHookVDotNet v2, .NET Framework 4.8.

A successful CI build verifies compilation and static regression guards. It does not replace in-game testing.

## 1. Upgrade and startup
- [ ] Install 0.9.26 over 0.9.25 without deleting Documents\\AvernesTreiner user data.
- [ ] Confirm the startup notification and menu subtitle show 0.9.26.
- [ ] Open/close the menu repeatedly; verify there are no freezes or crashes.
- [ ] Confirm logs are written to scripts\\AvernesBags\\Logs.

## 2. Vehicle cleanup regression
- [ ] Spawn a vehicle through the trainer and leave it parked more than 150 metres away; confirm normal cleanup behavior after the configured delay.
- [ ] Spawn a vehicle, destroy it, and confirm cleanup removes its tracked record without affecting nearby traffic.
- [ ] Spawn multiple trainer vehicles and verify each is tracked and cleaned independently.
- [ ] Save a vehicle through Saved Vehicles and confirm automatic cleanup never deletes that saved vehicle.
- [ ] Start and finish a mission with trainer-spawned vehicles present; confirm occupied vehicles are never deleted.
- [ ] Drive a trainer-spawned vehicle while cleanup is pending; confirm the final deletion check cancels deletion.
- [ ] If reproducible, stress entity creation/destruction by repeatedly spawning and deleting vehicles, then verify cleanup does not delete unrelated traffic after handle reuse.

## 3. Existing feature smoke tests
- [ ] Test vehicle God Mode, Drift Mode, Seatbelt, Auto Repair, Auto Flip and Super Torque; verify each can be disabled and restores normal behavior.
- [ ] Unload/reload the script while Vehicle God Mode, Drift Mode, Seatbelt, Super Torque, Autopilot and spawned ramps are active; verify vehicle/player state is restored, autopilot stops, ramps are removed, and no stale deletion queue remains.
- [ ] Test Saved Vehicles spawn, customization, rename and delete; confirm saved data remains intact after restart.
- [ ] Test bodyguard spawn, follow, Hold Position, Assault Nearest, vehicle boarding, dismissal and God Mode Squad.
- [ ] Test player God Mode, Invisibility, Fast Swim, Unlimited Oxygen, Mobile Radio, Never Wanted and Max Stats.
- [ ] Test weapon inventory persistence, Infinite Ammo, Infinite Clip, Anti-Recoil and Increased Fire Rate.
- [ ] Test waypoint teleport and fixed-location teleport; confirm no unsafe fall or loss of vehicle.
- [ ] Test language switching and settings reload.

## 4. Failure report
For any failed test, provide the checklist number, exact steps, active character, location, repeatability, and the latest files from scripts\\AvernesBags\\Logs.

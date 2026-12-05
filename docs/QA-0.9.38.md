# AvernesTreiner v0.9.38 — QA checklist

Base: the user-supplied v0.9.37 installer and its matching source branch. Scope: correct Nitro's native usage, remove its hard speed ceiling, isolate braking/reverse from Nitro, and preserve Aim Bot, Autopilot and all unrelated features.

## Confirmed root cause

- SHVDN's `Vehicle.EnginePowerMultiplier` calls `MODIFY_VEHICLE_TOP_SPEED`; its argument is a percentage change, not an engine-torque multiplier. Passing `12.0f` therefore requested a 12% top-speed change and did not provide the intended Nitro torque.
- Nitro now calls `SET_VEHICLE_CHEAT_POWER_INCREASE` with `1.8f` every active frame. The native documentation identifies 1.0 as stock and 1.8 as the upper value used in decompiled scripts.
- Nitro applies a temporary `MODIFY_VEHICLE_TOP_SPEED` change of +700% while Nitro is actually delivering power. This corresponds to an eightfold top-speed target (180 km/h to 1440 km/h); no `SET_VEHICLE_MAX_SPEED` hard ceiling is installed.
- Both temporary changes are restored on key release, braking/reverse, vehicle switch/exit, settings reload, missing player state and module abort.
- Nitro does not write forward speed or apply a frame-by-frame force. Braking and reverse remain under normal game control.
- Auto-Flip is suppressed only while Nitro is actually applying power, not merely while NumPad 0 is held.
- Passenger-car occupant aim offset remains 0.25 m; heavy trucks retain 0.45 m; other classes retain 0.50 m.
- v0.9.37 autopilot key-conflict/recovery fixes, Max Tuning safeguards, menus, config keys, saved-data formats and installer behavior remain intact.

## Automated checks

- .NET Framework 4.8 compilation.
- Existing regression assertions, localization parity, installer validation and source archive validation.
- Static checks verify the torque native is called from the active Nitro tick, the top-speed modifier is temporary, no hard speed cap is installed, and release/vehicle-switch/abort cleanup exists.
- Static checks ensure Nitro does not use `SET_VEHICLE_FORWARD_SPEED` or per-frame force.

## In-game tests (GTA V Legacy 1.0.2245.0)

1. In a long, clear straight, hold accelerator + NumPad 0. Verify strong acceleration and a speed substantially above the former 180 km/h ceiling; record the highest stable speed. The 1440 km/h target is not claimed until measured in-game.
2. Release NumPad 0 while accelerating. Confirm the temporary top-speed modifier and torque boost stop immediately, with no speed snap or loss of normal acceleration.
3. Hold NumPad 0 while pressing S/brake. Confirm braking remains effective and the vehicle does not become stuck near 7 km/h.
4. Hold NumPad 0 while reversing. Confirm reverse remains normal and no forward Nitro torque is applied.
5. Switch vehicles, exit the vehicle, disable Nitro in settings and reload settings while Nitro is active. Confirm no modifier leaks to another vehicle.
6. Enable Super Torque, test it separately, then test Nitro + Super Torque. Confirm Nitro's temporary top-speed modifier is not overwritten; Super Torque resumes after Nitro is released.
7. Test Auto-Flip on a stationary overturned vehicle, then with Nitro held but no accelerator, and with Nitro actively accelerating. Auto-Flip must work when Nitro is not applying power and must not interrupt active high-speed driving.
8. Aim Bot: on foot, target hostile drivers in passenger cars and heavy trucks. Confirm the passenger-car point stays inside the cabin and the truck correction remains unchanged.
9. Re-run the v0.9.37 regression checklist for Autopilot, vehicle jump/horn key conflicts, Max Tuning and unrelated trainer functions.

## Release gate

CI success verifies compilation and package checks only. Nitro acceleration, stable 1440 km/h operation, braking/reverse behavior, Auto-Flip and in-game Aim Bot accuracy remain unverified until the manual tests above are completed.

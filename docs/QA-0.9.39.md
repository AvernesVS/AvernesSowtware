# AvernesTreiner v0.9.39 — QA checklist

Base: v0.9.38 commit `2581e71cb1d628a132eb568046f0c4025d5670b3`. Scope: correct Nitro torque/top-speed control, reverse input handling, Super Torque arbitration and the Auto-Flip/Nitro gate. Preserve unrelated modules, menu structure, config keys, saved data formats and installer behavior.

## Changes

- Nitro now uses `SET_VEHICLE_CHEAT_POWER_INCREASE` with 1.8x torque while the player supplies a drive input.
- The previous `EnginePowerMultiplier = 12.0f` path was not a 12x torque multiplier: it routes through `MODIFY_VEHICLE_TOP_SPEED`. Nitro now explicitly applies a 700% drivetrain/top-speed change on activation and restores it with 0 on release.
- The temporary maximum-speed safety ceiling is 500 m/s (1800 km/h). This is a cap, not a promised achievable speed.
- No `SET_VEHICLE_FORWARD_SPEED` or per-frame force is used by Nitro. Acceleration remains under the game's drivetrain/physics simulation.
- Forward acceleration requires W/VehicleAccelerate in a forward gear. Reverse acceleration requires S/VehicleBrake while the transmission reports gear 0. S in a forward gear remains ordinary braking and does not activate Nitro.
- Super Torque uses 1.5x torque when enabled and driving. Nitro has priority at 1.8x; Super Torque resumes after Nitro is released.
- Nitro drivetrain changes, speed cap and torque are restored on Nitro release, vehicle switch/exit, invalid player state and module abort.
- Auto-Flip is suppressed only while Nitro torque is actively applied. Its high-speed (<20 m/s gate) and autopilot protections remain.
- Aim Bot and autopilot source paths are unchanged from v0.9.38.

## Automated checks

- .NET Framework 4.8 compilation.
- Localization parity, config/version validation, installer ZIP and source archive validation.
- Static regression checks verify the torque native, top-speed adjustment and restoration, reverse/forward input distinction, absence of forced velocity writes/forces in Nitro, and Auto-Flip gating.

## In-game tests (GTA V Legacy)

1. Use a standard sedan on a long straight. Hold W + NumPad 0. Confirm acceleration is clearly stronger than v0.9.38 and remains smooth; record speed and whether the vehicle stays controllable.
2. Keep accelerating and release NumPad 0. Confirm the added drivetrain/top-speed change and temporary speed cap are removed, with no speed or handling modifier leaking into normal driving.
3. Stop, select reverse and hold S + NumPad 0. Confirm reverse acceleration is increased and the car does not remain limited to walking speed.
4. While moving forward, hold S + NumPad 0. Confirm the car brakes normally and Nitro does not fight the brakes.
5. Enable Super Torque alone. Confirm increased acceleration. Then enable Nitro too: Nitro should take priority; after releasing Nitro, Super Torque should resume at its own level.
6. Activate Nitro, switch vehicles, exit and reload the script. Confirm no drivetrain multiplier or speed-cap state leaks to another vehicle.
7. Test Auto-Flip while upside down: (a) Nitro key held without throttle at low speed should not block Auto-Flip; (b) Nitro actively accelerating or speed at/above 20 m/s should keep the safety suppression; (c) autopilot should remain protected.
8. Re-test Aim Bot driver targeting and Autopilot route recovery. Their source logic was not changed; verify no regression.
9. Re-run the remaining v0.9.38 regression checklist for horn/jump conflicts, Max Tuning and unrelated vehicle functions.

## Release gate

CI verifies source compilation and package checks only. Nitro acceleration, reverse behavior, maximum achievable speed, handling stability and Auto-Flip require manual testing in GTA V Legacy. The 500 m/s value is only a safety ceiling, not a performance guarantee.

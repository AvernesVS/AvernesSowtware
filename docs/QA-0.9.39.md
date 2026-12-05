# AvernesTreiner v0.9.39 — QA checklist

Base: v0.9.38 commit `ecff55068f521af36225cb205e77e53aabf86bfc`. This is a focused maintenance release; Aim Bot, Autopilot and Auto-Flip behavior are not intentionally changed.

## Changes and rationale

1. **540 km/h Nitro ceiling:** v0.9.37 applied `SET_VEHICLE_MAX_SPEED` while Nitro was active. v0.9.38 removed that native, leaving the observed 150 m/s (540 km/h) entity ceiling. v0.9.39 restores the temporary native with a 400 m/s (1440 km/h) cap; the value is a cap, not a promise that every vehicle will reach it.
2. **Brake/reverse:** Nitro torque is explicitly set to stock 1.0 on every inactive, braking or reverse frame. Brake input is sampled across control groups 0–2 and the S key. Nitro speed modifiers are removed immediately when the condition stops being valid.
3. **Spawn under map:** both standard and saved-vehicle spawners request collision and require a successful ground-height query before creation. Persistent vehicles request collision streaming and are placed on the ground before seating the player.
4. **Vehicle disappears after crashes:** trainer cleanup no longer calls DELETE_VEHICLE / Vehicle.Delete for a tracked vehicle solely because it is dead or its engine health is <= -4000. It drops the trainer tracking reference and leaves wreck lifecycle to GTA.

## Automated checks

- .NET Framework 4.8 compilation.
- Existing regression assertions, localization parity, installer validation and source archive validation.
- Static checks for the 400 m/s temporary cap, 1.8/1.0 frame torque, brake/reverse input arbitration, ground-height/collision checks in both spawn paths, and no explicit deletion in the exploded-vehicle cleanup method.

## In-game tests — GTA V Legacy 1.0.2245.0

1. On the same vehicle and straight road used for v0.9.38, hold accelerator + NumPad 0. Verify the cap is no longer 540 km/h. Record actual top speed; 1440 km/h is the configured ceiling, not a guaranteed result.
2. Release NumPad 0 at speed. Verify no jerk and normal engine behavior returns.
3. Hold NumPad 0 + S while moving, then from a complete stop. Verify braking works and reverse engages; no creeping/stall around 7 km/h.
4. Test brake/reverse with Nitro enabled and disabled, using keyboard and controller if available.
5. Spawn a standard vehicle on a flat road, elevated road/bridge and sloped terrain. Verify it settles on the surface, not below the map.
6. Repeat with a Saved Vehicle.
7. Spawn and tune a vehicle, collide with it several times, exit, and remain nearby for at least 60 seconds. Verify the trainer does not delete the wreck. Also test a damaged but still running vehicle.
8. Move more than 150 m away and wait 60 seconds. Existing abandoned-vehicle cleanup is still expected to remove ordinary unprotected spawned vehicles under that condition.
9. Re-run Aim Bot, Autopilot, Auto-Flip, Max Tuning and the v0.9.38 release checks.

## Release gate

CI success proves compilation and static/package validation only. Nitro speed, reverse/braking, vehicle persistence after collision and spawn collision behavior require in-game validation. Do not label these runtime behaviors as verified until tested in GTA V Legacy.

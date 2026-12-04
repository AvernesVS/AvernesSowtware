# AvernesTreiner v0.9.37 — QA checklist

Base: v0.9.36. Scope: Nitro speed control, Aim Bot vehicle-occupant aim height, and the directly identified vehicle-control reliability issues. Existing modules, menus, config keys, saved data formats and installer behavior must remain intact.

## Changes

- Nitro now uses a time-based forward-speed ramp rather than a constant per-frame force. Target speed is 320 m/s (1152 km/h), with a 360 m/s (1296 km/h) hard ceiling and a 10 m/s² ramp rate.
- Nitro ramp respects braking and reverse gear. The temporary speed cap is restored on key release, vehicle exit/switch, settings reload and module abort. Releasing Nitro does not force the current speed back to stock.
- Normal vehicle occupants use a 0.50 m head-bone offset; heavy trucks retain the 0.45 m offset that passed the previous test.
- Space and horn do not cancel autopilot when Vehicle Jump or Horn Jump respectively owns that control.
- Autopilot stuck recovery no longer applies an abrupt speed/force kick and reissues the driving task no more frequently than every five seconds.
- Auto-Flip is suppressed during Nitro, autopilot and high-speed travel.
- Max Tuning reports per-slot failures and falls back to Sport wheels when a selected wheel category is unsupported.

## Automated checks

- .NET Framework 4.8 compilation.
- Existing static regression checks, localization parity, installer validation and source archive validation.
- Static checks for the bounded Nitro ramp, removal of per-frame Nitro force, key-conflict guards and version metadata.

## In-game tests (GTA V Legacy 1.0.2245.0)

1. Use a fast road vehicle on a long, clear straight. Hold NumPad 0 and verify speed passes 573 km/h and can exceed 1000 km/h; acceleration should be gradual, without an initial lurch.
2. Repeat in a second vehicle class. Check steering, braking, world streaming and game stability at high speed.
3. Release NumPad 0 at speed. Confirm Nitro stops without an abrupt speed reset and the vehicle remains controllable.
4. Exit the vehicle, switch vehicles and reload settings while Nitro is active. Confirm the temporary speed cap is cleaned up in each case.
5. Aim Bot: while on foot, target a hostile NPC in a normal car. Confirm the aim point is at the head/upper head area, not the torso or above the roof.
6. Repeat with a heavy truck. Confirm the previous working head correction remains accurate.
7. With Vehicle Jump and autopilot enabled, press Space: the vehicle should jump without an unintended autopilot cancellation. With Horn Jump and autopilot enabled, use the horn: it should jump without cancelling autopilot. Confirm E and the brake-hold cancellation still work.
8. Test Auto-Flip at low speed while overturned, then test Nitro/high-speed driving and autopilot. Auto-Flip must not reset vehicle orientation or interrupt those active states.
9. Test Max Tuning on a standard vehicle and an add-on vehicle. Confirm the horn remains unchanged, compatible upgrades apply, and unsupported wheel/mod slots do not crash the script.
10. Confirm unrelated trainer functions remain unchanged.

## Release gate

CI success verifies compilation and package checks only. Nitro exceeding 1000 km/h, high-speed crash resistance, handling stability and in-game aim accuracy remain unverified until the manual tests above are completed.

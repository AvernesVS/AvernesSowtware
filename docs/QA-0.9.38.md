# AvernesTreiner v0.9.38 — QA checklist

Base: v0.9.37. Scope: replace forced Nitro velocity writes with engine-power control, coordinate Nitro with Super Torque, and correct the passenger-car occupant aim point. Preserve all unrelated modules, menus, config keys, saved data formats and installer behavior.

## Changes

- Nitro no longer calls SET_VEHICLE_FORWARD_SPEED and does not apply a force. While NumPad 0 and accelerator are held, in forward gear and not braking, it applies the Nitro engine-power multiplier (12.0).
- The existing 360 m/s (1296 km/h) temporary speed ceiling remains active only while Nitro is held and is restored on release, vehicle exit/switch, and module abort.
- Super Torque remains 3.0 when active without Nitro. A single multiplier owner gives Nitro priority while both features are active, preventing either feature from overwriting the other's multiplier. The multiplier returns to the stock value when neither feature is active.
- Nitro does not boost while braking or in reverse. It requires accelerator input; holding Nitro alone does not propel the vehicle.
- Passenger-car occupant aim offset is reduced to 0.25 m to keep the aim point inside the cabin/windshield area. Heavy trucks retain the tested 0.45 m correction; other vehicle classes retain 0.50 m.
- All v0.9.37 fixes to autopilot key conflicts/recovery, Auto-Flip, Max Tuning and unrelated features remain unchanged.

## Automated checks

- .NET Framework 4.8 compilation.
- Existing static regression checks, localization parity, installer validation and source archive validation.
- Static checks ensure Nitro contains no SET_VEHICLE_FORWARD_SPEED native or per-frame force, and that Nitro/Super Torque share one multiplier arbitration path.
- Static checks preserve truck aim offset and verify the passenger-car-specific offset.

## In-game tests (GTA V Legacy)

1. In a long, clear straight, hold accelerator + NumPad 0. Confirm acceleration is strong and smooth, with no sudden speed assignment, vertical lift or vehicle flight. Record the highest stable speed.
2. Repeat with Franklin's special ability disabled and enabled. Confirm neither case launches the vehicle into the air.
3. Release NumPad 0 while accelerating. Confirm Nitro power stops, Super Torque remains 3.0 if enabled, and normal power returns if Super Torque is disabled.
4. Hold Nitro while braking; confirm no Nitro power boost. Select reverse and hold Nitro; confirm reverse behavior is unchanged.
5. Exit the vehicle, switch vehicles and reload settings while Nitro is active. Confirm the temporary speed ceiling is restored and no multiplier leaks to another vehicle.
6. Test Nitro and Super Torque separately and simultaneously. Nitro must take priority while held; Super Torque must resume at 3.0 after Nitro release if still enabled.
7. Aim Bot: on foot, target hostile drivers in compact/sedan/SUV/sports cars. Confirm the aim point remains inside the cabin and drivers are hit more reliably.
8. Repeat against heavy-truck drivers. Confirm the previously working truck correction remains unchanged.
9. Re-run the v0.9.37 regression checklist for autopilot, Auto-Flip, vehicle jump/horn key conflicts, Max Tuning, and unrelated trainer functions.

## Release gate

CI success verifies compilation and package checks only. Nitro acceleration, stable top speed, handling, Franklin ability interaction and in-game Aim Bot accuracy remain unverified until the manual tests above are completed.

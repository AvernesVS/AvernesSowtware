# AvernesTreiner v0.9.36 — QA checklist

Base: v0.9.35. Scope is limited to Nitro high-speed behavior and Aim Bot vehicle-occupant aim height. Existing trainer modules, menus, settings, and saved data formats must remain unchanged.

## Changes
- Nitro speed ceiling raised to 500 m/s (1800 km/h) while active; boost force increased from 6.93 to 28.0.
- Nitro limit is restored when the key is released, the player exits or changes vehicle, settings reload, or the script aborts.
- Aim Bot vehicle occupants use the head bone with a higher vertical offset: 0.35 m for normal vehicles and 0.45 m for heavy trucks. On-foot targeting remains unchanged.

## Automated checks
- .NET Framework 4.8 compilation.
- Existing static regression checks, localization parity, installer validation, and source archive validation.
- Confirm the build artifact contains the v0.9.36 DLL and installer.

## In-game tests (GTA V Legacy 1.0.2245.0)
1. Use a fast road vehicle on a long, clear straight; hold NumPad 0 and verify speed can pass 573 km/h and exceed 1000 km/h.
2. Repeat in a second vehicle class; watch for physics instability, world-streaming issues, or a game crash.
3. Release NumPad 0; confirm Nitro stops and the vehicle remains controllable without an abrupt speed reset.
4. Exit the vehicle, switch vehicles, and reload settings while Nitro is active; confirm the temporary speed limit is cleaned up.
5. Aim Bot: while on foot, target a hostile NPC in a normal car; confirm the aim point is visibly higher around the driver's/passenger's head.
6. Repeat with a heavy truck; confirm the head correction is higher without aiming above the occupant.
7. Confirm on-foot Aim Bot behavior and all unrelated trainer functions remain unchanged.

## Safety notes
- 1800 km/h is a configured ceiling, not a guarantee every vehicle can reach it. Handling data, traction, collisions, and world streaming can impose lower practical limits.
- Automated CI does not verify live GTA physics or guarantee crash-free behavior. In-game tests are required before calling the release stable.

# QA checklist — AvernesTreiner 0.9.31

Target: GTA V Legacy Story Mode, build 1.0.2245.0, ScriptHookVDotNet v2, .NET Framework 4.8.

## Static / CI checks
- [ ] .NET Framework 4.8 compile succeeds.
- [ ] Resource and localization validation succeeds.
- [ ] Installer ZIP and source archive are generated and validated.
- [ ] VehicleModule regression assertions pass.

## In-game regression checks
- [ ] Open/close Vehicle menu repeatedly, including immediately after protagonist switch and respawn.
- [ ] Trigger Repair & Wash, Max Tuning, God Mode, Flip, doors and ramp actions when player ped is valid; confirm no menu callback exception.
- [ ] Start Autopilot, cancel manually, remove waypoint, reach destination, die/respawn, and switch protagonist. Confirm manual control returns and no stale autopilot task persists.
- [ ] Start Autopilot with MPH selected; verify HUD speed uses MPH. Repeat with KM/H.
- [ ] Enable Auto-Flip and test while airborne, landing upside down, and stationary on uneven ground. It must not flip the vehicle in mid-air.
- [ ] Enable Traffic Rammer and test at very close range to another vehicle; confirm no NaN/physics impulse spike.
- [ ] Enable Super Torque and verify the applied multiplier matches the displayed 3x setting; disable it and confirm stock handling returns.
- [ ] Enable Vehicle God Mode, Nitro, Drift Mode and Seatbelt; switch vehicles, exit, die/respawn and unload the script. Confirm temporary state is restored.

## Not verified by CI
CI compilation and static assertions do not prove native runtime behavior, physics behavior, safe vehicle deletion, or streaming performance. No in-game testing is claimed until the checklist above is run in GTA V.

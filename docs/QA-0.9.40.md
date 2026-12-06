# AvernesTreiner 0.9.40 — QA checklist

Target: GTA V Legacy 1.0.2245.0  
Build: 0.9.40  
Base: 0.9.39 branch av ernes-treiner-v0.9.39-fix-from-v0.9.38

## 1. Nitro — reverse
- [ ] Enable Nitro and hold NumPad 0 while accelerating forward; confirm normal boost remains.
- [ ] Hold brake/reverse + NumPad 0 from a stop; confirm the vehicle accelerates backward.
- [ ] Continue reverse + Nitro; record peak reverse speed.
- [ ] Release NumPad 0; confirm boost stops immediately.
- [ ] Brake while travelling forward + NumPad 0; confirm forward braking is not overridden by reverse boost.
- [ ] Switch vehicles while Nitro is active; confirm modifiers do not remain on the previous vehicle.

## 2. Nitro — speed and stability (known unresolved items)
- [ ] Record maximum speed on a standard sports car without Franklin's special ability.
- [ ] Repeat with Franklin's special ability.
- [ ] Repeat on a vehicle with a higher body/ground clearance.
- [ ] Observe whether the vehicle is launched upward, when it happens, and whether it happens with Nitro disabled.
- [ ] Confirm whether the speed ceiling remains around 540 km/h.
- [ ] Record vehicle model, installed tuning, speed, ability state and road/terrain.

## 3. Aim Bot — manual camera control
- [ ] Enable Aim Bot and aim at a valid hostile NPC.
- [ ] Move the camera manually left/right and up/down while the target remains locked.
- [ ] Confirm the camera follows manual input instead of snapping back every frame.
- [ ] Stop manual input; confirm Aim Bot resumes smooth correction.
- [ ] Confirm target lock clears when aim input is released, as before.

## 4. Aim Bot — motorcycles
- [ ] Aim at a hostile NPC riding a motorcycle from medium range.
- [ ] Repeat at close range.
- [ ] Repeat while the motorcycle is moving toward and away from the player.
- [ ] Confirm the aim point stays on the rider rather than above the rider or on the bike body.

## 5. Regression
- [ ] Aim Bot still filters targets according to its existing target-category settings.
- [ ] Nitro forward acceleration still works.
- [ ] Braking forward does not trigger reverse Nitro.
- [ ] Autopilot, Auto-Flip and Max Tuning still work.
- [ ] Vehicle spawning and Saved Vehicles still work.
- [ ] Settings, RU/EN localization and menu navigation still work.
- [ ] No recurring exceptions appear in diagnostics during 15–20 minutes of play.

## Results to report
For each failed test, include the vehicle/NPC model, weapon (if relevant), speed or distance, whether Franklin's ability was active, and the exact sequence of inputs.

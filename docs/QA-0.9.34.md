# AvernesTreiner 0.9.34 — QA checklist

Target: GTA V Legacy Story Mode, build 1.0.2245.0, ScriptHookVDotNet 2.10.13, NativeUI 1.9.0, .NET Framework 4.8.

## Critical regression checks

- [ ] Aim Bot acquires neutral human NPCs when aiming.
- [ ] Aim Bot still acquires hostile NPCs and mission enemies.
- [ ] Aim Bot does not acquire animals.
- [ ] Aim Bot does not acquire the protagonist's bodyguards or allied relationship group.
- [ ] Aim Bot drops a target immediately if it becomes allied, invalid or dead.
- [ ] Aim Bot does not run while the player is driving and does not fire automatically.
- [ ] Nitro (NUMPAD 0) accelerates without imposing a forced MaxSpeed cap; release restores normal behavior.
- [ ] Aggressive Autopilot drives forward and overtakes; it does not remain in reverse.
- [ ] Safe Appearance opens and edits clothing components on the active protagonist.
- [ ] Safe Appearance edits hats, glasses, ears, watches and bracelets.
- [ ] Safe Appearance rejects unavailable drawable/texture indices without crashing.
- [ ] Switching Michael/Franklin/Trevor while the editor is open does not replace the ped model or break Story Mode identity.
- [ ] Waypoint teleport resolves ground/water or a nearby safe navmesh position before moving the player.
- [ ] Direct teleport does not move the player when no safe surface is found.
- [ ] Teleport cancels cleanly if the protagonist or current vehicle changes during streaming.
- [ ] Teleport timeout and script unload release focus and stop pending scene streaming.

## Existing functionality smoke test

- [ ] Mod loads and menu opens/closes.
- [ ] Player God Mode, Invisibility, Oxygen and Never Wanted still work.
- [ ] Vehicle spawning, saved vehicles and customization still work.
- [ ] Bodyguards, weapon features, favorites and settings still work.
- [ ] No new errors appear in AvernesBags after the test.

## Verification limits

CI compilation and static regression checks do not prove in-game behavior. The checklist above requires manual testing in GTA V Legacy Story Mode.

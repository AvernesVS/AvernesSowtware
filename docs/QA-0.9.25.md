# AvernesTreiner 0.9.25 — Manual Regression Checklist

Target environment: GTA V Legacy Story Mode, build 1.0.2245.0, ScriptHookVDotNet v2, .NET Framework 4.8. No third-party gameplay mods are required.

This checklist is for in-game verification. A successful CI build does not replace these tests.

## 1. Install, startup, and diagnostics

- [ ] Verify Fast Swim and Mobile Radio saved as enabled are active immediately after starting the script, without toggling them again.

- [ ] Install 0.9.25 over the previous AvernesTreiner version; verify the installer reports 0.9.25.
- [ ] Start Story Mode and open/close the trainer menu several times.
- [ ] Verify diagnostics are written under `scripts/AvernesBags/Logs`.
- [ ] If an old `AvermesBags` folder exists, verify its files are copied to `AvernesBags` without overwriting files already present.
- [ ] Reload/unload the script while features and bodyguards are active; verify no stale player effects or orphaned bodyguards remain.

## 2. PlayerModule

- [ ] Toggle God Mode on/off; repeat after switching protagonists.
- [ ] Enable God Mode, use Suicide, and verify death occurs; verify God Mode returns after respawn if still enabled.
- [ ] Toggle Invisibility on/off; switch protagonists while enabled and verify the new ped receives the setting.
- [ ] Toggle Fast Swim on/off and verify the multiplier resets when disabled and after script unload.
- [ ] Enable Unlimited Oxygen and remain underwater for more than 60 seconds; also test a sinking vehicle. Disable it and verify normal drowning behavior returns.
- [ ] Toggle Mobile Radio on/off; repeat after script reload.
- [ ] Enable Max Stats and verify all three protagonists' stats; disable it and verify the trainer stops enforcing maximum values.
- [ ] Enable Infinite Special Ability and verify only the active protagonist is affected; switch protagonists and retest.
- [ ] Test Never Wanted with the game's original wanted cap at 0, then at 5; toggle it off and verify the original cap is restored.
- [ ] Open the Player menu with a wanted level already active; verify the wanted selector reflects the game's current level.
- [ ] Add cash near the maximum money value; verify there is no integer overflow and the notification uses the selected language's number formatting.
- [ ] Use Clean Clothes after accumulating blood, dirt, wetness, and visible damage; verify the ped is cleaned.

## 3. BodyguardModule

- [ ] With a dead guard still awaiting cleanup, use Full Gang Armor; verify the notification excludes the dead guard.
- [ ] Enable God Mode Squad and test collision damage from a vehicle impact as well as bullets/explosions; disable it and verify normal damage returns.
- [ ] Use Assault Nearest while a guard has a pending vehicle-entry order; verify the stale entry order does not delay a later boarding command.
- [ ] Switch protagonists while Hold Position is active; verify saved guard positions remain intact after combat.
- [ ] Fill the player group with mission/story companions and verify the capacity notification explains that those companions occupy slots.

- [ ] Spawn one bodyguard and a full squad; verify the completion notification reports the actual number spawned.
- [ ] Queue several bodyguards in succession, including different models; verify the game does not freeze while models stream.
- [ ] Spawn seven bodyguards, then attempt an eighth; verify the eight-ped total limit (player plus seven guards) is respected.
- [ ] Queue a squad and immediately use Dismiss All; verify pending models are released and no delayed guards appear afterward.
- [ ] Kill a bodyguard; verify the dead ped is removed and tracking is cleaned.
- [ ] Use Dismiss All; verify all active guards are removed.
- [ ] With guards following, switch Michael → Franklin → Trevor; verify guards rejoin the active protagonist's group and continue following.
- [ ] Use Hold Position, move away, and trigger a hostile attack; verify guards engage only HATE targets or NPCs actively attacking the player.
- [ ] During Hold Position, place ordinary neutral pedestrians nearby; verify guards do not open fire on them.
- [ ] After a selected hostile target dies, verify guards return to their saved positions.
- [ ] Allow a guard to defend itself against an attacker; after combat ends, verify it returns to its saved position.
- [ ] Enter a multi-seat vehicle; verify guards take passenger seats without duplicate entry orders.
- [ ] Exit the vehicle; verify guards leave it.
- [ ] Switch directly from one vehicle to another without waiting on foot; verify guards leave the old vehicle and can enter the new one.
- [ ] Repeat with a one-seat motorcycle; verify guards do not remain stuck in the previous vehicle.
- [ ] Move far away while guards are following; verify guards already moving toward the player are not teleported unnecessarily.
- [ ] If a guard becomes genuinely stuck and far away, verify regroup teleport works without a noticeable hitch.
- [ ] Toggle God Mode Squad; verify it applies and resets correctly.
- [ ] Test script reload and protagonist switching during screen fades/cutscenes; verify no errors or orphaned entities.

## 4. Result reporting

For each failed test, record:
- test number;
- active protagonist and location;
- number of bodyguards and their weapon/model;
- exact action immediately before the failure;
- whether the issue repeats;
- relevant files from `scripts/AvernesBags/Logs`.

Do not add third-party mods while running this regression pass; they would make failures harder to attribute.

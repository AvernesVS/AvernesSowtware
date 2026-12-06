# AvernesTreiner v0.9.40

A GTA V Legacy Story Mode trainer based on Ynix Trainer v1.6.0.0 by Carlos (carlostmj).

## v0.9.40 — Nitro reverse support and Aim Bot control fixes

Manual regression checklist: [docs/QA-0.9.40.md](docs/QA-0.9.40.md).

- **Reverse Nitro:** recognizes deliberate reverse input and applies the existing Nitro torque/top-speed modifiers in reverse. Ordinary forward braking remains an immediate Nitro-off condition.
- **Aim Bot camera control:** keeps the selected target but yields camera movement whenever the player deliberately moves the look axes, allowing manual correction without disabling Aim Bot.
- **Motorcycle targeting:** removes the generic +0.50 m vehicle aim offset for motorcycle/bicycle riders; the rider's head-bone coordinate is used directly to avoid aiming above the target.
- **Preserved:** existing menu/config keys, Aim Bot target categories, Nitro activation key, vehicle modules, saved data formats and unrelated features.

**Known items still requiring investigation and in-game validation:** the reported ~540 km/h ceiling and upward vehicle launch at high speed (especially during Franklin's special ability). The 400 m/s native is a hard cap, not proof that the vehicle can reach that speed; MODIFY_VEHICLE_TOP_SPEED changes handling-related top speed and must be tuned without destabilizing vehicle physics.

**Verification:** source-level changes are committed to the 0.9.40 branch. Compilation, static regression checks, package validation and GTA V Legacy gameplay tests are still pending.

---

# Previous release: AvernesTreiner v0.9.39

A GTA V Legacy Story Mode trainer based on Ynix Trainer v1.6.0.0 by Carlos (carlostmj).


## v0.9.39 — Nitro speed cap, braking arbitration and vehicle spawn safety

Manual regression checklist: [docs/QA-0.9.39.md](docs/QA-0.9.39.md).

- **Nitro speed:** restores the missing temporary `SET_VEHICLE_MAX_SPEED` native and raises its cap to 400 m/s (1440 km/h). The 0.9.38 release removed the 0.9.37 native that had raised the vehicle above the observed 150 m/s (540 km/h) default ceiling.
- **Brake/reverse isolation:** checks brake input across all control groups and explicitly applies stock torque (1.0) every inactive/braking/reverse frame. Nitro cannot apply forward torque while braking or reversing.
- **Spawn safety:** regular and saved vehicle spawners now require a resolved ground height and request collision before creation. Persistent spawned vehicles keep collision streaming active and are placed on the ground before the player enters.
- **Crash persistence:** trainer cleanup no longer deletes a spawned vehicle solely because collision damage destroyed its engine; GTA remains responsible for wreck lifecycle.
- **Preserved:** Aim Bot, Autopilot, Auto-Flip, Max Tuning, existing menu items, config keys, saved data formats and unrelated modules.

**Verification:** CI covers compilation and static/package checks. The 1440 km/h ceiling, brake/reverse behavior, crash persistence and spawn collision require GTA V Legacy in-game validation.

## v0.9.35 — Aim Bot reliability

Manual regression checklist: [docs/QA-0.9.36.md](docs/QA-0.9.35.md).

- **Aim Bot recovery:** clears the rolling error window after manual re-enabling, so previous errors do not immediately disable the module again.
- **Target tracking:** validates target existence, hostility/category, maximum range and camera cone every tick, not only during the 100 ms scan.
- **Target classification:** civilians are identified by civilian ped types rather than relationship value 3; player peds are excluded. Civilians and police are off by default to match the main Aim Bot description; existing saved user choices are preserved.
- **Camera and state safety:** validates camera vectors, uses wrap-safe elapsed-time checks, clears stale vehicle-class cache and avoids duplicate initialization in the same menu pool.
- **Aim movement:** expands the supported pitch clamp to ±89 degrees. Automatic firing remains disabled.
- **Preserved functionality:** NPC reactions, Nitro, speedometer, God Mode, bodyguards, vehicle features, saved vehicles, weapons, teleport and all other existing modules remain in the release.

**Verification:** CI compilation, static regression assertions, localization checks and installer/source archive validation are required. GTA V Legacy in-game behavior is not claimed until the manual checklist is completed.


## v0.9.33 — integrated reliability, performance and favorites

Manual regression checklist: [docs/QA-0.9.33.md](docs/QA-0.9.33.md).

- **Favorite Functions:** press F9 on an enabled menu item to add or remove a shortcut. Selecting a favorite opens the original menu and highlights the original item; it does not duplicate its action handler. Favorites persist in `Documents/AvernesTreiner/Favorites.json`, with backup recovery and a 100-entry cap.
- **Core lifecycle:** module initialization, settings reload, tick execution and teardown are isolated. Repeated exceptions are throttled with suppressed-error counts; one failing module does not prevent other modules from running. Core shutdown is idempotent, unsubscribes its events, closes menus and cancels pending model requests.
- **Shared state services:** added null-safe character/vehicle access, a bounded asynchronous model-streaming queue and a shared radio-control service. PlayerModule and VehicleModule no longer compete over global radio input state.
- **Player reliability:** restore God Mode, invisibility and oxygen state on protagonist changes and unload. If Max Stats was enabled in the saved configuration, all three protagonists are initialized after a valid player ped becomes available; only the active protagonist's eight skills are refreshed on change and a 15-second recovery cadence.
- **Vehicle spawning:** standard vehicles, saved vehicles and stunt ramps use non-blocking model streaming. Pending operations are cancelled on teardown, and player/vehicle identity is revalidated before late spawns.
- **Safe vehicle deletion:** the player is asked to leave first. Deletion waits for an empty vehicle and revalidates the entity handle/model, mission state and saved-vehicle protection; an incomplete exit times out safely.
- **Vehicle performance:** ramp props are capped and stale references pruned; drift hashes are cached; Nitro speed cap is only changed on target activation/change; speedometer and autopilot HUD reuse UIText instances; Vehicle God Mode maintenance is throttled.
- **Settings and menus:** Player, Vehicle and Settings controls synchronize with persisted settings when their menus open. Saved Vehicles submenu bindings are detached before menu rebuilds.
- **Preserved functionality:** the existing Saved Vehicles catalog and its supported tuning/customization data, Vehicle Customization, Bodyguards, Weapons, Teleport, World and other trainer functions remain part of the project.

**Verification:** GitHub Actions run #548 passed dependency restore, .NET Framework 4.8 compilation, static regression/resource checks, installer ZIP creation, source archive creation and artifact uploads. This is static/CI verification only. No GTA V in-game testing has been performed.

## v0.9.32 — PlayerModule reliability and performance

Manual in-game regression checklist: [docs/QA-0.9.32.md](docs/QA-0.9.32.md).

- Synchronize Player menu checkboxes with reloaded settings and keep the wanted-level selector aligned.
- Make Suicide explicitly disable and persistently clear God Mode so invincibility cannot be reapplied on the next tick.
- Reject unresolved protagonist model hashes instead of treating a zero hash as a valid character.
- Stop rewriting all 24 protagonist skill stats every second; write all protagonists when Max Stats is enabled and refresh the active protagonist on character change.
- Use `List<object>` for NativeUI's wanted-level list contract, avoiding `dynamic` dispatch; reset PlayerModule diagnostic/ability state during settings reload.
- Keep the startup notification and menu subtitle tied to the canonical VERSION value.

## v0.9.31 — vehicle reliability and state recovery

Manual in-game regression checklist: [docs/QA-0.9.31.md](docs/QA-0.9.31.md).

- Added top-level exception containment and throttled diagnostics to the vehicle tick so one managed native failure does not permanently stop vehicle maintenance.
- Made vehicle menu player checks null-safe; autopilot now restores its driver task/ability state on cancellation, death and protagonist changes.
- Prevented Auto-Flip from activating while the vehicle is airborne and guarded Traffic Rammer against zero-length direction vectors.
- Corrected Super Torque to match its 3x menu label and made the autopilot HUD respect KM/H/MPH settings.

## Repository layout
- `src/Core` — trainer core and configuration.
- `src/Modules` — gameplay and menu modules.
- `resources/` — default runtime configuration, language and JSON data copied into the installer.
- `.github/workflows/build-avernes-treiner.yml` — the single active build and packaging workflow.
- `build/` — local compiler output (generated, not committed).


## v0.9.30 — bodyguard stability and squad management

Manual in-game regression checklist: [docs/QA-0.9.30.md](docs/QA-0.9.30.md).

- Protected persistent configuration, saved vehicles and weapon inventory against unreadable/corrupt files; valid backups are recovered and corrupt originals are preserved.
- Added safe module teardown for player radio, world effects, weapon modifiers, teleport streaming and vehicle boost state.
- Improved bodyguard regrouping while driving, command inheritance, safe navmesh spawning and repeated-model spawn queue handling.
- Corrected Max Tuning visual setup, purple paint, plate indices, neon positions and vehicle-menu state synchronization.
- Autopilot now keeps the selected Safe/Fast/Aggressive driving style when tasks are reissued; its default cruise speed matches the displayed 90 km/h.
- Settings and Vehicle menus synchronize the shared KM/H/MPH selection whenever opened; saved-vehicle deletion no longer claims IDs are renumbered.
- Removed the unused AddonManager code while retaining legacy `addons.json` data during migration for compatibility.
- Direct teleports wait for collision/scene streaming and cancel when a safe loaded destination cannot be confirmed.
- Added an optional recommended-weapon-attachments setting; removed an undocumented native call from the fire-rate path.
- Standard vehicle database now contains 236 supported road models; train locomotives and carriages are excluded from the ordinary vehicle spawner.
- Installer checks Script Hook V, ScriptHookVDotNet v2, NativeUI and .NET Framework 4.8; uninstall backs up the Documents data directory without deleting it.

This is a development build for GTA V Legacy Story Mode 1.0.2245.0. Static CI success does not replace in-game regression testing.

## v0.9.27 — Story Mode safety and vehicle reliability

Manual in-game regression checklist: [docs/QA-0.9.27.md](docs/QA-0.9.27.md).
- Disabled whole-ped model replacement because SET_PLAYER_MODEL can detach Story Mode protagonist identity and related map/property state. Arbitrary NPC/animal transformations remain unavailable until a genuinely appearance-only implementation is safe.
- Maximum vehicle tuning selects wheel categories by vehicle class and known drift models, and never modifies the horn slot.
- Vehicle spawning probes multiple forward positions and refuses to create a vehicle when no clear nearby position is found.
- Added a user setting to show or hide trainer action notifications.
- Re-arms radio controls on vehicle entry without forcing a station change.
- Extended vehicle God Mode with the native that prevents detachable vehicle parts from breaking; window behavior still requires in-game verification.
- Preserved the 0.9.26 tracked-vehicle identity and generation-tagged cleanup protections.

## v0.9.26 — vehicle cleanup identity protection

Manual regression checklist: [docs/QA-0.9.26.md](docs/QA-0.9.26.md).
- Hardened automatic cleanup of trainer-spawned vehicles against GTA entity-handle reuse: cleanup now verifies the tracked model fingerprint and entity type before inspecting or deleting a vehicle.
- Added generation-tagged deletion requests so a queued cleanup from an old entity cannot act on a newer vehicle that reuses the same handle.
- Added vehicle-module teardown: restore vehicle God Mode/Drift Mode, seatbelt and torque state, stop Autopilot, and remove trainer-created ramps when the script unloads.
- Added CI regression guards for entity identity and teardown.
- This is a defensive mitigation for stale/recycled handles; it does not prove that every possible runtime defect in GTA or third-party scripts is eliminated.

## v0.9.25 — confirmed bug fixes

Manual regression checklist: [docs/QA-0.9.25.md](docs/QA-0.9.25.md).
- Added throttled per-module tick exception handling.
- Added null-safe player interaction handlers and reset PlayerModule maintenance timers on settings reload.
- Restored persisted Fast Swim and Mobile Radio settings on initial script load.
- Applied full entity proofs to bodyguard God Mode, including collision damage; Full Gang Armor now skips dead guards.
- Cleared stale vehicle-entry orders for both attack commands, verified target model fingerprints when handles are reused, and keyed the vehicle seat cache by handle plus model.
- Processed protagonist changes before the one-second bodyguard cleanup cadence.
- Moved spawn queue insertion after its notification and clarified that story companions also consume player-group slots.

## v0.9.24 — Player and Bodyguard reliability

Manual in-game regression checklist: [docs/QA-0.9.24.md](docs/QA-0.9.24.md).
- Corrected the diagnostics directory spelling to `AvernesBags`; files from the former misspelled `AvermesBags` folder are copied without overwriting existing files.
- Replaced blocking bodyguard model requests with an asynchronous queue, bounded streaming timeout, group-slot reservation, accurate squad completion counts, and cancellation on dismissal or script teardown.
- Bodyguards return to their saved Hold Position coordinates after combat; the forced untargetable state was removed. Automatic regroup teleport now targets only genuinely stalled guards and runs at a throttled interval to reduce navmesh hitching.
- Localized bodyguard labels, descriptions, and notifications in English and Russian. Target selection no longer treats a neutral ped fighting a guard as proof of hostility, preventing the guard from repeatedly re-targeting that ped.
- Bodyguard vehicle model/seat metadata is cached; stale entry orders are cancelled on direct vehicle switches, and guards leave abandoned vehicles.
- Never Wanted preserves a legitimate zero wanted cap, runs bounded maintenance instead of per-frame global writes, and no longer resets the game's police-ignore state during initialization. The wanted selector synchronizes with the live wanted level when the menu opens.
- Persistent player effects are applied on toggles or protagonist changes rather than repeated every 250ms; ped maintenance pauses during screen fades and cutscenes.
- Max Stats is persisted only after its initial stat-write pass completes and no longer unlocks special abilities for every protagonist as a side effect; Infinite Special Ability unlocks only the active protagonist when enabled.
- Improved Unlimited Oxygen (uses the native 50-second cap plus drowning protection), Clean Clothes, Suicide under God Mode, cash descriptions and localized number formatting, and the interaction between Never Wanted and the wanted-level selector.

## v0.9.23 — Bug fixes
- Added abort-time teardown for bodyguards and player effects; persistent guard entities are removed when the script aborts.
- Dead bodyguards are deleted instead of only being removed from tracking; dismissal now continues safely after an individual deletion failure.
- Guard spawning checks the player's group capacity, rejects invalid groups and reports the actual number spawned.
- Bodyguards are rebound after protagonist changes, leave vehicles when the player exits, and resume follow orders after an attack target is eliminated.
- Fixed player wanted-level list bounds and money overflow; Max All Character Stats can now be disabled from its menu checkbox and performs fewer same-frame stat retries.
- Restored mobile-radio controls consistently on settings reload and cleaned up player effects on script abort.
- Updated release metadata and installer to v0.9.23. GTA V Legacy in-game verification remains required.

## v0.9.22 — wheel customization and diagnostics
- Added wheel-category selection and dynamic rim options for front wheels and motorcycle rear wheels.
- Added the available custom tire-variation selector for installed aftermarket rims; bulletproof tires remain a separate setting.
- Synchronized the installer, runtime configuration and displayed version labels to v0.9.22.
- Max Stats now records per-skill readback diagnostics for each protagonist when activated, so failed or incomplete writes can be identified from the diagnostic log.

## v0.4 changes (retained)
- Added 236 supported road-vehicle model names missing from the original trainer categories, including DLC, service, utility, industrial, aircraft and watercraft models; train locomotives and carriages are excluded from the standard vehicle spawner.
- Added a dedicated **Additional Vehicles (Build 2245)** submenu; the existing nine categories and add-on JSON/manual model input remain available.
- Removed four invalid model-name entries from the old built-in list.
- The catalog targets GTA V Legacy **1.0.2245.0** (PC build 2245 / Online 1.54). It is reconstructed from the public DurtyFree GTA V data dump at build 2545 / Online 1.58, with vehicles introduced by Los Santos Tuners and The Contract excluded because those updates post-date build 2245. This is a filtered public-data reconstruction, not a direct extraction from the user's local game files.
- Every spawn still passes the existing runtime checks (`IsInCdImage`, `IsValid`, and model streaming); unavailable models are rejected gracefully.

## v0.4 saved vehicle catalog (retained)
- Added a separate **Saved Vehicles** menu and `SavedVehicles.json` storage file.
- Players can save the vehicle they are currently driving under a chosen name and spawn it later with stored model hash, mod slots and variations, toggle mods, standard paint and wheel colors, wheel type, window tint, plate, livery, neon setup, tire smoke, extras, and tire burst setting.
- Saving is manual; no per-frame disk writes or automatic save loop is introduced.
- Vehicle records are kept separately from `Config.ini` and `addons.json`; a fresh installation starts with an empty `SavedVehicles.json`.

## v0.3 changes
- Optimized per-frame trainer updates: persistent player/vehicle state is refreshed on bounded intervals, while frame-scoped gameplay natives remain per-frame.
- Limited autopilot nearby-vehicle scans and stuck-traffic checks to timed intervals; the stuck watchdog now uses elapsed time instead of frame counts.
- Limited vehicle water/auto-flip checks and bodyguard cleanup to periodic updates.
- Gameplay and camera controls remain available while the menu is open; NativeUI's mouse cursor is disabled, menu navigation uses the keyboard arrows, and only menu navigation controls are suppressed after menu input is processed.
- Pressing **Esc** from any submenu closes the entire trainer menu and returns to gameplay instead of stepping back one menu level.

## v0.2 changes
- Removed the complete Power & Vision menu section and its NoClip implementation.
- Removed the NoClip source module; no NoClip velocity or gravity handling remains.
- Corrected the Galileo Observatory roof teleport point and checked other landmark destinations.
- Added **Save Settings** and **Load Settings** controls in the Settings menu.
- `Config.ini` is loaded automatically at startup and is created with defaults on first launch.
- Player, Vehicle, Weapons, World and Bodyguard checkbox changes stay in memory until **Save Settings** is pressed; the trainer does not write to disk on each toggle. Saved values are restored at startup.
- The menu hotkey is fixed to **F10**; existing 0.1 configurations are migrated from F4 to F10.
- Vehicle spawning checks model validity and loading before creating a vehicle. Unsupported or unavailable models produce a “Vehicle not found” notification instead of being passed to the spawn call.
- Corrected the `proto` vehicle model entry to the game model name `prototipo`.

## Rebrand and compatibility
- Product, assembly, script class, namespaces, runtime folder and DLL are named **AvernesTreiner**.
- English (en-US) and Russian (ru-RU) localizations are shipped; the language can be selected in Settings and takes effect after script restart.
- Build target: **.NET Framework 4.8**.
- Original MIT copyright and permission notice retained in `LICENSE-ORIGINAL-MIT.txt`.

## Requirements
- GTA V Legacy Story Mode.
- Script Hook V.
- ScriptHookVDotNet 2.10.13 (API 2).
- NativeUI 1.9.0.
- Microsoft .NET Framework 4.8.

ScriptHookVDotNet and NativeUI are external build/runtime dependencies and are not bundled in the install ZIP. Keep their DLLs installed according to their own instructions.

## Build
The single GitHub Actions workflow `.github/workflows/build-avernes-treiner.yml` restores pinned NuGet references, compiles on Windows against .NET Framework 4.8 reference assemblies, assembles the installable ZIP from `resources/`, and uploads it as an Actions artifact.

For a local build, open a command prompt in `src`, set `SHVDN2_DLL` and `NATIVEUI_DLL` to the full paths of the dependency DLLs, then run `build.bat`. The compiled DLL is written to the repository's `build/` directory.

## Install
Extract the archive to any folder and run `INSTALL.bat`. If the archive is not beside `GTA5.exe`, enter the GTA V Legacy folder path when prompted. The installer backs up current data and migrates `Config.ini`, `SavedVehicles.json`, `WeaponInventory.json` and `addons.json` into `Documents\\AvernesTreiner`. The trainer reads and writes supported files in that permanent location; the legacy `addons.json` is retained during migration for compatibility but is no longer read by the trainer. Existing Documents data is never overwritten by older game-local files. The uninstaller does not remove user data. Run `UNINSTALL.bat` to remove only the trainer DLL and its two shipped language files; user data is retained.

Default menu key: **F10**.

## v0.9.21 — workshop and player-stat improvements
- Remove the ineffective No Ragdoll feature completely from the player module, menu, settings handling and both language files.
- Rebuild performance/bodywork tuning selectors from GET_NUM_VEHICLE_MODS for the vehicle currently occupied; only real levels are offered, and the installed level is preselected.
- Improve Max Stats readback visibility per protagonist and explicitly unlock the three Story Mode special abilities before applying saved skill stats. The live ability meter is refilled for the active protagonist.
- Retain the verified 0.9.20 bodyguard behavior and collision protection.

## v0.9.20 — bodyguard reliability and player protection
- Restrict bodyguard defense targeting to genuinely hostile NPCs: hate relationship or confirmed combat against the player/squad; ambient NPCs are ignored.
- Stagger long-distance regroup teleports so only one guard performs a safe-coordinate search per interval; reduce repeated navmesh probes to limit frame spikes.
- Detect stalled followers, refresh their follow task, and rotate regroup attempts across the squad.
- Widen and lengthen the two-column formation to reduce crowding.
- Extend God Mode entity proofs to collision damage.
- Keep all three protagonists' skill stats at maximum and refill the active protagonist's special-ability meter while Max All Stats is enabled.
- CI adds regression guards for hostile filtering, staggered regroup, collision protection, No Ragdoll and special-ability refill.

## v0.9.19 — weapon magazines, bodyguard tactics and stability
- Correct the preferred extended-magazine list: add the real 100-round drum/box components for Assault Rifle, Carbine Rifle, Special Carbine, Compact Rifle, SMG and Combat PDW. Mk II variants and other weapons use only components the game reports as compatible; no unsupported 100-round attachment is forced.
- Restrict the aimed bodyguard attack order to hostile human NPCs. Player-group members and friendly/neutral peds are rejected.
- Improve squad following with a consistent two-column wedge formation; automatic regroup positions now follow the player's facing direction.
- Improve vehicle boarding by assigning verified free passenger seats, avoiding duplicate seat reservations and throttling repeated failed/full-vehicle attempts.
- Validate and fully stream bodyguard ped models before creating entities; release model requests on every exit path.
- Preserve saved-vehicle IDs, ordering, rename/delete behavior, vehicle-spawner selection memory, Quick Spawn Last Vehicle and weapon-wheel input handling.
- Automated checks compile against .NET Framework 4.8 and validate the new magazine/bodyguard regression guards. GTA V Legacy 1.0.2245.0 gameplay testing remains required.

## v0.9.18 — vehicle menu memory and spawn safety
- Remember the last selected built-in vehicle category and model-list position when navigating away and returning; restore the remembered selection when the menu is reopened.
- Add Quick Spawn Last Vehicle to the vehicle spawner after the first successful spawn in the current game session.
- Validate vehicle model hashes and vehicle classification before streaming/creation; flush spawn-stage diagnostics and clean up partially configured entities after managed failures.
- Give saved vehicles stable numeric IDs, migrate legacy entries in their original save-time order, and sort by ID rather than mutable names/list positions. Add saved-vehicle rename while retaining existing JSON fields and vehicle customization.
- Prevent the trainer from consuming mouse-wheel navigation while GTA's weapon wheel is active.
- Prioritize 100-round drum magazine components for Assault Rifle and Assault Rifle Mk II when the game reports them as compatible; retain fallback magazine handling for other weapons.
- Automated build/resource checks are required. GTA V Legacy 1.0.2245.0 gameplay testing remains mandatory. Managed validation and cleanup reduce common spawn failures but cannot intercept every native-level fatal crash.

## v0.9.17 — weapon customization and vehicle spawner cleanup
- Give All Weapons verifies that each weapon was actually granted and checks installed components with the game's ownership native.
- Supplement the older ScriptHookVDotNet component enum with runtime-resolved extended-magazine hashes; apply the preferred extended magazine after generic attachments so the standard clip cannot overwrite it.
- Refresh the player shoot-rate and no-time-delay controls every script tick while Increased Fire Rate is enabled; actual weapon-specific game limits still require gameplay confirmation.
- Remove the My Add-On Vehicles JSON submenu and its Settings reload action. Standard GTA V categories are listed first; manual vehicle-model input appears below them.
- Preserve legacy addons.json user data during installer migration, but the trainer no longer reads or displays it.

## v0.9.16 — release-preparation overhaul
- Permanently remove Gang War from the bodyguard menu, implementation and both shipped localizations.
- Reapply maximum player ped shoot-rate every firing frame and refresh it more frequently between shots. Weapon cooldowns and per-weapon data may still cap the result; verify in GTA V.
- On first selecting Heavy Sniper, request its advanced scope only when the game reports compatibility. Heavy Sniper Mk II additionally requests its supported SR suppressor; the base Heavy Sniper has no suppressor slot. Verify each native application.
- Cache the player's ped-group handle once per Aim Bot scan instead of querying it for every candidate, preserving hostile/friendly filtering and the 500 ms scan budget.
- Preserve the tested deferred Saved Vehicles menu refresh and audit bodyguard follow/hold/assault, automatic regroup, vehicle entry, diagnostics and bounded Aim Bot scans.
- Update version metadata, installer notes and CI regression checks. Build success does not replace in-game validation on GTA V Legacy 1.0.2245.0.

## v0.9.15 — saved vehicles, bodyguard regroup and weapon fire-rate update
- Defer saved-vehicle submenu cleanup until after NativeUI finishes processing the active menu pool; release stale parent bindings before rebuilding to keep the menu usable after bulk deletion.
- Keep runtime configuration version metadata aligned with the 0.9.15 build.
- Add **Quick Spawn Last Saved Vehicle**, using a new optional timestamp; older catalogs remain untouched and are not guessed.
- Add a separately confirmed **Delete All Saved Vehicles** action; failed writes restore the previous in-memory list.
- Remove Drive on Water completely after repeated unsuccessful gameplay tests.
- Make bodyguards automatically regroup near the player on safe navmesh when left more than 60 metres behind, while preserving manual Hold Position and Assault orders.
- Rework Increased Fire Rate to reapply the maximum ped shoot rate every 250 ms and request the no-time-delay-before-shot native only while firing. Weapon-specific limits may remain and require in-game confirmation.
- Preserve the 0.9.14 saved-vehicle spawn safety checks, diagnostics, existing menu layout, and all unrelated trainer features.

## v0.9.14 — saved vehicle spawn crash hardening
- Validate saved vehicle model hashes before requesting or creating entities; reject invalid or non-vehicle records safely.
- Check model-specific tuning indices, livery counts, colors, and extras against the spawned vehicle before applying them.
- Place and customize the vehicle before seating the player; remove partially created vehicles after managed failures.
- Add flushed spawn-stage diagnostics and exception logging to identify the exact stage if a native-level crash persists.
- Preserve the existing SavedVehicles.json format and saved entries. GTA V Legacy in-game verification is still required.

## v0.9.13 — saved vehicle menu and weapon controls
- Reworked Saved Vehicles: each saved vehicle now opens its own submenu with exactly two actions, **Spawn** and **Delete**. Dynamic submenus are removed from NativeUI's menu pool before rebuilding, preventing stale menu accumulation.
- Replaced the water-height lookup with an all-water vertical probe to detect oceans, lakes and shallow rivers; the vehicle is held above the detected surface while horizontal momentum is preserved.
- Added **Anti-Recoil** to suppress weapon camera kick while firing, without changing bullet spread or damage.
- Added **Increased Fire Rate**, applying the documented player ped shoot-rate control and restoring the default rate when disabled or when switching characters.
- Corrected Hold Position so bodyguards leave the player's follow group, clear old tasks and remain at the held location; follow orders rejoin the group. Defensive targets are cleared when no longer present.
- Reduced Story Mode weapon inventory snapshots and disk persistence from every 500 ms to every 2.5 seconds to reduce periodic CPU/disk load while retaining regular DLC weapon capture.
- Clarified the vehicle-only Repair & Wash notification. Gameplay behavior still requires in-game testing on GTA V Legacy 1.0.2245.0.

## v0.9.12 — Aim Bot scope, bodyguard tactics and stability fixes
- Aim Bot targets hostile human NPCs and mission opponents only. All Ammu-Nation range-target and prop-target acquisition code has been removed.
- Aim Bot retains the 500 ms bounded nearby-ped scan and is suspended while the player is in a vehicle.
- Added bodyguard **Assault Nearest Hostile** and an active **Defend Position** order that lets guards engage hostile NPCs approaching the held area. Existing follow and aimed-target orders remain.
- Weapon inventory capture now explicitly includes the currently selected owned weapon even when its hash is absent from the legacy weapon catalogue, improving DLC weapon persistence.
- Drive on Water queries the water surface from above the vehicle and preserves horizontal momentum while keeping the vehicle above the surface.
- Existing diagnostics, menu controls, vehicle spawning and bodyguard follow/vehicle entry behavior are preserved.
- Diagnostics logs are stored in `GTA V\\scripts\\AvernesBags\\Logs`; exported ZIP reports are stored in `GTA V\\scripts\\AvernesBags`.
## v0.9.7 — Aim Bot, bodyguards and diagnostics
- Aim Bot now filters non-human peds, the player's relationship group, current squad members and peds identified by the game as friends.
- Added a restricted whitelist for Ammu-Nation shooting-range target props; arbitrary world objects are not eligible. The exact target model set still requires in-game confirmation on GTA V Legacy 1.0.2245.0.
- Repeated detailed target-selection entries for the same handle are throttled; target switching remains automatic when the current target is lost or eliminated.
- Sniper bodyguards receive 400 health and 100 armor. Bodyguards outside the native group capacity receive periodic follow tasks while follow orders are active.
- Armory weapon commands explicitly set the selected weapon and verify possession; failures and individual bodyguard removals are logged.
- Diagnostics flushes once per second using a durable file flush, records script-abort cleanup and includes the prior session marker contents in recovery warnings.
- Native-level hard crashes may still terminate GTA before managed exception hooks run; the shorter flush interval reduces, but cannot eliminate, the loss of the final events.

## v0.9.6 bodyguard expansion
- Added a dedicated Sniper Bodyguard option using the existing bodyguard spawn pipeline and the GTA V Black Ops ped model.
- Added a Sniper Rifles armory command to equip the active bodyguard group without changing the existing weapon commands.
- Sniper bodyguards receive higher weapon accuracy (95); other bodyguard accuracy and spawn/group behavior remain unchanged.
- Bodyguard spawn failures are now written to local Diagnostics instead of being silently swallowed.
- This is an incremental update to the existing BodyguardModule; no new parallel bodyguard system was created.
- Build/package checks do not prove live NPC combat behavior. Test sniper spawning, group following, aimed-target orders and dismissal in GTA V Legacy 1.0.2245.0.

## v0.9.5 emergency hotfix — native compatibility and diagnostics
- Removed the unsupported `GET_PED_TARGET_FROM_COMBAT_PED` native (`0x32C27A11307B01CC`) from Aim Bot. It was introduced in GTA V build 2372 and is not available in the target Legacy build 2245.
- Corrected NPC head positioning to use `GET_PED_BONE_COORDS` (`0x17C07FC640E86B4E`); the previous hash was `GET_PED_BONE_INDEX` with an incompatible Vector3 call.
- Added local Diagnostics with a bounded 256-entry memory buffer, five-second disk flush, 2 MB current/previous log rotation, exception throttling, process-exit breadcrumbs and manual ZIP export.
- Diagnostics is enabled by default; detailed logging is disabled. There is no telemetry or automatic internet upload.
- Aim Bot logs managed exceptions and disables itself after three consecutive failures. This cannot intercept every native-level fatal error, so the unsupported native was removed at its call site.
- CI checks verify that the unsupported hash is absent from gameplay source and the compatible bone-coordinate native is present. GTA V gameplay still requires in-game verification on Legacy 1.0.2245.0.

## v0.9.4 fixes and changes
- Replaced the Golf Assistant completely with **Aim Bot**. While the player is aiming, it smoothly guides the gameplay camera toward visible hostile NPCs, hostile police and red-marked mission targets; it does not fire automatically and does not intentionally select neutral civilians or friendly NPCs.
- Escape is reserved for closing the trainer menu. The pause/map control is suppressed across all input groups while the menu is open and briefly after it closes.
- Reworked Max All Character Stats: the trainer now writes each of the eight Story Mode skill stats directly for all three protagonist slots, verifies the readback and repeats the writes once per second. It no longer terminates Rockstar's `stats_controller`.
- Weapon inventory snapshots now include compatible attachments, extended magazines and MK II component/camo colors. Restoration applies the weapon and attachments first, then restores total and in-clip ammunition so an extended magazine can provide its full clip capacity.
- Updated runtime, localization, configuration, CI validation and installer artifact version markers to 0.9.4.
- Automated build/resource/package validation is required. GTA V Legacy behavior still needs in-game testing; successful compilation alone does not confirm Aim Bot targeting, camera behavior, stat changes or weapon restoration in the game.

## v0.9.3 fixes and changes
- Golf advice now reports horizontal ball-to-pin distance, elevation and a clearly approximate club class. It no longer invents a shot-power percentage; the game's yellow target zone remains the source for actual power.
- Max All Character Stats now writes the actual Special skill stat separately from the Special Ability unlock stat, stops Rockstar's `stats_controller` while the feature is active, and rechecks all three protagonists every second. Restart GTA V to restore normal skill progression.
- Weapon inventory data uses settable JSON properties, recovers from a backup file, retains a previous valid inventory backup and snapshots the active protagonist's inventory more frequently.
- Installer migration now includes `WeaponInventory.json`, preserving DLC weapon inventory data from older game-local folders and backup folders.
- Installer, uninstaller, README and runtime version markers identify this release as 0.9.3.
- Automated build/resource/package checks are required; GTA V Legacy behavior still needs in-game testing.

## v0.9.2 fixes and changes
- Max All Character Stats now uses the Story Mode protagonist stat identifiers, including the Driving skill's internal `WHEELIE_ABILITY` stat, and sets the game's per-skill maxed flags for Michael, Franklin and Trevor.
- DLC weapon persistence tracks each protagonist separately in `Documents/AvernesTreiner/WeaponInventory.json`; missing owned weapons are restored after character changes and game startup.
- Normal gameplay controls are re-enabled after NativeUI processes menu navigation, while trainer navigation controls remain suppressed to avoid double-triggering.
- Saved vehicle names are trimmed, blank and duplicate names are rejected, entries are sorted and renumbered, and deletion requires typing `DELETE`.
- Spawned and saved vehicles receive radio initialization with short retries for delayed audio setup.
- Teleportation and existing vehicle-cleanup logic are preserved; their source modules are not rewritten in this release.
- CI compiles the project for .NET Framework 4.8 and packages the installer. The new behavior still requires in-game testing on GTA V Legacy 1.0.2245.0.

## v0.9.0 fixes and changes
- Infinite Special Ability now refills after an ability use instead of forcing the meter every frame; it does not refill during Michael's aiming state.
- Max All Character Stats writes all three Story Mode stat slots and reapplies the active protagonist's eight skills when the game switches characters or models.
- Mission cleanup now captures unsaved trainer-spawned vehicles that were already present when a mission starts, not only vehicles spawned during the mission. Saved vehicles and occupied vehicles remain protected.
- Waypoint teleport settles land vehicles on the ground after placement while leaving boats and aircraft untouched.
- Vehicle God Mode continues to reapply deformation and damage-scale protection; residual cosmetic scuffs remain a known limitation pending in-game verification.

## v0.8.9 additions
- Infinite Special Ability refills the active protagonist's special meter while enabled.
- Max All Character Stats sets all eight Story Mode skills to 100% for Michael, Franklin and Trevor, using per-protagonist stat slots and persistent writes.

## v0.8.6 fixes
- Waypoint probing now checks additional ground-query modes and several navmesh reference heights before giving up, while keeping the safe-position distance limit.
- Infinite Clip is reapplied to the currently active Story Mode character and refreshed after character swaps; Infinite Ammo refreshes immediately after a character swap.
- Vehicle God Mode continues to reapply deformation protection while active.

## v0.8.5 bug fixes
- Remove the redundant Cops Ignore Player toggle and its repeated police-ignore native calls. Clear the legacy police-ignore state on startup; Never Wanted remains the supported police feature.
- Waypoint teleport captures the original player/vehicle handle when requested, so the intended vehicle is moved even if streaming takes time.
- Waypoint probing no longer waits indefinitely for NEW_LOAD_SCENE_START to succeed; collision/ground checks use a bounded fallback window and still require a valid ground or water result.
- Vehicle God Mode sets vehicle damage scale to zero while enabled and restores the normal scale when disabled, supplementing deformation repair.
- Load Settings relies on the rebuilt menu to refresh list indices, avoiding programmatic list-index changes before the rebuild.

## v0.8.4 changes
- Trainer-spawned vehicle cleanup now uses a deletion queue (one attempt per 500 ms), rechecks existence and occupancy immediately before and after deletion, and retries when the entity remains.
- Vehicles spawned from the Saved Vehicles catalog are protected from automatic abandoned-vehicle cleanup.
- Menu rebuilds no longer duplicate saved-vehicle records; the JSON serializer is reused.
- Reuse camera-control arrays and waypoint ground-probe heights instead of allocating them repeatedly.
- Frame-scoped gameplay natives remain frame-scoped; existing maintenance and nearby-vehicle scan intervals are preserved.

## v0.8.3 changes
- Apply language changes immediately: the menu is rebuilt in the selected language without restarting GTA V. Reload Settings refreshes the existing module instances and menu controls, preserving active runtime objects while applying saved checkbox states.
- Expand Russian and English localization coverage across the main menus, including Vehicle, vehicle customization, autopilot choices, bodyguards, weapons, world options and settings.
- Persist checkbox settings as they change, retain a `.bak` copy of Config.ini, and restore from that backup if the primary configuration is missing, empty or cannot be loaded.
- Resolve the installer's user-data folder through Windows' actual My Documents location so it matches the path used by the trainer, including redirected Documents folders.
- Move distant waypoint placement to the native coordinate setter after collision streaming, avoiding the ScriptHookVDotNet vehicle safe-placement setter that can reject a requested vehicle position.
- Track vehicles spawned during story missions and remove them when the mission ends, once they are unoccupied. Vehicles currently occupied by the player or NPCs are not deleted.
- Reapply vehicle deformation repair each script tick while Vehicle God Mode is active without calling the full vehicle repair native, which could reset customization.
- GitHub Actions successfully compiled the .NET Framework 4.8 DLL, validated localization key parity and packaged the installer. Target-game behavior still requires in-game testing.

## v0.8 fixes
- Nitro accepts **Right Shift** as the primary trigger and **X** as a fallback, restoring the previously working alternate key without bringing back Left Shift. The horizontal boost force and speed cap remain unchanged.
- Waypoint teleport now waits for `IS_NEW_LOAD_SCENE_LOADED` before querying ground height; it no longer falls back to probing after an arbitrary 2.5-second delay. If the scene does not finish streaming within 20 seconds, teleport is cancelled safely.
- Vehicle God Mode no longer disables vehicle-glass collision processing, which can make bullets pass through glass. The original invincibility, damage proofs, visible-damage suppression and burst-proof tyres remain.
- Automatic cleanup now pauses during story missions and resets the abandonment timer. Trainer-spawned vehicles are deleted through `DELETE_VEHICLE` without first marking them as no longer needed. Both vehicle creation paths (normal spawner and Saved Vehicles) are tracked.
- **Still needs in-game confirmation:** Oppressor Mk II dismounting at a mission marker. No trainer instruction that blocks vehicle exit was found in the current source.
- **Not addressed in code:** Windows sleep/resume performance and sound problems. The current evidence does not show that the trainer causes them; they require a separate Windows/driver/ScriptHookVDotNet diagnosis.

## v0.7 changes
- Nitro activates while holding **Right Shift**; Left Shift is not captured. The original force strength (`1.8`) and speed cap (`400`) are retained, while the boost force is constrained to the horizontal plane to reduce unwanted lift.
- Vehicle God Mode disables vehicle-glass damage processing while active and restores normal glass processing when disabled.
- Trainer-spawned vehicles, including vehicles spawned from Saved Vehicles, are tracked for cleanup. A vehicle is eligible only after the player has exited it, moved more than 150 metres away, and left it empty and stationary for at least 60 seconds. Ambient traffic and vehicles spawned by other scripts are not tracked.
- Installer layout places `AvernesTreiner.dll` directly in `scripts/` and keeps configuration/data in `scripts/AvernesTreiner/`.

## v0.6 fixes
- **Never Wanted:** sets the maximum wanted level to zero immediately and enforces it every frame. Wanted stars are blocked at the source rather than cleared after a visible delay; disabling the option restores the previous wanted-level cap (or the standard five-star cap if the stored value is invalid).
- **Waypoint Teleport:** requests distant map streaming, moves the streaming focus to the target, waits for the scene/collision, probes ground from multiple heights, and falls back only to a nearby navmesh-safe location or a detected water surface. Streaming focus and the scene request are cleaned up after completion or cancellation.
- **Config.ini:** resolves the correct runtime folder whether ScriptHookVDotNet exposes the game root or the `scripts` folder, avoiding the duplicate `scripts\\scripts` path. If the GTA installation folder is not writable, it uses the current Windows user's AppData folder and copies existing settings there.
- Settings changes remain in memory until **Save Settings** is pressed. Speed unit selection no longer triggers an immediate write.
- NativeUI's mouse cursor remains disabled; keyboard arrows control the menu while mouse camera-look and ordinary gameplay controls remain available.
- The repository keeps source under `src/` and runtime defaults under `resources/`; generated installer ZIPs and obsolete workflows are not stored in the repository root.

## v0.5 fixes
- Settings persistence now uses an absolute GTA installation path for Config.ini; Save Settings flushes the current settings and reports the underlying error if saving fails.
- Camera look axes are explicitly re-enabled after NativeUI processes menu navigation.
- Escape closes the entire trainer and suppresses the pause/map action.
- Waypoint teleport streams collision and retries ground-height detection at multiple probe heights. If safe ground cannot be found, teleport is cancelled instead of using an unsafe waypoint Z value. Water waypoints use the detected water surface.
- Drift Mode restores normal grip when disabled, when changing vehicles, and when leaving a vehicle.
- Vehicle God Mode applies invincibility, entity damage proofs, hidden visible damage and burst-proof tires; normal damage behavior is restored when disabled or leaving/changing vehicles.
- Auto Repair is an entry-time repair: a damaged vehicle is repaired once when entered, not continuously.
- Give All Weapons grants every available weapon and immediately adds every attachment accepted by that weapon's compatibility check.

Original source: https://github.com/carlostmj/gta5-mods/tree/main/mods/YnixTrainer

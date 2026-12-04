# QA checklist — AvernesTreiner 0.9.32

Target: GTA V Legacy Story Mode, build 1.0.2245.0, ScriptHookVDotNet v2, .NET Framework 4.8.

## Static / CI checks
- [ ] .NET Framework 4.8 compile succeeds.
- [ ] Resource and localization validation succeeds.
- [ ] Installer ZIP and source archive are generated and validated.
- [ ] PlayerModule regression assertions pass.
- [ ] Existing VehicleModule and BodyguardModule regression assertions remain green.

## PlayerModule in-game regression checks
- [ ] Enable God Mode, use Suicide, and confirm the character dies; God Mode is switched off and remains off after respawn/reload.
- [ ] Reload settings with each Player checkbox both enabled and disabled; reopen Player menu and confirm every checkbox reflects the applied configuration.
- [ ] Switch between Michael, Franklin and Trevor with Max Stats enabled; confirm all eight skills remain at 100% and the active protagonist's special-ability meter behaves correctly.
- [ ] Enable Max Stats, reload settings, then disable it; confirm the setting and checkbox remain synchronized.
- [ ] Enable Never Wanted, then disable it; confirm the prior maximum wanted level is restored. Repeat after script reload/unload.
- [ ] Use Heal, Clean Clothes and Suicide around respawn/protagonist-switch transitions; confirm no invalid-ped callback errors.
- [ ] Verify Fast Swim and Mobile Radio settings apply immediately after script load and after settings reload.
- [ ] Switch protagonists while God Mode, Invisibility and Unlimited Oxygen are enabled; confirm effects transfer to the active ped.
- [ ] Run with Max Stats and Infinite Special Ability enabled for an extended session; inspect diagnostics for repeated PlayerModule exceptions or stat-write spam.

## Not verified by CI
Compilation and static assertions do not prove native runtime behavior, protagonist switching, stat persistence, radio controls, or gameplay effects. No in-game testing is claimed until the checklist above is run in GTA V.

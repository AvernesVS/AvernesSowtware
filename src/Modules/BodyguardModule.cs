using AvernesTreiner.Core;
using AvernesTreiner.Modules;
using GTA.Math;
using GTA.Native;
using GTA;
using NativeUI;
using System.Collections.Generic;
using System;

namespace AvernesTreiner.Modules
{
    public class BodyguardModule : IAvernesModule, IAvernesAbortableModule
    {
        public string Name { get { return "Bodyguards"; } }
        private int _lastCleanupTime = 0;
        private int _lastFollowMaintenanceTime = 0;
        private readonly Dictionary<int, int> _lastVehicleEntryOrderTimes = new Dictionary<int, int>();
        private readonly Dictionary<int, int> _lastVehicleExitOrderTimes = new Dictionary<int, int>();
        private readonly Dictionary<int, int> _lastVehicleEntryTargetHandles = new Dictionary<int, int>();
        private readonly Dictionary<int, Vector3> _lastBodyguardPositions = new Dictionary<int, Vector3>();
        private readonly Dictionary<int, int> _lastBodyguardProgressTimes = new Dictionary<int, int>();
        private readonly Dictionary<int, int> _lastBodyguardFollowTaskTimes = new Dictionary<int, int>();
        private readonly Dictionary<int, Vector3> _defenseGuardPositions = new Dictionary<int, Vector3>();
        private readonly Dictionary<int, bool> _wasGuardInCombat = new Dictionary<int, bool>();
        private const float BodyguardTeleportDistanceSquared = 3600.0f;
        private const int BodyguardTeleportIntervalMilliseconds = 2500;
        private const int BodyguardProgressTimeoutMilliseconds = 6000;
        private const int DefenseScanIntervalMilliseconds = 250;
        private static readonly float[] BodyguardTeleportProbeOffsets = new float[] { 0.0f, 25.0f, -25.0f, 50.0f };
        private static readonly float[] BodyguardSpawnProbeHeights = new float[] { 0.0f, 5.0f, 15.0f, 25.0f, -5.0f };
        private int _lastRegroupTeleportTime;
        private int _nextRegroupGuardIndex;
        private bool _followOrdersActive = true;
        private bool _defendPositionActive;
        private Vector3 _defensePosition;
        private int _lastDefenseScanTime;
        private int _cachedVehicleHandle;
        private int _cachedVehicleModelHash;
        private int _cachedVehicleSeatCount;
        private int _defenseTargetHandle;
        private int _lastObservedPlayerHandle;
        private int _attackTargetHandle;
        private int _attackTargetModelHash;
        private int _defenseTargetModelHash;
        private int _lastOnTickErrorLogTime;
        private int _lastObservedGameTime;
        private int _suppressedOnTickErrors;
        private readonly Dictionary<int, int> _deadBodyguardSince = new Dictionary<int, int>();

        private sealed class SpawnBatch
        {
            public string Label;
            public int Expected;
            public int Completed;
            public int Spawned;
        }

        private sealed class PendingBodyguardSpawn
        {
            public Model Model;
            public string ModelName;
            public WeaponHash Weapon;
            public string DisplayName;
            public SpawnBatch Batch;
            public int RequestedAt;
        }

        private const int ModelStreamingTimeoutMilliseconds = 10000;
        private readonly Queue<PendingBodyguardSpawn> _pendingBodyguardSpawns = new Queue<PendingBodyguardSpawn>();
        private List<Ped> _bodyguards = new List<Ped>();
        private bool _godModeSquad = false;

        public void Initialize(UIMenu mainMenu, MenuPool menuPool)
        {
            _godModeSquad = ConfigManager.GetBool("Bodyguards", "GodModeSquad", false);
            var bgMenu = menuPool.AddSubMenu(mainMenu, Localization.Get("General", "SubmenuBodyguards", "Bodyguards & Gang"));

            // 1. Single Bodyguards
            var singleMenu = menuPool.AddSubMenu(bgMenu, Localization.Get("Bodyguards", "SpawnIndividual", "Spawn Individual Bodyguard"));
            AddSingleBgItem(singleMenu, Localization.Get("Bodyguards", "SwatOfficer", "SWAT Officer"), "s_m_y_swat_01", WeaponHash.CarbineRifle);
            AddSingleBgItem(singleMenu, Localization.Get("Bodyguards", "MilitarySoldier", "Military Soldier"), "s_m_y_marine_01", WeaponHash.CombatMG);
            AddSingleBgItem(singleMenu, Localization.Get("Bodyguards", "SecurityAgent", "Security Agent"), "s_m_m_security_01", WeaponHash.SMG);
            AddSingleBgItem(singleMenu, Localization.Get("Bodyguards", "BallasMember", "Ballas Member"), "g_m_y_ballaorig_01", WeaponHash.MicroSMG);
            AddSingleBgItem(singleMenu, Localization.Get("Bodyguards", "FamiliesMember", "Families Member (Grove Street)"), "g_m_y_famdnf_01", WeaponHash.PumpShotgun);
            AddSingleBgItem(singleMenu, Localization.Get("Bodyguards", "VagosMember", "Vagos Member"), "g_m_y_salvagoon_01", WeaponHash.CombatPistol);
            AddSingleBgItem(singleMenu, Localization.Get("Bodyguards", "SpawnSniper", "Sniper Bodyguard"), "s_m_y_blackops_01", WeaponHash.SniperRifle);

            // 2. Squads
            var squadMenu = menuPool.AddSubMenu(bgMenu, Localization.Get("Bodyguards", "SpawnSquad", "Spawn Full Gang Squad"));
            AddSquadItem(squadMenu, Localization.Get("Bodyguards", "FamiliesSquad", "Families Squad (Grove Street - 3 Members)"), "g_m_y_famdnf_01", WeaponHash.CarbineRifle, 3);
            AddSquadItem(squadMenu, Localization.Get("Bodyguards", "BallasSquad", "Ballas Squad (3 Members)"), "g_m_y_ballaorig_01", WeaponHash.MicroSMG, 3);
            AddSquadItem(squadMenu, Localization.Get("Bodyguards", "VagosSquad", "Los Vagos Squad (3 Members)"), "g_m_y_salvagoon_01", WeaponHash.PumpShotgun, 3);
            AddSquadItem(squadMenu, Localization.Get("Bodyguards", "SwatSquad", "SWAT Tactical Squad (4 Members)"), "s_m_y_swat_01", WeaponHash.CarbineRifle, 4);
            AddSquadItem(squadMenu, Localization.Get("Bodyguards", "EliteMilitarySquad", "Elite Military Squad (4 Members)"), "s_m_y_marine_01", WeaponHash.CombatMG, 4);

            // 3. Gang Armory
            var armoryMenu = menuPool.AddSubMenu(bgMenu, Localization.Get("Bodyguards", "GangArmory", "Gang Armory & Equipment"));
            AddWeaponEquipItem(armoryMenu, Localization.Get("Bodyguards", "EquipAssaultRifles", "Equip Assault Rifles (Carbine Rifle)"), WeaponHash.CarbineRifle);
            AddWeaponEquipItem(armoryMenu, Localization.Get("Bodyguards", "EquipHeavyMachineGuns", "Equip Heavy Machine Guns (Combat MG)"), WeaponHash.CombatMG);
            AddWeaponEquipItem(armoryMenu, Localization.Get("Bodyguards", "EquipCombatShotguns", "Equip Combat Shotguns"), WeaponHash.PumpShotgun);
            AddWeaponEquipItem(armoryMenu, Localization.Get("Bodyguards", "EquipSubmachineGuns", "Equip Submachine Guns (SMG)"), WeaponHash.SMG);
            AddWeaponEquipItem(armoryMenu, Localization.Get("Bodyguards", "EquipRocketLauncher", "Equip Rocket Launcher (RPG)"), WeaponHash.RPG);
            AddWeaponEquipItem(armoryMenu, Localization.Get("Bodyguards", "EquipMinigun", "Equip Minigun"), WeaponHash.Minigun);
            AddWeaponEquipItem(armoryMenu,
                Localization.Get("Bodyguards", "EquipSniperRifles", "Equip Sniper Rifles"),
                WeaponHash.SniperRifle);

            var armorAllItem = new UIMenuItem(Localization.Get("Bodyguards", "FullGangArmor", "Full Gang Armor (100% Armor)"), Localization.Get("Bodyguards", "FullGangArmorDesc", "Restores all members health and armor"));
            armorAllItem.Activated += (sender, selected) =>
            {
                int count = 0;
                foreach (var bg in _bodyguards)
                {
                    if (bg != null && bg.Exists() && !bg.IsDead)
                    {
                        bg.Health = bg.MaxHealth;
                        bg.Armor = 100;
                        count++;
                    }
                }
                ConfigManager.Notify(string.Format(Localization.Get("Bodyguards", "FullGangArmorApplied", "~g~{0} members received full armor!"), count));
            };
            armoryMenu.AddItem(armorAllItem);

            var godSquadItem = new UIMenuCheckboxItem(Localization.Get("Bodyguards", "InvincibleGang", "Invincible Gang (God Mode)"), _godModeSquad, Localization.Get("Bodyguards", "InvincibleGangDesc", "Makes all members immune to bullets and explosions"));
            godSquadItem.CheckboxEvent += (sender, state) =>
            {
                _godModeSquad = state;

                ConfigManager.SetBool("Bodyguards", "GodModeSquad", _godModeSquad);
                foreach (var bg in _bodyguards)
                {
                    if (bg != null && bg.Exists())
                    {
                        ApplyBodyguardInvincibility(bg, _godModeSquad);
                    }
                }
                ConfigManager.Notify(Localization.Get("Bodyguards", _godModeSquad ? "GangInvincibleEnabled" : "GangInvincibleDisabled", _godModeSquad ? "~g~The gang is now invincible!" : "~y~Gang invincibility disabled."));
            };
            armoryMenu.AddItem(godSquadItem);

            // 4. Tactical Commands
            var cmdMenu = menuPool.AddSubMenu(bgMenu, Localization.Get("Bodyguards", "GroupOrders", "Group Orders & Tactics"));

            var attackTargetItem = new UIMenuItem(Localization.Get("Bodyguards", "AttackTarget", "Everyone Attack Aimed Target"), Localization.Get("Bodyguards", "AttackTargetDesc", "Orders the gang to attack your aimed target"));
            attackTargetItem.Activated += (sender, selected) =>
            {
                Ped player = Game.Player.Character;
                Ped target = null;
                if (player != null && player.Exists())
                {
                    RaycastResult ray = World.Raycast(GameplayCamera.Position, GameplayCamera.Direction, 150.0f,
                        IntersectOptions.Peds1 | IntersectOptions.Map, player);
                    if (ray.DitHitEntity && ray.HitEntity is Ped)
                        target = (Ped)ray.HitEntity;
                }

                if (target != null && IsHostilePed(target, player))
                {
                    _followOrdersActive = false;
                    _defendPositionActive = false;
                    _defenseGuardPositions.Clear();
                    _wasGuardInCombat.Clear();
                    _attackTargetHandle = target.Handle;
                    _attackTargetModelHash = target.Model.Hash;
                    _defenseTargetHandle = 0;
                    _defenseTargetModelHash = 0;
                    _lastVehicleEntryOrderTimes.Clear();
                    _lastVehicleEntryTargetHandles.Clear();
                    int ordered = 0;
                    foreach (var bg in _bodyguards)
                    {
                        if (bg != null && bg.Exists() && !bg.IsDead && bg.Handle != target.Handle)
                        {
                            Function.Call((Hash)0xED74007FFB146BC2, bg.Handle);
                            bg.Task.ClearAll();
                            bg.Task.FightAgainst(target);
                            ordered++;
                        }
                    }
                    DiagnosticsManager.LogInfo("Bodyguards", "Aimed hostile attack order issued. Target: " +
                        target.Handle + "; guards: " + ordered + ".");
                    ConfigManager.Notify(string.Format(Localization.Get("Bodyguards", "AttackTargetSuccess", "~r~Bodyguards attacking hostile target! ({0})"), ordered));
                }
                else
                {
                    ConfigManager.Notify(Localization.Get("Bodyguards", "AimAtHostileFirst", "~y~Aim at a hostile NPC first. Friends and squad members are ignored."));
                }
            };
            cmdMenu.AddItem(attackTargetItem);

            var assaultNearestItem = new UIMenuItem(
                Localization.Get("Bodyguards", "AssaultNearest", "Assault Nearest Hostile"),
                Localization.Get("Bodyguards", "AssaultNearestDesc", "Orders all active bodyguards to attack the nearest hostile NPC"));
            assaultNearestItem.Activated += (sender, selected) =>
            {
                Ped player = Game.Player.Character;
                Ped target = player == null || !player.Exists() ? null :
                    FindNearestHostile(player.Position, player, 120.0f);
                if (target == null)
                {
                    ConfigManager.Notify(Localization.Get("Bodyguards", "NoHostileFound", "~y~No hostile NPC found nearby."));
                    return;
                }
                _followOrdersActive = false;
                _defendPositionActive = false;
                _defenseGuardPositions.Clear();
                _wasGuardInCombat.Clear();
                _attackTargetHandle = target.Handle;
                _attackTargetModelHash = target.Model.Hash;
                _defenseTargetHandle = 0;
                _defenseTargetModelHash = 0;
                _lastVehicleEntryOrderTimes.Clear();
                _lastVehicleEntryTargetHandles.Clear();
                int ordered = 0;
                foreach (var bg in _bodyguards)
                {
                    if (bg != null && bg.Exists() && !bg.IsDead && bg.Handle != target.Handle)
                    {
                        Function.Call((Hash)0xED74007FFB146BC2, bg.Handle);
                        bg.Task.ClearAll();
                        bg.Task.FightAgainst(target);
                        ordered++;
                    }
                }
                ConfigManager.Notify(Localization.Get("Bodyguards", "AssaultNearestSuccess", "~r~Bodyguards assaulting nearest hostile!"));
                DiagnosticsManager.LogInfo("Bodyguards", "Assault nearest hostile order issued. Target: " +
                    target.Handle + "; guards: " + ordered + ".");
            };
            cmdMenu.AddItem(assaultNearestItem);

            var holdItem = new UIMenuItem(Localization.Get("Bodyguards", "HoldPosition", "Hold Position (Stay Put)"), Localization.Get("Bodyguards", "HoldPositionDesc", "Members defend the current area"));
            holdItem.Activated += (sender, selected) =>
            {
                Ped holdPlayer = Game.Player.Character;
                if (holdPlayer == null || !holdPlayer.Exists())
                {
                    ConfigManager.Notify(Localization.Get("Bodyguards", "CannotHoldPosition", "~y~Cannot hold position while the player character is unavailable."));
                    return;
                }
                _followOrdersActive = false;
                _attackTargetHandle = 0;
                _attackTargetModelHash = 0;
                _defendPositionActive = true;
                _defenseGuardPositions.Clear();
                _wasGuardInCombat.Clear();
                _defensePosition = holdPlayer.Position;
                _lastDefenseScanTime = 0;
                _defenseTargetHandle = 0;
                _defenseTargetModelHash = 0;
                foreach (var bg in _bodyguards)
                {
                    if (bg != null && bg.Exists() && !bg.IsDead)
                    {
                        _defenseGuardPositions[bg.Handle] = bg.Position;
                        _wasGuardInCombat[bg.Handle] = false;
                        // Release the group lock before removing the ped from the player group.
                        bg.NeverLeavesGroup = false;
                        Function.Call((Hash)0xED74007FFB146BC2, bg.Handle);
                        bg.Task.ClearAll();
                        bg.Task.StandStill(-1);
                    }
                }
                ConfigManager.Notify(Localization.Get("Bodyguards", "MembersHoldingPosition", "~y~Members holding position."));
            };
            cmdMenu.AddItem(holdItem);

            var followItem = new UIMenuItem(Localization.Get("Bodyguards", "FollowPlayer", "Regroup and Follow Player"), Localization.Get("Bodyguards", "FollowPlayerDesc", "Cancels previous orders and resumes following"));
            followItem.Activated += (sender, selected) =>
            {
                _followOrdersActive = true;
                _attackTargetHandle = 0;
                _attackTargetModelHash = 0;
                _defendPositionActive = false;
                _defenseTargetHandle = 0;
                _defenseTargetModelHash = 0;
                _defenseGuardPositions.Clear();
                _wasGuardInCombat.Clear();
                _lastBodyguardPositions.Clear();
                _lastBodyguardProgressTimes.Clear();
                _lastBodyguardFollowTaskTimes.Clear();
                Ped player = Game.Player.Character;
                if (player == null || !player.Exists())
                {
                    ConfigManager.Notify(Localization.Get("Bodyguards", "CannotRegroup", "~y~Cannot regroup: the player character is unavailable."));
                    return;
                }
                foreach (var bg in _bodyguards)
                {
                    if (bg != null && bg.Exists() && !bg.IsDead)
                    {
                        bg.Task.ClearAll();
                        bg.NeverLeavesGroup = false;
                        bg.LeaveGroup();
                        bg.RelationshipGroup = player.RelationshipGroup;
                        bool joined = TryJoinPlayerGroup(bg, player);
                        bg.NeverLeavesGroup = true;
                        if (!joined)
                            Function.Call((Hash)0x304AE42E357B8C7E, bg.Handle, player.Handle,
                                0.0f, -3.0f, 0.0f, 2.5f, -1, 5.0f, true);
                    }
                }
                MaintainBodyguardFollow(player, true);
                ConfigManager.Notify(Localization.Get("Bodyguards", "GangRegrouped", "~g~Gang regrouped with the player."));
            };
            cmdMenu.AddItem(followItem);

            // Dismiss All
            var dismissItem = new UIMenuItem(
                Localization.Get("Bodyguards", "DismissAll", "Dismiss All Bodyguards"),
                Localization.Get("Bodyguards", "DismissAllDesc", "Removes all bodyguards from the group")
            );
            dismissItem.Activated += (sender, selected) =>
            {
                DismissAllBodyguards();
            };
            bgMenu.AddItem(dismissItem);
        }

        private void AddSingleBgItem(UIMenu menu, string label, string modelName, WeaponHash weapon)
        {
            var item = new UIMenuItem(label, string.Format(Localization.Get("Bodyguards", "SpawnBodyguardDesc", "Spawns {0}"), label));
            item.Activated += (sender, selected) =>
            {
                QueueBodyguardSpawn(modelName, weapon, label, null);
            };
            menu.AddItem(item);
        }

        private void AddSquadItem(UIMenu menu, string label, string modelName, WeaponHash weapon, int count)
        {
            var item = new UIMenuItem(label, string.Format(Localization.Get("Bodyguards", "SpawnSquadDesc", "Spawns {0} members at once"), count));
            item.Activated += (sender, selected) =>
            {
                SpawnBatch batch = new SpawnBatch { Label = label, Expected = count };
                for (int i = 0; i < count; i++)
                    QueueBodyguardSpawn(modelName, weapon, label, batch);
            };
            menu.AddItem(item);
        }

        private void AddWeaponEquipItem(UIMenu menu, string label, WeaponHash weapon)
        {
            var item = new UIMenuItem(label, Localization.Get("Bodyguards", "EquipWeaponDesc", "Gives the weapon to all active members"));
            item.Activated += (sender, selected) =>
            {
                int count = 0;
                int failed = 0;
                foreach (var bg in _bodyguards)
                {
                    if (bg != null && bg.Exists() && !bg.IsDead)
                    {
                        try
                        {
                            // Give the weapon without forcibly switching the ped's current weapon.
                            bg.Weapons.Give(weapon, 9999, false, true);
                            if (Function.Call<bool>((Hash)0x8DECB02F88F428BC, bg.Handle, (uint)weapon, false))
                                count++;
                            else
                                failed++;
                        }
                        catch (Exception ex)
                        {
                            failed++;
                            DiagnosticsManager.LogException("Bodyguards.EquipWeapon", ex);
                        }
                    }
                }
                DiagnosticsManager.LogInfo("Bodyguards", "Armory command " + label +
                    " completed. Equipped: " + count + "; failed: " + failed + ".");
                ConfigManager.Notify(string.Format(Localization.Get("Bodyguards", "WeaponEquipResult", "~g~{0} members equipped; ~r~{1} failed."), count, failed));
            };
            menu.AddItem(item);
        }

        private void CompleteSpawnBatch(SpawnBatch batch, bool spawned, bool notify = true)
        {
            if (batch == null) return;
            batch.Completed++;
            if (spawned) batch.Spawned++;
            if (!notify || batch.Completed < batch.Expected) return;

            ConfigManager.Notify(batch.Spawned == batch.Expected
                ? string.Format(Localization.Get("Bodyguards", "SquadSpawnSuccess", "~g~{0} spawned: {1}."), batch.Label, batch.Spawned)
                : string.Format(Localization.Get("Bodyguards", "SquadSpawnPartial", "~y~{0}: spawned {1} of {2}."), batch.Label, batch.Spawned, batch.Expected));
        }

        private void ApplyBodyguardInvincibility(Ped guard, bool enabled)
        {
            if (guard == null || !guard.Exists()) return;
            guard.IsInvincible = enabled;
            // Match PlayerModule: ordinary invincibility alone may not stop collision damage.
            Function.Call((Hash)0xFAEE099C6F890BB8, guard.Handle,
                enabled, enabled, enabled, enabled, enabled, enabled, enabled, enabled);
        }

        private int GetActiveBodyguardCount()
        {
            int activeCount = 0;
            for (int i = 0; i < _bodyguards.Count; i++)
            {
                Ped guard = _bodyguards[i];
                if (guard != null && guard.Exists() && !guard.IsDead)
                    activeCount++;
            }
            return activeCount;
        }

        private void QueueBodyguardSpawn(string modelName, WeaponHash weapon, string displayName, SpawnBatch batch)
        {
            Model model = new Model(modelName);
            try
            {
                Ped player = Game.Player.Character;
                if (player == null || !player.Exists())
                {
                    if (batch == null) ConfigManager.Notify(Localization.Get("Bodyguards", "SpawnNoValidGroup", "~y~The current character has no valid group. Spawn cancelled."));
                    CompleteSpawnBatch(batch, false);
                    return;
                }

                // Count tracked bodyguards, not only group members: Hold/Attack detach peds
                // from the player group, but they still consume the seven-guard cap.
                if (GetActiveBodyguardCount() + _pendingBodyguardSpawns.Count >= 7)
                {
                    if (batch == null) ConfigManager.Notify(Localization.Get("Bodyguards", "SpawnGroupFull", "~y~Your group is full (maximum 7 bodyguards)."));
                    CompleteSpawnBatch(batch, false);
                    return;
                }

                if (!model.IsInCdImage || !model.IsValid)
                {
                    if (batch == null)
                        ConfigManager.Notify(string.Format(Localization.Get("Bodyguards", "SpawnModelInvalid", "~r~Bodyguard model is invalid: {0}"), modelName));
                    DiagnosticsManager.LogWarning("Bodyguards.Spawn", "Rejected invalid bodyguard model " + modelName + ".");
                    CompleteSpawnBatch(batch, false);
                    return;
                }

                // REQUEST_MODEL is asynchronous. Never block a script tick waiting for streaming.
                Function.Call(Hash.REQUEST_MODEL, model.Hash);
                PendingBodyguardSpawn pending = new PendingBodyguardSpawn
                {
                    Model = model,
                    ModelName = modelName,
                    Weapon = weapon,
                    DisplayName = displayName,
                    Batch = batch,
                    RequestedAt = Game.GameTime
                };

                if (batch == null)
                    ConfigManager.Notify(Localization.Get("Bodyguards", "SpawnQueued", "~b~Loading bodyguard model..."));
                // Enqueue last so a failed notification cannot leave a released model queued.
                _pendingBodyguardSpawns.Enqueue(pending);
            }
            catch (Exception ex)
            {
                if (!HasPendingBodyguardModel(model.Hash))
                    try { model.MarkAsNoLongerNeeded(); } catch { }
                DiagnosticsManager.LogException("Bodyguards.Spawn.Queue", ex);
                if (batch == null) ConfigManager.Notify(Localization.Get("Bodyguards", "SpawnFailed", "~r~Could not spawn bodyguard."));
                CompleteSpawnBatch(batch, false);
            }
        }

        private void ProcessPendingBodyguardSpawn()
        {
            int queuedCount = _pendingBodyguardSpawns.Count;
            if (queuedCount == 0) return;

            PendingBodyguardSpawn ready = null;
            bool modelLoaded = false;
            Exception streamingException = null;
            int now = Game.GameTime;

            // Inspect the whole queue so one slow model cannot block unrelated requests.
            // At most one bodyguard is created per tick to avoid a squad-spawn hitch.
            for (int i = 0; i < queuedCount; i++)
            {
                PendingBodyguardSpawn candidate = _pendingBodyguardSpawns.Dequeue();
                bool loaded = false;
                try { loaded = candidate.Model.IsLoaded; }
                catch (Exception ex)
                {
                    ready = candidate;
                    streamingException = ex;
                    break;
                }

                bool timedOut = now - candidate.RequestedAt >= ModelStreamingTimeoutMilliseconds;
                if (loaded || timedOut)
                {
                    ready = candidate;
                    modelLoaded = loaded;
                    break;
                }

                _pendingBodyguardSpawns.Enqueue(candidate);
            }

            if (ready == null) return;
            if (streamingException != null)
            {
                if (!HasPendingBodyguardModel(ready.Model.Hash))
                    try { ready.Model.MarkAsNoLongerNeeded(); } catch { }
                DiagnosticsManager.LogException("Bodyguards.Spawn.Streaming", streamingException);
                if (ready.Batch == null) ConfigManager.Notify(Localization.Get("Bodyguards", "SpawnFailed", "~r~Could not spawn bodyguard."));
                CompleteSpawnBatch(ready.Batch, false);
                return;
            }

            if (!modelLoaded)
            {
                if (!HasPendingBodyguardModel(ready.Model.Hash))
                    try { ready.Model.MarkAsNoLongerNeeded(); } catch { }
                DiagnosticsManager.LogWarning("Bodyguards.Spawn", "Model streaming timed out for " + ready.ModelName + ".");
                if (ready.Batch == null)
                    ConfigManager.Notify(string.Format(Localization.Get("Bodyguards", "SpawnModelLoadFailed", "~r~Bodyguard model could not be loaded: {0}"), ready.ModelName));
                CompleteSpawnBatch(ready.Batch, false);
                return;
            }

            bool releaseModel = !HasPendingBodyguardModel(ready.Model.Hash);
            bool spawned = SpawnBodyguard(ready.Model, ready.ModelName, ready.Weapon,
                ready.DisplayName, ready.Batch == null, releaseModel);
            CompleteSpawnBatch(ready.Batch, spawned);
        }

        private void CancelPendingBodyguardSpawns()
        {
            HashSet<int> releasedModels = new HashSet<int>();
            while (_pendingBodyguardSpawns.Count > 0)
            {
                PendingBodyguardSpawn pending = _pendingBodyguardSpawns.Dequeue();
                try
                {
                    if (pending.Model != null && releasedModels.Add(pending.Model.Hash))
                        pending.Model.MarkAsNoLongerNeeded();
                }
                catch { }
                CompleteSpawnBatch(pending.Batch, false, false);
            }
        }

        private bool HasPendingBodyguardModel(int modelHash)
        {
            foreach (PendingBodyguardSpawn pending in _pendingBodyguardSpawns)
            {
                if (pending != null && pending.Model != null && pending.Model.Hash == modelHash)
                    return true;
            }
            return false;
        }

        private bool IsBodyguardSpawnPositionClear(Vector3 position)
        {
            const float minimumSpacingSquared = 4.0f;
            for (int i = 0; i < _bodyguards.Count; i++)
            {
                Ped existing = _bodyguards[i];
                if (existing == null || !existing.Exists() || existing.IsDead) continue;
                float dx = existing.Position.X - position.X;
                float dy = existing.Position.Y - position.Y;
                float dz = existing.Position.Z - position.Z;
                if (dx * dx + dy * dy + dz * dz < minimumSpacingSquared) return false;
            }
            return true;
        }

        private bool TryGetBodyguardSpawnPosition(Ped player, int index, out Vector3 spawnPosition)
        {
            spawnPosition = Vector3.Zero;
            if (player == null || !player.Exists()) return false;

            // Golden-angle distribution prevents repeated squad spawns from stacking on one point.
            for (int attempt = 0; attempt < 12; attempt++)
            {
                float angle = index * 2.399963f + attempt * 0.523599f;
                float radius = 2.5f + (attempt / 3) * 0.75f;
                Vector3 target = player.Position + new Vector3(
                    (float)Math.Cos(angle) * radius,
                    (float)Math.Sin(angle) * radius, 0.0f);

                for (int i = 0; i < BodyguardSpawnProbeHeights.Length; i++)
                {
                    Vector3 probe = new Vector3(target.X, target.Y,
                        player.Position.Z + BodyguardSpawnProbeHeights[i]);
                    Vector3 safe = World.GetSafeCoordForPed(probe, false, 0);
                    if (safe == Vector3.Zero ||
                        Math.Abs(safe.X - target.X) > 8.0f ||
                        Math.Abs(safe.Y - target.Y) > 8.0f ||
                        Math.Abs(safe.Z - player.Position.Z) > 12.0f ||
                        !IsBodyguardSpawnPositionClear(safe))
                        continue;
                    Function.Call(Hash.REQUEST_COLLISION_AT_COORD, safe.X, safe.Y, safe.Z);
                    spawnPosition = safe + new Vector3(0.0f, 0.0f, 0.5f);
                    return true;
                }

                // Fallback for locations where navmesh lookup fails: require a confirmed
                // ground hit close to the player's elevation and keep guards separated.
                using (OutputArgument groundZ = new OutputArgument())
                {
                    bool hasGround = Function.Call<bool>(Hash.GET_GROUND_Z_FOR_3D_COORD,
                        target.X, target.Y, player.Position.Z + 30.0f, groundZ, false);
                    if (!hasGround) continue;
                    float z = groundZ.GetResult<float>();
                    if (Math.Abs(z - player.Position.Z) > 8.0f) continue;
                    Vector3 grounded = new Vector3(target.X, target.Y, z);
                    if (!IsBodyguardSpawnPositionClear(grounded)) continue;
                    Function.Call(Hash.REQUEST_COLLISION_AT_COORD, grounded.X, grounded.Y, grounded.Z);
                    spawnPosition = grounded + new Vector3(0.0f, 0.0f, 0.5f);
                    return true;
                }
            }
            return false;
        }

        private bool SpawnBodyguard(Model model, string modelName, WeaponHash weapon, string displayName,
            bool notifyFailure, bool releaseModelWhenFinished)
        {
            Ped createdBodyguard = null;
            try
            {
                Ped player = Game.Player.Character;
                if (player == null || !player.Exists())
                {
                    if (notifyFailure) ConfigManager.Notify(Localization.Get("Bodyguards", "SpawnNoValidGroup", "~y~The current character has no valid group. Spawn cancelled."));
                    return false;
                }
                PedGroup playerGroup = GetPlayerGroup(player);
                // Recheck the trainer-owned guard count immediately before creation.
                if (GetActiveBodyguardCount() + _pendingBodyguardSpawns.Count >= 7)
                {
                    if (notifyFailure) ConfigManager.Notify(Localization.Get("Bodyguards", "SpawnGroupFull", "~y~Your group is full (maximum 7 bodyguards)."));
                    return false;
                }

                if (!model.IsInCdImage || !model.IsValid)
                {
                    if (notifyFailure)
                        ConfigManager.Notify(string.Format(Localization.Get("Bodyguards", "SpawnModelInvalid", "~r~Bodyguard model is invalid: {0}"), modelName));
                    DiagnosticsManager.LogWarning("Bodyguards.Spawn", "Rejected invalid bodyguard model " + modelName + ".");
                    return false;
                }
                if (!model.IsLoaded)
                {
                    if (notifyFailure)
                        ConfigManager.Notify(string.Format(Localization.Get("Bodyguards", "SpawnModelLoadFailed", "~r~Bodyguard model could not be loaded: {0}"), modelName));
                    return false;
                }

                Vector3 spawnPos;
                if (!TryGetBodyguardSpawnPosition(player, _bodyguards.Count, out spawnPos))
                {
                    if (notifyFailure)
                        ConfigManager.Notify(Localization.Get("Bodyguards", "SpawnNoSafePosition", "~y~No safe nearby position was found. Bodyguard was not spawned."));
                    DiagnosticsManager.LogWarning("Bodyguards.Spawn", "No safe navmesh spawn position found for " + modelName + ".");
                    return false;
                }
                createdBodyguard = World.CreatePed(model, spawnPos, player.Heading);
                Ped bg = createdBodyguard;
                if (bg == null || !bg.Exists())
                {
                    if (notifyFailure) ConfigManager.Notify(string.Format(Localization.Get("Bodyguards", "SpawnCreateFailed", "~r~Could not create bodyguard: {0}"), displayName));
                    DiagnosticsManager.LogWarning("Bodyguards.Spawn", "World.CreatePed returned no entity for " + modelName + ".");
                    return false;
                }

                bool sniper = weapon == WeaponHash.SniperRifle;
                Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, bg.Handle, true, true);
                bg.IsPersistent = true;
                bg.MaxHealth = sniper ? 400 : 200;
                bg.Health = sniper ? 400 : 200;
                bg.Armor = 100;
                bg.Weapons.Give(weapon, 9999, true, true);
                if (sniper)
                    Function.Call((Hash)0xADF692B254977C0C, bg.Handle, (uint)weapon, true);
                bg.NeverLeavesGroup = true;
                bg.Accuracy = 100;
                // Professional combat ability and longer engagement range improve
                // target acquisition and sustained fire for every guard archetype.
                Function.Call((Hash)0xC7622C0D36B2FDA8, bg.Handle, 2);
                Function.Call(Hash.SET_PED_COMBAT_RANGE, bg.Handle, 2);
                Function.Call(Hash.SET_PED_COMBAT_MOVEMENT, bg.Handle, sniper ? 1 : 2);
                Function.Call((Hash)0x614DA022990752DC, bg.Handle, 1000);
                bg.RelationshipGroup = player.RelationshipGroup;

                if (playerGroup != null && playerGroup.MemberCount < 7)
                {
                    try { playerGroup.Add(bg, false); }
                    catch (Exception groupException)
                    {
                        DiagnosticsManager.LogException("Bodyguards.Spawn.GroupJoin", groupException);
                    }
                }
                Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, bg.Handle, 5, true);
                Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, bg.Handle, 46, true);
                if (_godModeSquad) ApplyBodyguardInvincibility(bg, true);

                _bodyguards.Add(bg);
                if (_attackTargetHandle != 0)
                {
                    Ped attackTarget = new Ped(_attackTargetHandle);
                    if (attackTarget.Exists() && !attackTarget.IsDead &&
                        attackTarget.Model.Hash == _attackTargetModelHash)
                    {
                        bg.NeverLeavesGroup = false;
                        Function.Call((Hash)0xED74007FFB146BC2, bg.Handle);
                        bg.Task.ClearAll();
                        bg.Task.FightAgainst(attackTarget);
                    }
                    else
                    {
                        _attackTargetHandle = 0;
                        _attackTargetModelHash = 0;
                        _followOrdersActive = true;
                    }
                }
                if (_defendPositionActive)
                {
                    bg.NeverLeavesGroup = false;
                    Function.Call((Hash)0xED74007FFB146BC2, bg.Handle);
                    _defenseGuardPositions[bg.Handle] = bg.Position;
                    _wasGuardInCombat[bg.Handle] = false;
                    bg.Task.ClearAll();
                    bg.Task.StandStill(-1);
                }
                else if (_followOrdersActive && _attackTargetHandle == 0)
                {
                    bg.NeverLeavesGroup = true;
                    TryJoinPlayerGroup(bg, player);
                    MaintainBodyguardFollow(player, false);
                }
                DiagnosticsManager.LogInfo("Bodyguards", (sniper ? "Sniper bodyguard" : "Bodyguard") +
                    " spawned. Entity handle: " + bg.Handle + "; active count: " + _bodyguards.Count +
                    "; health: " + bg.MaxHealth + "; armor: " + bg.Armor + ".");
                return true;
            }
            catch (Exception ex)
            {
                DiagnosticsManager.LogException("Bodyguards.Spawn", ex);
                try
                {
                    if (createdBodyguard != null && createdBodyguard.Exists())
                    {
                        _bodyguards.Remove(createdBodyguard);
                        ApplyBodyguardInvincibility(createdBodyguard, false);
                        createdBodyguard.NeverLeavesGroup = false;
                        createdBodyguard.LeaveGroup();
                        createdBodyguard.Delete();
                    }
                }
                catch (Exception cleanupException)
                {
                    DiagnosticsManager.LogException("Bodyguards.Spawn.Cleanup", cleanupException);
                    try
                    {
                        if (createdBodyguard != null && createdBodyguard.Exists())
                            createdBodyguard.MarkAsNoLongerNeeded();
                    }
                    catch (Exception fallbackException)
                    {
                        DiagnosticsManager.LogException("Bodyguards.Spawn.CleanupFallback", fallbackException);
                    }
                }
                if (notifyFailure) ConfigManager.Notify(Localization.Get("Bodyguards", "SpawnFailed", "~r~Could not spawn bodyguard."));
                return false;
            }
            finally
            {
                if (releaseModelWhenFinished)
                    try { model.MarkAsNoLongerNeeded(); } catch { }
            }
        }

        private void DismissAllBodyguards()
        {
            CancelPendingBodyguardSpawns();
            _followOrdersActive = true;
            _defendPositionActive = false;
            _attackTargetHandle = 0;
            _attackTargetModelHash = 0;
            _defenseTargetHandle = 0;
            _defenseTargetModelHash = 0;
            int count = 0;
            for (int i = _bodyguards.Count - 1; i >= 0; i--)
            {
                Ped bg = _bodyguards[i];
                try
                {
                    if (bg != null && bg.Exists())
                    {
                        ApplyBodyguardInvincibility(bg, false);
                        bg.NeverLeavesGroup = false;
                        bg.LeaveGroup();
                        bg.Delete();
                        if (!bg.Exists()) count++;
                        else
                        {
                            bg.MarkAsNoLongerNeeded();
                            DiagnosticsManager.LogWarning("Bodyguards.Dismiss",
                                "Delete did not remove bodyguard entity " + bg.Handle + ".");
                        }
                    }
                }
                catch (Exception ex)
                {
                    DiagnosticsManager.LogException("Bodyguards.Dismiss", ex);
                    try { if (bg != null && bg.Exists()) bg.MarkAsNoLongerNeeded(); } catch { }
                }
            }
            _bodyguards.Clear();
            _defenseGuardPositions.Clear();
            _wasGuardInCombat.Clear();
            _deadBodyguardSince.Clear();
            ClearTrackingState();
            ConfigManager.Notify(string.Format(Localization.Get("Bodyguards", "MembersDismissed", "~y~{0} members dismissed."), count));
            DiagnosticsManager.LogInfo("Bodyguards", "Dismiss all completed. Removed: " + count + ".");
        }

        private void ClearTrackingState()
        {
            _lastVehicleEntryOrderTimes.Clear();
            _lastVehicleExitOrderTimes.Clear();
            _lastVehicleEntryTargetHandles.Clear();
            _lastBodyguardPositions.Clear();
            _lastBodyguardProgressTimes.Clear();
            _lastBodyguardFollowTaskTimes.Clear();
            ResetVehicleSeatCache();
            _nextRegroupGuardIndex = 0;
            _lastRegroupTeleportTime = 0;
            _lastFollowMaintenanceTime = 0;
            _lastDefenseScanTime = 0;
        }

        private PedGroup GetPlayerGroup(Ped player)
        {
            if (player == null || !player.Exists() || !player.IsInGroup) return null;
            PedGroup group = player.CurrentPedGroup;
            return group != null && group.Exists() ? group : null;
        }

        private bool TryJoinPlayerGroup(Ped guard, Ped player)
        {
            if (guard == null || !guard.Exists() || player == null || !player.Exists()) return false;
            PedGroup group = GetPlayerGroup(player);
            if (group == null) return false;
            if (group.Contains(guard)) return true;
            if (group.MemberCount >= 7) return false;
            group.Add(guard, false);
            return group.Contains(guard);
        }

        public void OnAborted()
        {
            CancelPendingBodyguardSpawns();
            _followOrdersActive = false;
            _defendPositionActive = false;
            _attackTargetHandle = 0;
            _attackTargetModelHash = 0;
            for (int i = _bodyguards.Count - 1; i >= 0; i--)
            {
                Ped guard = _bodyguards[i];
                try
                {
                    if (guard == null || !guard.Exists()) continue;
                    ApplyBodyguardInvincibility(guard, false);
                    guard.NeverLeavesGroup = false;
                    guard.LeaveGroup();
                    guard.Delete();
                }
                catch (Exception ex)
                {
                    DiagnosticsManager.LogException("Bodyguards.AbortCleanup", ex);
                    try { if (guard != null && guard.Exists()) guard.MarkAsNoLongerNeeded(); } catch { }
                }
            }
            _bodyguards.Clear();
            _defenseGuardPositions.Clear();
            _wasGuardInCombat.Clear();
            _deadBodyguardSince.Clear();
            ClearTrackingState();
        }

        public void ReloadSettings()
        {
            _godModeSquad = ConfigManager.GetBool("Bodyguards", "GodModeSquad", false);
            ClearTrackingState();
            for (int i = 0; i < _bodyguards.Count; i++)
            {
                Ped guard = _bodyguards[i];
                if (guard != null && guard.Exists()) ApplyBodyguardInvincibility(guard, _godModeSquad);
            }
        }

        private void ResetVehicleSeatCache()
        {
            _cachedVehicleHandle = 0;
            _cachedVehicleModelHash = 0;
            _cachedVehicleSeatCount = 0;
        }

        private void MaintainBodyguardVehicleRegroup(Ped player, Vehicle vehicle, int now)
        {
            if (player == null || !player.Exists() || vehicle == null || !vehicle.Exists() ||
                vehicle.Speed < 1.0f || _bodyguards.Count == 0 ||
                now - _lastRegroupTeleportTime < BodyguardTeleportIntervalMilliseconds)
                return;

            int count = _bodyguards.Count;
            int startIndex = _nextRegroupGuardIndex % count;
            for (int scan = 0; scan < count; scan++)
            {
                int i = (startIndex + scan) % count;
                Ped guard = _bodyguards[i];
                if (guard == null || !guard.Exists() || guard.IsDead ||
                    guard.IsInVehicle() || guard.IsGettingIntoAVehicle ||
                    Function.Call<bool>((Hash)0x4859F1FC66A6278E, guard.Handle, 0))
                    continue;

                float dx = guard.Position.X - vehicle.Position.X;
                float dy = guard.Position.Y - vehicle.Position.Y;
                float dz = guard.Position.Z - vehicle.Position.Z;
                float distanceSquared = dx * dx + dy * dy + dz * dz;
                if (!IsBodyguardStuck(guard, player, now, vehicle.Speed))
                    continue;

                // Prefer a free passenger seat over teleporting a guard onto the road
                // behind a moving vehicle. Seat-free checks include pending reservations.
                if (distanceSquared <= 3600.0f && _cachedVehicleSeatCount > 1)
                {
                    for (int seat = 0; seat < _cachedVehicleSeatCount - 1; seat++)
                    {
                        if (!Function.Call<bool>((Hash)0x22AC59A870E6A669, vehicle.Handle, seat, true))
                            continue;
                        guard.Task.EnterVehicle(vehicle, (VehicleSeat)seat, 10000, 2.0f);
                        _lastVehicleEntryOrderTimes[guard.Handle] = now;
                        _lastVehicleEntryTargetHandles[guard.Handle] = vehicle.Handle;
                        _lastRegroupTeleportTime = now;
                        return;
                    }
                    _lastRegroupTeleportTime = now;
                    return; // Vehicle full: keep the guard alive and let normal follow continue.
                }

                _lastRegroupTeleportTime = now;
                _nextRegroupGuardIndex = (i + 1) % count;
                if (TryTeleportBodyguardNearPlayer(guard, player, i))
                {
                    _lastBodyguardPositions.Remove(guard.Handle);
                    _lastBodyguardProgressTimes.Remove(guard.Handle);
                    _lastBodyguardFollowTaskTimes.Remove(guard.Handle);
                }
                return;
            }
        }

        private void MaintainBodyguardVehicleEntry(Vehicle vehicle)
        {
            if (vehicle == null || !vehicle.Exists())
            {
                ResetVehicleSeatCache();
                return;
            }

            int modelHash = vehicle.Model.Hash;
            if (_cachedVehicleHandle != vehicle.Handle || _cachedVehicleModelHash != modelHash)
            {
                _cachedVehicleHandle = vehicle.Handle;
                _cachedVehicleModelHash = modelHash;
                _cachedVehicleSeatCount = Function.Call<int>((Hash)0x2AD93716F184EDA4, _cachedVehicleModelHash);
            }
            int seatCount = _cachedVehicleSeatCount;
            int now = Game.GameTime;
            for (int i = 0; i < _bodyguards.Count; i++)
            {
                Ped guard = _bodyguards[i];
                if (guard == null || !guard.Exists() || guard.IsDead) continue;

                if (guard.IsInVehicle())
                {
                    Vehicle occupied = guard.CurrentVehicle;
                    if (occupied != null && occupied.Exists() && occupied.Handle != vehicle.Handle)
                    {
                        int lastExitOrder;
                        if (!_lastVehicleExitOrderTimes.TryGetValue(guard.Handle, out lastExitOrder) ||
                            now - lastExitOrder >= 2000)
                        {
                            Function.Call(Hash.TASK_LEAVE_VEHICLE, guard.Handle, occupied.Handle, 0);
                            _lastVehicleExitOrderTimes[guard.Handle] = now;
                        }
                        _lastVehicleEntryTargetHandles.Remove(guard.Handle);
                        _lastVehicleEntryOrderTimes.Remove(guard.Handle);
                    }
                    else
                    {
                        _lastVehicleEntryOrderTimes.Remove(guard.Handle);
                        _lastVehicleExitOrderTimes.Remove(guard.Handle);
                        _lastVehicleEntryTargetHandles.Remove(guard.Handle);
                    }
                    continue;
                }

                if (guard.IsGettingIntoAVehicle)
                {
                    int targetVehicleHandle;
                    // Do not cancel an in-progress native entry task merely because
                    // this module did not create it. Clearing an untracked task here
                    // can make the guard repeatedly open/close the same door.
                    if (!_lastVehicleEntryTargetHandles.TryGetValue(guard.Handle, out targetVehicleHandle) ||
                        targetVehicleHandle == vehicle.Handle)
                        continue;

                    // Cancel only when our own tracking proves the guard is entering
                    // a different vehicle than the player's current vehicle.
                    guard.Task.ClearAll();
                    _lastVehicleEntryTargetHandles.Remove(guard.Handle);
                    _lastVehicleEntryOrderTimes.Remove(guard.Handle);
                }
                _lastVehicleExitOrderTimes.Remove(guard.Handle);

                if (seatCount <= 1 ||
                    Function.Call<bool>((Hash)0x4859F1FC66A6278E, guard.Handle, 0))
                    continue;

                int lastOrderTime;
                if (_lastVehicleEntryOrderTimes.TryGetValue(guard.Handle, out lastOrderTime) &&
                    now - lastOrderTime < 8000)
                    continue;

                float dx = guard.Position.X - vehicle.Position.X;
                float dy = guard.Position.Y - vehicle.Position.Y;
                float dz = guard.Position.Z - vehicle.Position.Z;
                if (dx * dx + dy * dy + dz * dz > 3600.0f) continue;

                bool seatAssigned = false;
                // Seat -1 belongs to the player. Only assign free passenger seats (0..N-2).
                // Include seats already reserved by another entering ped to avoid duplicate orders.
                for (int seat = 0; seat < seatCount - 1; seat++)
                {
                    if (!Function.Call<bool>((Hash)0x22AC59A870E6A669, vehicle.Handle, seat, true))
                        continue;

                    guard.Task.EnterVehicle(vehicle, (VehicleSeat)seat, 10000, 2.0f);
                    _lastVehicleEntryOrderTimes[guard.Handle] = now;
                    _lastVehicleEntryTargetHandles[guard.Handle] = vehicle.Handle;
                    _lastVehicleExitOrderTimes.Remove(guard.Handle);
                    DiagnosticsManager.LogDetail("Bodyguards", "Ordered bodyguard into passenger seat " + seat +
                        ". Entity handle: " + guard.Handle + "; vehicle handle: " + vehicle.Handle + ".");
                    seatAssigned = true;
                    break;
                }

                if (!seatAssigned)
                    _lastVehicleEntryOrderTimes[guard.Handle] = now;
            }
        }

        private Ped FindNearestHostile(Vector3 center, Ped player, float radius)
        {
            Ped[] nearby = World.GetNearbyPeds(center, radius);
            PedGroup playerGroup = GetPlayerGroup(player);
            Ped best = null;
            float bestDistanceSquared = radius * radius;
            for (int i = 0; i < nearby.Length; i++)
            {
                Ped candidate = nearby[i];
                if (!IsHostilePed(candidate, player, playerGroup)) continue;

                float dx = candidate.Position.X - center.X;
                float dy = candidate.Position.Y - center.Y;
                float dz = candidate.Position.Z - center.Z;
                float distanceSquared = dx * dx + dy * dy + dz * dz;
                if (distanceSquared < bestDistanceSquared)
                {
                    bestDistanceSquared = distanceSquared;
                    best = candidate;
                }
            }
            return best;
        }

        private bool IsHostilePed(Ped candidate, Ped player)
        {
            return IsHostilePed(candidate, player, GetPlayerGroup(player));
        }

        private bool IsHostilePed(Ped candidate, Ped player, PedGroup currentGroup)
        {
            if (candidate == null || !candidate.Exists() || candidate.IsDead ||
                player == null || !player.Exists() || candidate.Handle == player.Handle)
                return false;
            if (!Function.Call<bool>((Hash)0xB980061DA992779D, candidate.Handle))
                return false;
            if (currentGroup != null && currentGroup.Contains(candidate)) return false;

            int relationship = Function.Call<int>((Hash)0xEBA5AD3A0EAF7121,
                candidate.Handle, player.Handle);
            // DISLIKE (4) alone is not proof of an active threat. A guard already
            // fighting a ped is also not proof that the ped initiated the fight; using
            // that state here caused neutral NPCs to be re-selected as hostile targets.
            // Guards defend themselves through normal combat AI; target selection is
            // limited to HATE relationships or NPCs actively fighting the player.
            return relationship == 5 || Function.Call<bool>((Hash)0x4859F1FC66A6278E,
                candidate.Handle, player.Handle);
        }

        private void MonitorDefenseCombatRecovery()
        {
            for (int i = 0; i < _bodyguards.Count; i++)
            {
                Ped guard = _bodyguards[i];
                if (guard == null || !guard.Exists() || guard.IsDead) continue;

                // Target 0 is the native's documented any-combat query pattern.
                bool inCombat = Function.Call<bool>((Hash)0x4859F1FC66A6278E, guard.Handle, 0);
                bool wasInCombat;
                _wasGuardInCombat.TryGetValue(guard.Handle, out wasInCombat);
                if (inCombat)
                {
                    _wasGuardInCombat[guard.Handle] = true;
                    continue;
                }

                if (wasInCombat)
                {
                    guard.Task.ClearAll();
                    ReturnBodyguardToDefensePosition(guard);
                    _wasGuardInCombat[guard.Handle] = false;
                }
            }
        }

        private void ReturnBodyguardToDefensePosition(Ped guard)
        {
            if (guard == null || !guard.Exists() || guard.IsDead) return;
            _wasGuardInCombat[guard.Handle] = false;
            Vector3 destination;
            if (!_defenseGuardPositions.TryGetValue(guard.Handle, out destination))
            {
                guard.Task.StandStill(-1);
                return;
            }

            // Use the navmesh task to return to the exact position captured when
            // Hold Position was activated, then let the task settle the ped there.
            Function.Call((Hash)0x15D3A79D4E44B913, guard.Handle,
                destination.X, destination.Y, destination.Z, 2.0f, -1, 0.5f, 0, -1.0f);
        }

        private void MaintainPositionDefense(int now)
        {
            if (!_defendPositionActive ||
                now - _lastDefenseScanTime < DefenseScanIntervalMilliseconds) return;
            _lastDefenseScanTime = now;
            Ped player = Game.Player.Character;
            Ped threat = player == null || !player.Exists() ? null :
                FindNearestHostile(_defensePosition, player, 40.0f);
            if (threat == null)
            {
                if (_defenseTargetHandle != 0)
                {
                    _defenseTargetHandle = 0;
                    _defenseTargetModelHash = 0;
                    for (int i = 0; i < _bodyguards.Count; i++)
                    {
                        Ped guard = _bodyguards[i];
                        if (guard == null || !guard.Exists() || guard.IsDead) continue;
                        guard.Task.ClearAll();
                        ReturnBodyguardToDefensePosition(guard);
                    }
                }
                MonitorDefenseCombatRecovery();
                return;
            }
            if (_defenseTargetHandle == threat.Handle && _defenseTargetModelHash == threat.Model.Hash) return;
            _defenseTargetHandle = threat.Handle;
            _defenseTargetModelHash = threat.Model.Hash;
            int ordered = 0;
            for (int i = 0; i < _bodyguards.Count; i++)
            {
                Ped guard = _bodyguards[i];
                if (guard == null || !guard.Exists() || guard.IsDead) continue;
                guard.Task.ClearAll();
                guard.Task.FightAgainst(threat);
                _wasGuardInCombat[guard.Handle] = true;
                ordered++;
            }
            DiagnosticsManager.LogInfo("Bodyguards", "Defensive order engaged hostile. Target: " +
                threat.Handle + "; guards: " + ordered + ".");
        }

        private Vector3 GetBodyguardFormationOffset(int index)
        {
            int row = index / 2;
            float side = index % 2 == 0 ? -2.0f : 2.0f;
            return new Vector3(side, -3.25f - row * 2.5f, 0.0f);
        }

        private bool IsBodyguardStuck(Ped guard, Ped player, int now, float playerSpeed)
        {
            if (guard == null || !guard.Exists() || player == null || !player.Exists()) return false;
            int handle = guard.Handle;
            Vector3 current = guard.Position;
            Vector3 previous;
            int lastProgress;
            if (!_lastBodyguardPositions.TryGetValue(handle, out previous) ||
                !_lastBodyguardProgressTimes.TryGetValue(handle, out lastProgress))
            {
                _lastBodyguardPositions[handle] = current;
                _lastBodyguardProgressTimes[handle] = now;
                return false;
            }
            float dx = current.X - previous.X, dy = current.Y - previous.Y, dz = current.Z - previous.Z;
            if (dx * dx + dy * dy + dz * dz >= 1.0f)
            {
                _lastBodyguardPositions[handle] = current;
                _lastBodyguardProgressTimes[handle] = now;
                return false;
            }
            float px = player.Position.X - current.X, py = player.Position.Y - current.Y, pz = player.Position.Z - current.Z;
            if (now - lastProgress < BodyguardProgressTimeoutMilliseconds ||
                px * px + py * py + pz * pz < 225.0f ||
                playerSpeed < 1.0f ||
                Function.Call<float>((Hash)0xD5037BA82E12416F, guard.Handle) >= 0.5f ||
                // Target 0 checks whether the guard is in any combat state.
                Function.Call<bool>((Hash)0x4859F1FC66A6278E, guard.Handle, 0))
                return false;
            return true;
        }

        private void MaintainBodyguardFollow(Ped player, bool force)
        {
            if (!_followOrdersActive || player == null || !player.Exists()) return;
            int now = Game.GameTime;
            if (!force && now - _lastFollowMaintenanceTime < 1000) return;
            _lastFollowMaintenanceTime = now;
            if (player.IsInVehicle())
            {
                Vehicle playerVehicle = player.CurrentVehicle;
                if (playerVehicle != null && playerVehicle.Exists())
                {
                    MaintainBodyguardVehicleEntry(playerVehicle);
                    MaintainBodyguardVehicleRegroup(player, playerVehicle, now);
                }
                else ResetVehicleSeatCache();
                return;
            }
            ResetVehicleSeatCache();
            for (int exitIndex = 0; exitIndex < _bodyguards.Count; exitIndex++)
            {
                Ped seatedGuard = _bodyguards[exitIndex];
                if (seatedGuard == null || !seatedGuard.Exists()) continue;
                if (seatedGuard.IsGettingIntoAVehicle)
                {
                    // Let the native door/seat transition finish. Clearing this task
                    // every follow-maintenance pass makes guards reopen the same door
                    // indefinitely when the player exits during their entry animation.
                    continue;
                }
                if (!seatedGuard.IsInVehicle())
                {
                    _lastVehicleExitOrderTimes.Remove(seatedGuard.Handle);
                    continue;
                }

                Vehicle occupied = seatedGuard.CurrentVehicle;
                if (occupied == null || !occupied.Exists()) continue;
                int lastExitOrder;
                if (_lastVehicleExitOrderTimes.TryGetValue(seatedGuard.Handle, out lastExitOrder) &&
                    now - lastExitOrder < 2000)
                    continue;

                Function.Call(Hash.TASK_LEAVE_VEHICLE, seatedGuard.Handle, occupied.Handle, 0);
                _lastVehicleExitOrderTimes[seatedGuard.Handle] = now;
                _lastVehicleEntryTargetHandles.Remove(seatedGuard.Handle);
                _lastVehicleEntryOrderTimes.Remove(seatedGuard.Handle);
            }
            int count = _bodyguards.Count;
            if (count == 0) return;
            float playerSpeed = Function.Call<float>((Hash)0xD5037BA82E12416F, player.Handle);
            int startIndex = _nextRegroupGuardIndex % count;
            for (int scan = 0; scan < count; scan++)
            {
                int i = (startIndex + scan) % count;
                Ped guard = _bodyguards[i];
                if (guard == null || !guard.Exists() || guard.IsDead) continue;
                if (guard.IsInVehicle() || guard.IsGettingIntoAVehicle)
                {
                    _lastBodyguardPositions.Remove(guard.Handle);
                    _lastBodyguardProgressTimes.Remove(guard.Handle);
                    _lastBodyguardFollowTaskTimes.Remove(guard.Handle);
                    continue;
                }
                float dx = guard.Position.X - player.Position.X, dy = guard.Position.Y - player.Position.Y,
                    dz = guard.Position.Z - player.Position.Z;
                float distanceSquared = dx * dx + dy * dy + dz * dz;
                // Teleport only a genuinely stalled, non-combat guard. Far-away guards
                // that are already moving keep their normal follow task and avoid navmesh probes.
                bool guardStuck = IsBodyguardStuck(guard, player, now, playerSpeed);
                if (distanceSquared >= BodyguardTeleportDistanceSquared && guardStuck &&
                    now - _lastRegroupTeleportTime >= BodyguardTeleportIntervalMilliseconds)
                {
                    _lastRegroupTeleportTime = now;
                    _nextRegroupGuardIndex = (i + 1) % count;
                    if (TryTeleportBodyguardNearPlayer(guard, player, i))
                    {
                        _lastBodyguardPositions.Remove(guard.Handle);
                        _lastBodyguardProgressTimes.Remove(guard.Handle);
                        _lastBodyguardFollowTaskTimes.Remove(guard.Handle);
                    }
                    return;
                }
                if (guardStuck)
                {
                    guard.Task.ClearAll();
                    Vector3 recoveryOffset = GetBodyguardFormationOffset(i);
                    Function.Call((Hash)0x304AE42E357B8C7E, guard.Handle, player.Handle,
                        recoveryOffset.X, recoveryOffset.Y, recoveryOffset.Z, 2.5f, -1, 5.0f, true);
                    _lastBodyguardPositions[guard.Handle] = guard.Position;
                    _lastBodyguardProgressTimes[guard.Handle] = now;
                    _lastBodyguardFollowTaskTimes[guard.Handle] = now;
                    DiagnosticsManager.LogInfo("Bodyguards", "Follow task refreshed for stalled bodyguard. Handle: " +
                        guard.Handle + "; distance: " + Math.Sqrt(distanceSquared).ToString("0.0") + "m.");
                    continue;
                }
                if (Function.Call<bool>((Hash)0x4859F1FC66A6278E, guard.Handle, 0)) continue;
                if (!force && distanceSquared < 100.0f) continue;
                int lastOrderTime;
                if (!force && _lastBodyguardFollowTaskTimes.TryGetValue(guard.Handle, out lastOrderTime) &&
                    now - lastOrderTime < 3000) continue;
                Vector3 offset = GetBodyguardFormationOffset(i);
                Function.Call((Hash)0x304AE42E357B8C7E, guard.Handle, player.Handle,
                    offset.X, offset.Y, offset.Z, 2.5f, -1, 5.0f, true);
                _lastBodyguardFollowTaskTimes[guard.Handle] = now;
            }
        }

        private bool TryTeleportBodyguardNearPlayer(Ped guard, Ped player, int index)
        {
            if (guard == null || !guard.Exists() || player == null || !player.Exists()) return false;

            Vector3 offset = GetBodyguardFormationOffset(index);
            Vector3 forward = player.ForwardVector;
            Vector3 right = new Vector3(forward.Y, -forward.X, 0.0f);
            Vector3 target = player.Position + right * offset.X + forward * offset.Y;

            for (int i = 0; i < BodyguardTeleportProbeOffsets.Length; i++)
            {
                Vector3 probe = new Vector3(target.X, target.Y,
                    player.Position.Z + BodyguardTeleportProbeOffsets[i]);
                Vector3 safePosition = World.GetSafeCoordForPed(probe, false, 0);
                if (safePosition == Vector3.Zero ||
                    Math.Abs(safePosition.X - target.X) > 12.0f ||
                    Math.Abs(safePosition.Y - target.Y) > 12.0f ||
                    Math.Abs(safePosition.Z - player.Position.Z) > 15.0f)
                    continue;

                guard.Task.ClearAll();
                Function.Call(Hash.REQUEST_COLLISION_AT_COORD, safePosition.X, safePosition.Y, safePosition.Z);
                Function.Call(Hash.SET_ENTITY_COORDS_NO_OFFSET, guard.Handle,
                    safePosition.X, safePosition.Y, safePosition.Z + 1.0f, false, false, false);
                guard.Heading = player.Heading;
                TryJoinPlayerGroup(guard, player);

                DiagnosticsManager.LogInfo("Bodyguards", "Bodyguard automatically regrouped near the player. Entity handle: " +
                    guard.Handle + ".");
                return true;
            }

            DiagnosticsManager.LogDetail("Bodyguards", "Automatic regroup skipped: no nearby safe navmesh position was found.");
            return false;
        }

        public void OnTick()
        {
            try
            {
                OnTickCore();
            }
            catch (Exception ex)
            {
                _suppressedOnTickErrors++;
                int now = Game.GameTime;
                if (_lastOnTickErrorLogTime == 0 || now < _lastOnTickErrorLogTime || now - _lastOnTickErrorLogTime >= 5000)
                {
                    _lastOnTickErrorLogTime = now == 0 ? 1 : now;
                    if (_suppressedOnTickErrors > 1)
                        DiagnosticsManager.LogWarning("Bodyguards.OnTick",
                            "Repeated tick exceptions occurred; total since last report: " + _suppressedOnTickErrors + ".");
                    _suppressedOnTickErrors = 0;
                    DiagnosticsManager.LogException("Bodyguards.OnTick", ex);
                }
            }
        }

        private void OnTickCore()
        {
            if (Game.IsScreenFadedOut || Game.IsScreenFadingIn || Game.IsScreenFadingOut || Function.Call<bool>(Hash.IS_CUTSCENE_ACTIVE) || Function.Call<bool>(Hash.IS_PLAYER_SWITCH_IN_PROGRESS))
            {
                int transitionTime = Game.GameTime;
                foreach (PendingBodyguardSpawn pending in _pendingBodyguardSpawns)
                    pending.RequestedAt = transitionTime;
                return;
            }

            ProcessPendingBodyguardSpawn();
            int now = Game.GameTime;
            if (_lastObservedGameTime != 0 && now < _lastObservedGameTime)
            {
                _lastCleanupTime = 0;
                _lastFollowMaintenanceTime = 0;
                _lastRegroupTeleportTime = 0;
                _lastDefenseScanTime = 0;
                _lastOnTickErrorLogTime = 0;
                _suppressedOnTickErrors = 0;
                ClearTrackingState();
                _deadBodyguardSince.Clear();
                foreach (PendingBodyguardSpawn pending in _pendingBodyguardSpawns)
                    pending.RequestedAt = now;
            }
            _lastObservedGameTime = now;
            Ped player = Game.Player.Character;
            if (player != null && player.Exists() && player.Handle != _lastObservedPlayerHandle)
            {
                _lastObservedPlayerHandle = player.Handle;
                for (int p = 0; p < _bodyguards.Count; p++)
                {
                    Ped guard = _bodyguards[p];
                    if (guard == null || !guard.Exists() || guard.IsDead) continue;
                    // Keep the guard aligned with the new protagonist's faction relationships.
                    guard.RelationshipGroup = player.RelationshipGroup;
                    if (_followOrdersActive)
                    {
                        guard.NeverLeavesGroup = false;
                        guard.LeaveGroup();
                        bool joined = TryJoinPlayerGroup(guard, player);
                        guard.NeverLeavesGroup = true;
                        if (!joined)
                            Function.Call((Hash)0x304AE42E357B8C7E, guard.Handle, player.Handle,
                                0.0f, -3.0f, 0.0f, 2.5f, -1, 5.0f, true);
                    }
                }
                ClearTrackingState();
                DiagnosticsManager.LogInfo("Bodyguards", "Player ped changed; bodyguard group links refreshed.");
            }

            if (now - _lastCleanupTime < 1000) return;
            _lastCleanupTime = now;

            if (_attackTargetHandle != 0)
            {
                Ped target = new Ped(_attackTargetHandle);
                if (!target.Exists() || target.IsDead || target.Model.Hash != _attackTargetModelHash)
                {
                    _attackTargetHandle = 0;
                    _attackTargetModelHash = 0;
                    _followOrdersActive = true;
                    for (int a = 0; a < _bodyguards.Count; a++)
                    {
                        Ped guard = _bodyguards[a];
                        if (guard == null || !guard.Exists() || guard.IsDead) continue;
                        guard.Task.ClearAll();
                        guard.NeverLeavesGroup = true;
                        TryJoinPlayerGroup(guard, player);
                    }
                    DiagnosticsManager.LogInfo("Bodyguards", "Attack target ended; follow orders resumed.");
                }
            }
            MaintainPositionDefense(now);
            MaintainBodyguardFollow(player, false);

            for (int i = _bodyguards.Count - 1; i >= 0; i--)
            {
                Ped guard = _bodyguards[i];
                if (guard != null && guard.Exists() && guard.IsDead)
                {
                    int deadSince;
                    if (!_deadBodyguardSince.TryGetValue(guard.Handle, out deadSince))
                    {
                        _deadBodyguardSince[guard.Handle] = now;
                        // Release the dead ped's group slot immediately; physical cleanup
                        // remains delayed to avoid deleting an entity during its death task.
                        try
                        {
                            guard.NeverLeavesGroup = false;
                            guard.LeaveGroup();
                        }
                        catch (Exception ex)
                        {
                            DiagnosticsManager.LogException("Bodyguards.DeadPedGroupRelease", ex);
                        }
                        continue;
                    }
                    if (now - deadSince < 4000) continue;
                }

                if (guard == null || !guard.Exists() || guard.IsDead)
                {
                    int handle = guard == null ? 0 : guard.Handle;
                    string reason = guard == null || !guard.Exists() ? "entity no longer exists" : "dead for at least 4 seconds";
                    if (handle != 0) _deadBodyguardSince.Remove(handle);
                    _bodyguards.RemoveAt(i);
                    if (guard != null && guard.Exists())
                    {
                        try
                        {
                            ApplyBodyguardInvincibility(guard, false);
                            guard.NeverLeavesGroup = false;
                            guard.LeaveGroup();
                            guard.Delete();
                        }
                        catch (Exception ex)
                        {
                            DiagnosticsManager.LogException("Bodyguards.DeadPedCleanup", ex);
                            try { if (guard.Exists()) guard.MarkAsNoLongerNeeded(); } catch { }
                        }
                    }
                    if (handle != 0)
                    {
                        _lastVehicleEntryOrderTimes.Remove(handle);
                        _lastVehicleExitOrderTimes.Remove(handle);
                        _lastVehicleEntryTargetHandles.Remove(handle);
                        _lastBodyguardPositions.Remove(handle);
                        _lastBodyguardProgressTimes.Remove(handle);
                        _lastBodyguardFollowTaskTimes.Remove(handle);
                        _defenseGuardPositions.Remove(handle);
                        _wasGuardInCombat.Remove(handle);
                        _deadBodyguardSince.Remove(handle);
                    }
                    DiagnosticsManager.LogInfo("Bodyguards", "Bodyguard removed from active tracking. Entity handle: " +
                        handle + "; reason: " + reason + "; active count: " + _bodyguards.Count + ".");
                }
            }
        }
    }
}

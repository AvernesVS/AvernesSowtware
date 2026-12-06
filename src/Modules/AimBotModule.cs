using AvernesTreiner.Core;
using GTA;
using GTA.Math;
using GTA.Native;
using NativeUI;
using System;
using System.Collections.Generic;

namespace AvernesTreiner.Modules
{
    public class AimBotModule : IAvernesModule
    {
        public string Name { get { return "Aim Bot"; } }

        private const float MaximumRange = 140.0f;
        private const float MinimumAimDot = 0.76f;
        private const int AimControl = 25;
        private const int HeadBone = 31086;
        private const int ScanInterval = 100;
        private const float MaximumYawStep = 3.2f;
        private const float MaximumPitchStep = 2.4f;

        private bool _enabled = ConfigManager.GetBool("Combat", "AimBotEnabled", false);
        private bool _targetCivilians = ConfigManager.GetBool("Combat", "AimBotTargetCivilians", false);
        private bool _targetHostileNpcs = ConfigManager.GetBool("Combat", "AimBotTargetHostileNpcs", true);
        private bool _targetPolice = ConfigManager.GetBool("Combat", "AimBotTargetPolice", false);
        private bool _targetMissionEnemies = ConfigManager.GetBool("Combat", "AimBotTargetMissionEnemies", true);
        private UIMenuCheckboxItem _aimBotItem;
        private MenuPool _initializedMenuPool;
        private UIMenuCheckboxItem _targetCiviliansItem;
        private UIMenuCheckboxItem _targetHostileNpcsItem;
        private UIMenuCheckboxItem _targetPoliceItem;
        private UIMenuCheckboxItem _targetMissionEnemiesItem;
        private int _lastScanTime;
        private bool _hasScanned;
        private readonly Queue<int> _errorTimes = new Queue<int>();
        private int _targetHandle;
        private int _lastLoggedTargetHandle;
        private int _lastTargetLogTime;
        private int _cachedAimPedHandle;
        private int _cachedAimVehicleHandle;
        private int _cachedAimVehicleClass = -1;

        public void Initialize(UIMenu mainMenu, MenuPool menuPool)
        {
            if (mainMenu == null || menuPool == null || ReferenceEquals(_initializedMenuPool, menuPool)) return;
            _initializedMenuPool = menuPool;
            UIMenu combatMenu = menuPool.AddSubMenu(mainMenu,
                Localization.Get("Combat", "AimBotTitle", "Aim Bot"));

            var aimBotItem = new UIMenuCheckboxItem(
                Localization.Get("Combat", "AimBotEnabled", "Aim Bot"),
                _enabled,
                Localization.Get("Combat", "AimBotEnabledDesc",
                    "Smoothly assists aim against hostile NPCs and mission enemies. Does not fire automatically."));
            aimBotItem.CheckboxEvent += (sender, state) =>
            {
                bool wasEnabled = _enabled;
                _enabled = state;
                _targetHandle = 0;
                _hasScanned = false;
                if (_enabled && !wasEnabled) _errorTimes.Clear();
                ConfigManager.SetBool("Combat", "AimBotEnabled", _enabled);
                DiagnosticsManager.LogInfo("AimBot", _enabled ? "Aim Bot enabled." : "Aim Bot disabled.");
            };
            _aimBotItem = aimBotItem;
            combatMenu.AddItem(aimBotItem);

            _targetCiviliansItem = AddTargetOption(combatMenu, "AimBotTargetCivilians",
                "AimBotCivilians", "AimBotCiviliansDesc", _targetCivilians,
                delegate(bool value) { _targetCivilians = value; });
            _targetHostileNpcsItem = AddTargetOption(combatMenu, "AimBotTargetHostileNpcs",
                "AimBotHostileNpcs", "AimBotHostileNpcsDesc", _targetHostileNpcs,
                delegate(bool value) { _targetHostileNpcs = value; });
            _targetPoliceItem = AddTargetOption(combatMenu, "AimBotTargetPolice",
                "AimBotPolice", "AimBotPoliceDesc", _targetPolice,
                delegate(bool value) { _targetPolice = value; });
            _targetMissionEnemiesItem = AddTargetOption(combatMenu, "AimBotTargetMissionEnemies",
                "AimBotMissionEnemies", "AimBotMissionEnemiesDesc", _targetMissionEnemies,
                delegate(bool value) { _targetMissionEnemies = value; });
        }

        private UIMenuCheckboxItem AddTargetOption(UIMenu menu, string configKey,
            string labelKey, string descriptionKey, bool initialValue,
            Action<bool> updateValue)
        {
            var item = new UIMenuCheckboxItem(
                Localization.Get("Combat", labelKey, labelKey),
                initialValue,
                Localization.Get("Combat", descriptionKey, ""));
            item.CheckboxEvent += (sender, state) =>
            {
                updateValue(state);
                ConfigManager.SetBool("Combat", configKey, state);
                _targetHandle = 0;
                _hasScanned = false;
            };
            menu.AddItem(item);
            return item;
        }

        public void ReloadSettings()
        {
            _enabled = ConfigManager.GetBool("Combat", "AimBotEnabled", false);
            _targetCivilians = ConfigManager.GetBool("Combat", "AimBotTargetCivilians", false);
            _targetHostileNpcs = ConfigManager.GetBool("Combat", "AimBotTargetHostileNpcs", true);
            _targetPolice = ConfigManager.GetBool("Combat", "AimBotTargetPolice", false);
            _targetMissionEnemies = ConfigManager.GetBool("Combat", "AimBotTargetMissionEnemies", true);
            if (_targetCiviliansItem != null) _targetCiviliansItem.Checked = _targetCivilians;
            if (_targetHostileNpcsItem != null) _targetHostileNpcsItem.Checked = _targetHostileNpcs;
            if (_targetPoliceItem != null) _targetPoliceItem.Checked = _targetPolice;
            if (_targetMissionEnemiesItem != null) _targetMissionEnemiesItem.Checked = _targetMissionEnemies;
            _targetHandle = 0;
            _lastScanTime = 0;
            _hasScanned = false;
            _errorTimes.Clear();
            if (_aimBotItem != null) _aimBotItem.Checked = _enabled;
        }

        public void OnTick()
        {
            if (!_enabled) return;

            try
            {
                RunAimLogic();
            }
            catch (Exception ex)
            {
                int now = Game.GameTime;
                while (_errorTimes.Count > 0 && ElapsedMilliseconds(now, _errorTimes.Peek()) > 10000u)
                    _errorTimes.Dequeue();
                _errorTimes.Enqueue(now);

                SetTarget(0);
                DiagnosticsManager.LogException("AimBot", ex);

                if (_errorTimes.Count >= 5 && _enabled)
                {
                    _enabled = false;
                    _targetHandle = 0;
                    if (_aimBotItem != null) _aimBotItem.Checked = false;
                    ConfigManager.SetBool("Combat", "AimBotEnabled", false);
                    DiagnosticsManager.LogWarning("AimBot", "Aim Bot was automatically disabled after five errors within ten seconds.");
                    ConfigManager.Notify(Localization.Get("Diagnostics", "AimBotAutoDisabled",
                        "~r~Aim Bot disabled after repeated errors. Check the diagnostics report."));
                }
            }
        }

        private void RunAimLogic()
        {
            Ped player;
            if (!PlayerStateService.TryGetCharacter(out player) || player.IsDead)
            {
                SetTarget(0);
                return;
            }

            // Safety interlock: do not run target scans or camera natives while the player is driving.
            // Hostile NPCs in vehicles remain targetable when the player is on foot.
            if (player.IsInVehicle())
            {
                SetTarget(0);
                return;
            }

            // The native free-aim state is authoritative; control polling remains as a
            // fallback for input modes where GTA reports the aim control as disabled.
            bool aiming = Function.Call<bool>((Hash)0x2E397FD2ECD37C87, Game.Player.Handle) ||
                Function.Call<bool>(Hash.IS_CONTROL_PRESSED, 0, AimControl) ||
                Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, AimControl);
            if (!aiming)
            {
                SetTarget(0);
                return;
            }

            bool manualCameraInput = HasManualCameraInput();
            int now = Game.GameTime;
            // Do not replace the current target while the player is manually steering the camera.
            if (!manualCameraInput &&
                (!_hasScanned || ElapsedMilliseconds(now, _lastScanTime) >= (uint)ScanInterval))
            {
                _hasScanned = true;
                _lastScanTime = now;
                int nextTarget = FindBestTarget(player);
                SetTarget(nextTarget);
            }

            if (_targetHandle == 0) return;

            // Revalidate the locked target every frame; manual camera movement may leave
            // the aim cone temporarily, but must not immediately discard the target lock.
            Ped target = new Ped(_targetHandle);
            int playerGroup = Function.Call<int>((Hash)0xF162E133B4E7A675, player.Handle);
            if (!target.Exists() || target.IsDead ||
                !IsEnemy(target, player, playerGroup) ||
                !IsTargetWithinRange(target))
            {
                SetTarget(0);
                return;
            }

            if (!manualCameraInput)
            {
                if (!IsTargetWithinAimConstraints(target))
                {
                    SetTarget(0);
                    return;
                }
                MoveAimTowardPosition(player, GetAimPosition(target));
            }
        }

        private void SetTarget(int handle)
        {
            if (_targetHandle == handle) return;
            _targetHandle = handle;

            int now = Game.GameTime;
            if (handle != 0)
            {
                if (_lastLoggedTargetHandle == handle && ElapsedMilliseconds(now, _lastTargetLogTime) < 10000u) return;
                _lastLoggedTargetHandle = handle;
                _lastTargetLogTime = now;
                DiagnosticsManager.LogDetail("AimBot", "Hostile NPC target selected. Entity handle: " + handle + ".");
            }
            else
            {
                _lastLoggedTargetHandle = 0;
                _lastTargetLogTime = 0;
                DiagnosticsManager.LogDetail("AimBot", "Aim target cleared.");
            }
        }

        private bool TryGetCamera(out Vector3 cameraPosition, out Vector3 cameraDirection)
        {
            cameraPosition = Vector3.Zero;
            cameraDirection = Vector3.Zero;
            try
            {
                cameraPosition = GameplayCamera.Position;
                cameraDirection = GameplayCamera.Direction;
                return IsFinite(cameraPosition.X) && IsFinite(cameraPosition.Y) &&
                    IsFinite(cameraPosition.Z) && IsFinite(cameraDirection.X) &&
                    IsFinite(cameraDirection.Y) && IsFinite(cameraDirection.Z) &&
                    (cameraDirection.X * cameraDirection.X + cameraDirection.Y * cameraDirection.Y + cameraDirection.Z * cameraDirection.Z) > 0.0001f;
            }
            catch
            {
                return false;
            }
        }

        private bool IsTargetWithinRange(Ped target)
        {
            Vector3 cameraPosition;
            Vector3 cameraDirection;
            if (!TryGetCamera(out cameraPosition, out cameraDirection)) return false;
            Vector3 aimPosition = GetAimPosition(target);
            float dx = aimPosition.X - cameraPosition.X;
            float dy = aimPosition.Y - cameraPosition.Y;
            float dz = aimPosition.Z - cameraPosition.Z;
            float distanceSquared = dx * dx + dy * dy + dz * dz;
            return distanceSquared > 0.01f && distanceSquared <= MaximumRange * MaximumRange;
        }

        private bool IsTargetWithinAimConstraints(Ped target)
        {
            Vector3 cameraPosition;
            Vector3 cameraDirection;
            if (!TryGetCamera(out cameraPosition, out cameraDirection)) return false;

            Vector3 aimPosition = GetAimPosition(target);
            float dx = aimPosition.X - cameraPosition.X;
            float dy = aimPosition.Y - cameraPosition.Y;
            float dz = aimPosition.Z - cameraPosition.Z;
            float distanceSquared = dx * dx + dy * dy + dz * dz;
            if (distanceSquared <= 0.01f || distanceSquared > MaximumRange * MaximumRange)
                return false;

            float distance = (float)Math.Sqrt(distanceSquared);
            float dot = (cameraDirection.X * dx + cameraDirection.Y * dy +
                cameraDirection.Z * dz) / distance;
            return dot >= MinimumAimDot;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static uint ElapsedMilliseconds(int now, int then)
        {
            return unchecked((uint)(now - then));
        }

        private int FindBestTarget(Ped player)
        {
            Vector3 cameraPosition;
            Vector3 cameraDirection;
            if (!TryGetCamera(out cameraPosition, out cameraDirection)) return 0;
            float bestScore = float.MinValue;
            int bestHandle = 0;
            float maxDistanceSquared = MaximumRange * MaximumRange;

            // Restrict enumeration to entities near the camera instead of every
            // entity currently registered in the world pools.
            Ped[] peds = World.GetNearbyPeds(cameraPosition, MaximumRange);
            int playerGroup = Function.Call<int>((Hash)0xF162E133B4E7A675, player.Handle);
            for (int i = 0; i < peds.Length; i++)
            {
                Ped candidate = peds[i];
                if (candidate == null || !candidate.Exists() || candidate.Handle == player.Handle ||
                    candidate.IsDead || !IsEnemy(candidate, player, playerGroup))
                    continue;

                Vector3 aimPosition = GetAimPosition(candidate);
                float dx = aimPosition.X - cameraPosition.X;
                float dy = aimPosition.Y - cameraPosition.Y;
                float dz = aimPosition.Z - cameraPosition.Z;
                float distanceSquared = dx * dx + dy * dy + dz * dz;
                if (distanceSquared <= 0.01f || distanceSquared > maxDistanceSquared) continue;

                float distance = (float)Math.Sqrt(distanceSquared);
                float dot = cameraDirection.X * dx / distance +
                    cameraDirection.Y * dy / distance +
                    cameraDirection.Z * dz / distance;
                // The exact free-aim target has priority, but never bypasses
                // the configured range or camera-cone checks.
                if (dot < MinimumAimDot) continue;
                bool exactAimTarget = Function.Call<bool>(
                    (Hash)0x3C06B5C839B38F7B, Game.Player.Handle, candidate.Handle);
                if (!exactAimTarget)
                {
                    if (!Function.Call<bool>(Hash.IS_ENTITY_ON_SCREEN, candidate.Handle)) continue;
                    if (!Function.Call<bool>(Hash.HAS_ENTITY_CLEAR_LOS_TO_ENTITY,
                        player.Handle, candidate.Handle, 17)) continue;
                }

                float score = exactAimTarget ? 1000.0f : dot * 3.0f - distance / MaximumRange;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestHandle = candidate.Handle;
                }
            }

            return bestHandle;
        }

        private bool IsEnemy(Ped candidate, Ped player, int playerGroup)
        {
            if (candidate == null || !candidate.Exists() || candidate.Handle == player.Handle ||
                candidate.IsDead || Function.Call<bool>(Hash.IS_PED_A_PLAYER, candidate.Handle))
                return false;

            // Aim Bot is for human opponents only: explicitly reject wildlife and pets.
            if (!Function.Call<bool>((Hash)0xB980061DA992779D, candidate.Handle))
                return false;

            // Exclude only members of the player's actual ped group. Relationship
            // groups are faction relationships and are not the same as squad membership.
            if (playerGroup != 0)
            {
                int candidateGroup = Function.Call<int>((Hash)0xF162E133B4E7A675, candidate.Handle);
                if (candidateGroup == playerGroup) return false;
            }

            if (Function.Call<bool>((Hash)0x12534C348C6CB68B, candidate.Handle))
                return false;

            int relationship = Function.Call<int>((Hash)0xEBA5AD3A0EAF7121,
                candidate.Handle, player.Handle);
            // GTA relationship values 4 and 5 mean dislike/hate; 255 is an invalid/sentinel value.
            bool hostileRelationship = relationship >= 4 && relationship <= 5;
            bool fightingPlayer = Function.Call<bool>((Hash)0x4859F1FC66A6278E,
                candidate.Handle, player.Handle);

            // Story mission objectives commonly receive a red entity blip before combat starts.
            bool markedAsMissionEnemy = HasRedEntityBlip(candidate);

            // GET_PED_TYPE: 6 = Cop, 27 = SWAT. Police can be selected independently of wanted level.
            int pedType = Function.Call<int>((Hash)0xFF059E1E4C01E63C, candidate.Handle);
            bool policePed = pedType == 6 || pedType == 27;

            bool hostileTarget = !policePed && (hostileRelationship || fightingPlayer);
            bool civilianTarget = !policePed && (pedType == 4 || pedType == 5) && !markedAsMissionEnemy;

            return (_targetHostileNpcs && hostileTarget) ||
                (_targetPolice && policePed) ||
                (_targetMissionEnemies && markedAsMissionEnemy) ||
                (_targetCivilians && civilianTarget);
        }

        private bool HasRedEntityBlip(Ped ped)
        {
            int blip = Function.Call<int>((Hash)0xBC8DBDCA2436F7E8, ped.Handle);
            if (blip == 0 || !Function.Call<bool>((Hash)0xA6DB27D19ECBB7DA, blip))
                return false;

            // Blip colour 1 is the standard red hostile/objective colour.
            return Function.Call<int>((Hash)0xDF729E8D20CF7327, blip) == 1;
        }

        private Vector3 GetAimPosition(Ped ped)
        {
            // Use the actual head bone for vehicle occupants instead of Spine3.
            // This moves the aim point from the torso to the visible upper body/head.
            bool inVehicle = ped.IsInVehicle();
            Vector3 position = Function.Call<Vector3>((Hash)0x17C07FC640E86B4E,
                ped.Handle, HeadBone, 0.0f, 0.0f, 0.0f);

            if (!inVehicle)
            {
                _cachedAimPedHandle = 0;
                _cachedAimVehicleHandle = 0;
                _cachedAimVehicleClass = -1;
                return position + new Vector3(0.0f, 0.0f, -0.05f);
            }

            // Resolve the vehicle class only when the ped/vehicle changes. This keeps
            // the truck-specific correction from adding a class native every frame.
            int vehicleHandle = Function.Call<int>((Hash)0x9A9112A0FE9A4713, ped.Handle, false);
            if (vehicleHandle == 0)
            {
                _cachedAimPedHandle = ped.Handle;
                _cachedAimVehicleHandle = 0;
                _cachedAimVehicleClass = -1;
                return position + new Vector3(0.0f, 0.0f, 0.05f);
            }

            if (_cachedAimPedHandle != ped.Handle || _cachedAimVehicleHandle != vehicleHandle)
            {
                _cachedAimPedHandle = ped.Handle;
                _cachedAimVehicleHandle = vehicleHandle;
                _cachedAimVehicleClass = Function.Call<int>((Hash)0x29439776AAA00A62, vehicleHandle);
            }

            // Keep the tested truck correction. In passenger cars the previous +0.50 m
            // offset placed the aim point too high near/above the roofline; aim into the cabin.
            bool heavyTruck = _cachedAimVehicleClass == 10 || _cachedAimVehicleClass == 20;
            bool motorcycleOrBicycle = _cachedAimVehicleClass == 8 || _cachedAimVehicleClass == 13;
            bool passengerCarClass = (_cachedAimVehicleClass >= 0 && _cachedAimVehicleClass <= 7) ||
                _cachedAimVehicleClass == 9;
            // Bike riders' head bone is already the correct point; the generic +0.50 m
            // vehicle offset pushed the aim point above the rider and caused misses.
            float verticalOffset = heavyTruck ? 0.45f :
                (motorcycleOrBicycle ? 0.0f : (passengerCarClass ? 0.25f : 0.50f));
            return position + new Vector3(0.0f, 0.0f, verticalOffset);
        }

        private static bool IsSniperWeapon(Ped player)
        {
            if (player == null || !player.Exists()) return false;
            int weaponHash = Function.Call<int>((Hash)0x0A6DB4965674D243, player.Handle);
            int weaponGroup = Function.Call<int>((Hash)0xC3287EE3050FB74C, weaponHash);
            return unchecked((uint)weaponGroup) == 0xB7BBD827u;
        }

        private static bool HasManualCameraInput()
        {
            const float inputThreshold = 0.02f;
            for (int group = 0; group <= 2; group++)
            {
                float horizontal = Function.Call<float>((Hash)0xEC3C9B8D5327B563, group, 1);
                float vertical = Function.Call<float>((Hash)0xEC3C9B8D5327B563, group, 2);
                float disabledHorizontal = Function.Call<float>((Hash)0x11E65974A982637C, group, 1);
                float disabledVertical = Function.Call<float>((Hash)0x11E65974A982637C, group, 2);
                if (Math.Abs(horizontal) > inputThreshold ||
                    Math.Abs(vertical) > inputThreshold ||
                    Math.Abs(disabledHorizontal) > inputThreshold ||
                    Math.Abs(disabledVertical) > inputThreshold)
                    return true;
            }
            return false;
        }

        private void MoveAimTowardPosition(Ped player, Vector3 head)
        {
            Vector3 cameraPosition = Function.Call<Vector3>((Hash)0x14D6F5678D8F1B37);
            float dx = head.X - cameraPosition.X;
            float dy = head.Y - cameraPosition.Y;
            float dz = head.Z - cameraPosition.Z;
            float horizontalDistance = (float)Math.Sqrt(dx * dx + dy * dy);
            if (horizontalDistance < 0.01f) return;

            float targetWorldHeading = (float)(Math.Atan2(-dx, dy) * 180.0 / Math.PI);
            float targetRelativeHeading = NormalizeAngle(targetWorldHeading - player.Heading);
            float currentRelativeHeading = Function.Call<float>((Hash)0x743607648ADD4587);
            bool sniperWeapon = IsSniperWeapon(player);
            float yawStep = sniperWeapon ? 1.4f : MaximumYawStep;
            float pitchStep = sniperWeapon ? 1.0f : MaximumPitchStep;
            float nextHeading = MoveTowardAngle(
                currentRelativeHeading, targetRelativeHeading, yawStep);
            Function.Call((Hash)0xB4EC2312F4E5B1F1, nextHeading);

            float targetPitch = (float)(Math.Atan2(dz, horizontalDistance) * 180.0 / Math.PI);
            targetPitch = Clamp(targetPitch, -89.0f, 89.0f);
            float currentPitch = Function.Call<float>((Hash)0x3A6867B4845BEDA2);
            float nextPitch = MoveToward(currentPitch, targetPitch, pitchStep);
            Function.Call((Hash)0x6D0858B8EDFD2B7D, nextPitch, 1.0f);
        }

        private static float NormalizeAngle(float angle)
        {
            while (angle > 180.0f) angle -= 360.0f;
            while (angle < -180.0f) angle += 360.0f;
            return angle;
        }

        private static float MoveTowardAngle(float current, float target, float maxStep)
        {
            return NormalizeAngle(current + Clamp(NormalizeAngle(target - current), -maxStep, maxStep));
        }

        private static float MoveToward(float current, float target, float maxStep)
        {
            return current + Clamp(target - current, -maxStep, maxStep);
        }

        private static float Clamp(float value, float minimum, float maximum)
        {
            return value < minimum ? minimum : (value > maximum ? maximum : value);
        }
    }
}
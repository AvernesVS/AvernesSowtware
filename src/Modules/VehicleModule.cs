using AvernesTreiner.Core;
using AvernesTreiner.Modules;
using GTA.Math;
using GTA.Native;
using GTA;
using NativeUI;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System;

namespace AvernesTreiner.Modules
{
    public class VehicleModule : IAvernesModule, IAvernesAbortableModule
    {
        public string Name { get { return "Vehicle"; } }

        private MenuPool _pool;
        private bool _vehicleGodMode = ConfigManager.GetBool("Vehicle", "VehicleGodMode", false);
        private bool _speedBoost = ConfigManager.GetBool("Vehicle", "SpeedBoost", false);
        private bool _hornJump = ConfigManager.GetBool("Vehicle", "HornJump", false);
        private bool _vehicleJump = ConfigManager.GetBool("Vehicle", "VehicleJump", false);
        private bool _speedometer = ConfigManager.GetBool("Vehicle", "Speedometer", false);
        private bool _driftMode = ConfigManager.GetBool("Vehicle", "DriftMode", false);
        private bool _seatbelt = ConfigManager.GetBool("Vehicle", "Seatbelt", true);
        private bool _autoRepair = ConfigManager.GetBool("Vehicle", "AutoRepair", false);
        private Vehicle _driftVehicle;
        private int _driftVehicleModelHash;
        private Vehicle _godModeVehicle;
        private int _godModeVehicleModelHash;
        private Vehicle _nitroVehicle;
        private int _nitroVehicleModelHash;
        private float _nitroOriginalMaxSpeed;
        private bool _nitroWasActive;
        private int _lastEnteredVehicleHandle;
        private int _lastRadioControlVehicleHandle;
        private int _lastRadioControlTime;
        private bool _superTorque = ConfigManager.GetBool("Vehicle", "SuperTorque", false);
        private Vehicle _superTorqueVehicle;
        private int _superTorqueVehicleModelHash;
        private float _superTorqueOriginalMultiplier;
        private bool _autoFlip = ConfigManager.GetBool("Vehicle", "AutoFlip", false);
        private readonly Dictionary<string, int> _categorySelectionByName = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private int _lastCategorySelection;
        private string _lastSpawnedVehicleModel;
        private UIMenuItem _quickSpawnItem;
        private int _pendingVehicleSpawnRequestId;
        private int _pendingVehicleSpawnPlayerHandle;
        private string _pendingVehicleSpawnModelName;
        private int _pendingSpawnEntryVehicleHandle;
        private int _pendingSpawnEntryPlayerHandle;
        private int _pendingSpawnEntryModelHash;
        private int _pendingSpawnEntryStartedTime;
        private string _pendingSpawnEntryModelName;
        private const int SpawnVehiclePhysicsSettleMilliseconds = 300;
        private int _pendingRampSpawnRequestId;
        private int _pendingRampSpawnPlayerHandle;
        private int _pendingRampSpawnVehicleHandle;
        private int _lastVehicleGodModeMaintenanceTime;
        private int _lastRampCleanupTime;
        private const int MaximumSpawnedRamps = 10;
        private int _pendingDeleteVehicleHandle;
        private int _pendingDeleteVehicleModelHash;
        private int _pendingDeletePlayerHandle;
        private int _pendingDeleteStartedTime;
        private Vehicle _pendingDeleteVehicle;
        private UIText _speedometerText;
        private UIText _autopilotHudText;
        private string _lastSpeedometerCaption;
        private string _lastAutopilotHudCaption;
        private static HashSet<int> _knownDriftVehicleModelHashes;

        // Autopilot State
        private bool _autopilotActive = false;
        private Ped _autopilotDriver;
        private int _autopilotDriverHandle;
        private int _lastOnTickErrorLogTime;
        private int _lastObservedGameTime;
        private int _suppressedOnTickErrors;
        private int _autopilotStartTime = 0;
        private int _autopilotStyle = 786603; // Safe / Legal by default
        private float _autopilotAggressiveness = 0.0f;
        private float _autopilotSpeed = 25.0f; // 90 km/h, matching the menu default
        private Vector3 _autopilotDestination = Vector3.Zero;
        private int _brakeHoldCounter = 0;
        private int _lastMaintenanceTime = 0;
        private int _lastAutoFlipTime = 0;
        private int _lastTrafficRammerCheckTime = 0;
        private int _stuckSinceTime = 0;
        private int _lastStuckTrafficCheckTime = 0;
        private int _lastAutopilotReissueTime = 0;
        private bool _trafficRammer = ConfigManager.GetBool("Vehicle", "TrafficRammer", false);
        private readonly List<Prop> _spawnedRamps = new List<Prop>();
        private static readonly string[] KnownDriftVehicleModels = new string[]
        {
            "futo", "futo2", "zr350", "jester3", "remus", "rt3000",
            "euros", "tampa", "yosemite", "faction", "nebula", "sentinel3"
        };
        private static readonly Dictionary<int, Vehicle> _trackedSpawnedVehicles = new Dictionary<int, Vehicle>();
        // GTA can recycle entity handles. Retain a model fingerprint to avoid treating
        // a different vehicle that inherited a handle as a trainer-spawned vehicle.
        private static readonly Dictionary<int, int> _trackedSpawnedVehicleModelHashes = new Dictionary<int, int>();
        private static readonly Dictionary<int, int> _trackedVehicleGenerations = new Dictionary<int, int>();
        private static readonly Dictionary<int, int> _abandonedSince = new Dictionary<int, int>();
        private static readonly Dictionary<int, int> _vehicleDeletionLastFailureTime = new Dictionary<int, int>();
        // Keep trainer-owned vehicles alive for ten seconds after submersion before
        // the exploded-vehicle cleanup is allowed to remove them.
        private static readonly Dictionary<int, int> _submergedSince = new Dictionary<int, int>();
        private static readonly HashSet<int> _missionSpawnedVehicles = new HashSet<int>();
        private static readonly HashSet<int> _protectedSavedVehicles = new HashSet<int>();
        private bool _missionCleanupTrackingActive = false;
        private sealed class PendingVehicleDeletion
        {
            public int Handle;
            public int Generation;
            public int Attempts;
        }

        private const int MaximumVehicleDeletionAttempts = 5;

        private readonly Queue<PendingVehicleDeletion> _vehicleDeletionQueue = new Queue<PendingVehicleDeletion>();
        private static readonly HashSet<int> _pendingVehicleDeletion = new HashSet<int>();
        private readonly List<int> _trackedVehicleRemovalBuffer = new List<int>();
        private readonly List<int> _explodedVehicleRemovalBuffer = new List<int>();
        private int _lastSpawnCleanupTime = 0;
        private int _lastVehicleDeletionTime = 0;
        private int _lastExplodedVehicleCheckTime = 0;
        private static int _pendingRadioVehicleHandle;
        private static int _pendingRadioUntil;
        private static int _lastRadioRetryTime;

        public void Initialize(UIMenu mainMenu, MenuPool menuPool)
        {
            _pool = menuPool;
            var vehMenu = menuPool.AddSubMenu(mainMenu, Localization.Get("General", "SubmenuVehicle", "Vehicle Options"));

            // Fix & Wash
            var fixItem = new UIMenuItem(Localization.Get("Vehicle", "FixVehicle", "Repair & Wash Vehicle"), Localization.Get("Vehicle", "FixVehicleDesc", "Repairs the bodywork and cleans the vehicle"));
            fixItem.Activated += (sender, selected) =>
            {
                Ped player = Game.Player.Character;
                if (player != null && player.Exists() && player.IsInVehicle())
                {
                    Vehicle v = player.CurrentVehicle;
                    v.Repair();
                    v.Wash();
                    ConfigManager.Notify("~g~Vehicle repaired and cleaned!");
                }
                else
                {
                    ConfigManager.Notify("~r~Repair & Wash requires you to be inside a vehicle. Drive on Water is a separate toggle.");
                }
            };
            vehMenu.AddItem(fixItem);

            // Auto Repair
            var autoRepItem = new UIMenuCheckboxItem(Localization.Get("Vehicle", "AutoRepair", "Auto Repair on Entry"), _autoRepair, Localization.Get("Vehicle", "AutoRepairDesc", "Repairs a damaged vehicle once when you enter it"));
            autoRepItem.CheckboxEvent += (sender, state) => { _autoRepair = state;
 ConfigManager.SetBool("Vehicle", "AutoRepair", _autoRepair); };
            vehMenu.AddItem(autoRepItem);

            // Vehicle God Mode
            var godItem = new UIMenuCheckboxItem(Localization.Get("Vehicle", "VehicleGodMode", "Invincible Vehicle"), _vehicleGodMode, Localization.Get("Vehicle", "VehicleGodModeDesc", "Indestructible"));
            godItem.CheckboxEvent += (sender, state) =>
            {
                _vehicleGodMode = state;

                ConfigManager.SetBool("Vehicle", "VehicleGodMode", _vehicleGodMode);
                Ped player = Game.Player.Character;
                if (_vehicleGodMode && player != null && player.Exists() && player.IsInVehicle()) ApplyVehicleGodMode(player.CurrentVehicle, true);
                else RestoreVehicleGodMode();
            };
            vehMenu.AddItem(godItem);

            // Seatbelt (Anti-Fly through windshield & anti-fall from bikes)
            var seatItem = new UIMenuCheckboxItem(Localization.Get("Vehicle", "Seatbelt", "Seatbelt (Anti-Ejection)"), _seatbelt, Localization.Get("Vehicle", "SeatbeltDesc", "Prevents ejection in crashes"));
            seatItem.CheckboxEvent += (sender, state) =>
            {
                _seatbelt = state;

                ConfigManager.SetBool("Vehicle", "Seatbelt", _seatbelt);
                Ped player = Game.Player.Character;
                if (player != null && player.Exists())
                {
                    Function.Call(Hash.SET_PED_CONFIG_FLAG, player.Handle, 32, !_seatbelt);
                    Function.Call(Hash.SET_PED_CAN_BE_KNOCKED_OFF_VEHICLE, player.Handle, _seatbelt ? 1 : 0);
                }
            };
            vehMenu.AddItem(seatItem);

            // Max Tuning
            var tuneItem = new UIMenuItem(Localization.Get("Vehicle", "MaxTuning", "Fully Upgrade Vehicle"), Localization.Get("Vehicle", "MaxTuningDesc", "Maximum performance upgrades"));
            tuneItem.Activated += (sender, selected) =>
            {
                Ped player = Game.Player.Character;
                if (player != null && player.Exists() && player.IsInVehicle())
                {
                    Vehicle v = player.CurrentVehicle;
                    ApplyMaximumVehicleTuning(v);
                    ConfigManager.Notify("~g~Vehicle fully upgraded. Existing horn sound preserved.");
                }
                else
                {
                    ConfigManager.Notify("~r~Get in a vehicle first!");
                }
            };
            vehMenu.AddItem(tuneItem);

            // Speed Boost / NOS
            var boostItem = new UIMenuCheckboxItem(Localization.Get("Vehicle", "Nitro", "Nitro Boost / NOS (NUMPAD 0)"), _speedBoost, Localization.Get("Vehicle", "NitroDesc", "Hold NUMPAD 0 to activate nitro"));
            boostItem.CheckboxEvent += (sender, state) => { _speedBoost = state;
 ConfigManager.SetBool("Vehicle", "SpeedBoost", _speedBoost); };
            vehMenu.AddItem(boostItem);

            // Super Torque
            var torqueItem = new UIMenuCheckboxItem(Localization.Get("Vehicle", "SuperEngine", "Super Engine (3x Torque)"), _superTorque, Localization.Get("Vehicle", "SuperEngineDesc", "Multiplies engine torque"));
            torqueItem.CheckboxEvent += (sender, state) => { _superTorque = state;
 ConfigManager.SetBool("Vehicle", "SuperTorque", _superTorque); };
            vehMenu.AddItem(torqueItem);

            // Vehicle Jump (Ruiner 2000 style)
            var jumpItem = new UIMenuCheckboxItem(Localization.Get("Vehicle", "VehicleJump", "Vehicle Jump (Space)"), _vehicleJump, Localization.Get("Vehicle", "VehicleJumpDesc", "Press SPACE to jump"));
            jumpItem.CheckboxEvent += (sender, state) => { _vehicleJump = state;
 ConfigManager.SetBool("Vehicle", "VehicleJump", _vehicleJump); };
            vehMenu.AddItem(jumpItem);

            // Horn Jump
            var hornItem = new UIMenuCheckboxItem(Localization.Get("Vehicle", "HornJump", "Horn Jump"), _hornJump, Localization.Get("Vehicle", "HornJumpDesc", "Honk to perform a jump"));
            hornItem.CheckboxEvent += (sender, state) => { _hornJump = state;
 ConfigManager.SetBool("Vehicle", "HornJump", _hornJump); };
            vehMenu.AddItem(hornItem);

            // Auto-Flip
            var autoFlipItem = new UIMenuCheckboxItem(Localization.Get("Vehicle", "AutoFlip", "Auto-Flip (Anti-Rollover)"), _autoFlip, Localization.Get("Vehicle", "AutoFlipDesc", "Automatically rights the vehicle"));
            autoFlipItem.CheckboxEvent += (sender, state) => { _autoFlip = state;
 ConfigManager.SetBool("Vehicle", "AutoFlip", _autoFlip); };
            vehMenu.AddItem(autoFlipItem);

            // Drift Mode
            var driftItem = new UIMenuCheckboxItem(Localization.Get("Vehicle", "DriftMode", "Drift Mode"), _driftMode, Localization.Get("Vehicle", "DriftModeDesc", "Reduces rear grip for drifting"));
            driftItem.CheckboxEvent += (sender, state) =>
            {
                _driftMode = state;
                ConfigManager.SetBool("Vehicle", "DriftMode", _driftMode);
                if (!_driftMode) RestoreDriftMode();
                else
                {
                    Ped currentPlayer;
                    Vehicle currentVehicle;
                    if (PlayerStateService.TryGetCurrentVehicle(out currentPlayer, out currentVehicle))
                        ApplyDriftMode(currentVehicle);
                }
            };
            vehMenu.AddItem(driftItem);

            // Spawn Instant Stunt Ramp
            var rampItem = new UIMenuItem(Localization.Get("Vehicle", "CreateRamp", "Create Stunt Ramp Ahead"), Localization.Get("Vehicle", "CreateRampDesc", "Spawns a jump ramp ahead"));
            rampItem.Activated += (sender, selected) => { BeginRampSpawn(); };
            vehMenu.AddItem(rampItem);

            var clearRamps = new UIMenuItem(Localization.Get("Vehicle", "RemoveRamps", "Remove Created Ramps"), Localization.Get("Vehicle", "RemoveRampsDesc", "Removes all created ramps"));
            clearRamps.Activated += (sender, selected) =>
            {
                if (_pendingRampSpawnRequestId != 0)
                {
                    ModelStreamingService.Cancel(_pendingRampSpawnRequestId);
                    _pendingRampSpawnRequestId = 0;
                    _pendingRampSpawnPlayerHandle = 0;
                    _pendingRampSpawnVehicleHandle = 0;
                }
                int count = 0;
                foreach (var r in _spawnedRamps)
                {
                    if (r != null && r.Exists()) { r.Delete(); count++; }
                }
                _spawnedRamps.Clear();
                ConfigManager.Notify("~y~" + count + " ramp(s) removed.");
            };
            vehMenu.AddItem(clearRamps);

            // -------------------------------------------------------------
            // AUTOPILOT SUBMENU
            // -------------------------------------------------------------
            var autoMenu = menuPool.AddSubMenu(vehMenu, Localization.Get("Vehicle", "AutopilotMenu", "Smart Autopilot (Waypoint)"));

            var autoToggle = new UIMenuItem(Localization.Get("Vehicle", "StartAutopilot", "Start Autopilot"), Localization.Get("Vehicle", "StartAutopilotDesc", "Drives to the GPS waypoint"));
            autoToggle.Activated += (sender, selected) =>
            {
                StartAutopilot();
            };
            autoMenu.AddItem(autoToggle);

            var autoCancel = new UIMenuItem(Localization.Get("Vehicle", "CancelAutopilot", "Cancel Autopilot"), Localization.Get("Vehicle", "CancelAutopilotDesc", "Returns manual control"));
            autoCancel.Activated += (sender, selected) =>
            {
                CancelAutopilot(true, "~g~Autopilot cancelled manually.");
            };
            autoMenu.AddItem(autoCancel);

            var styleList = new List<object> { Localization.Get("Vehicle", "StyleSafe", "Safe"), Localization.Get("Vehicle", "StyleFast", "Fast"), Localization.Get("Vehicle", "StyleAggressive", "Aggressive") };
            var styleItem = new UIMenuListItem(Localization.Get("Vehicle", "DrivingStyle", "Style"), styleList, 0, Localization.Get("Vehicle", "DrivingStyleDesc", "Changes AI traffic behavior"));
            styleItem.OnListChanged += (sender, index) =>
            {
                if (index == 0)
                {
                    _autopilotStyle = 786603;          // Safe, obeys traffic lights, polite
                    _autopilotAggressiveness = 0.0f;
                }
                else if (index == 1)
                {
                    _autopilotStyle = 1074528293;      // Fast, weaves through traffic
                    _autopilotAggressiveness = 0.6f;
                }
                else
                {
                    _autopilotStyle = 1074528293;      // Fast pathfinding without the Reverse (1024) driving flag
                    _autopilotAggressiveness = 1.0f;
                }

                Ped p = Game.Player.Character;
                if (_autopilotActive && p != null && p.Exists())
                {
                    Function.Call(Hash.SET_DRIVER_AGGRESSIVENESS, p.Handle, _autopilotAggressiveness);
                    Function.Call(Hash.SET_DRIVE_TASK_DRIVING_STYLE, p.Handle, _autopilotStyle);
                }
                ConfigManager.Notify("~b~Autopilot Style: ~w~" + styleList[index]);
            };
            autoMenu.AddItem(styleItem);

            var rammerItem = new UIMenuCheckboxItem(Localization.Get("Vehicle", "RammingMode", "Ramming Mode (Push Traffic)"), _trafficRammer, Localization.Get("Vehicle", "RammingModeDesc", "Pushes vehicles blocking your way"));
            rammerItem.CheckboxEvent += (sender, state) => { _trafficRammer = state;
 ConfigManager.SetBool("Vehicle", "TrafficRammer", _trafficRammer); };
            autoMenu.AddItem(rammerItem);

            var speedList = new List<object> { Localization.Get("Vehicle", "Cruise60", "60 KM/H (Cruise)"), Localization.Get("Vehicle", "Cruise90", "90 KM/H (Default)"), Localization.Get("Vehicle", "Cruise130", "130 KM/H (Fast)"), Localization.Get("Vehicle", "Cruise180", "180 KM/H (Maximum)") };
            var speedVals = new[] { 17.0f, 25.0f, 36.0f, 50.0f };
            var speedItem = new UIMenuListItem(Localization.Get("Vehicle", "CruiseSpeed", "Cruise"), speedList, 1, Localization.Get("Vehicle", "CruiseSpeedDesc", "Sets the AI target speed"));
            speedItem.OnListChanged += (sender, index) =>
            {
                _autopilotSpeed = speedVals[index];
                ConfigManager.Notify("~b~Autopilot Speed: ~w~" + speedList[index]);
            };
            autoMenu.AddItem(speedItem);

            // Speedometer Toggle
            var speedoItem = new UIMenuCheckboxItem(Localization.Get("Vehicle", "Speedometer", "Digital Speedometer"), _speedometer, Localization.Get("Vehicle", "SpeedometerDesc", "Displays speed and gear on screen"));
            speedoItem.CheckboxEvent += (sender, state) => { _speedometer = state;
 ConfigManager.SetBool("Vehicle", "Speedometer", _speedometer); };
            vehMenu.AddItem(speedoItem);

            // Speedometer Unit Selector (KM/H vs MPH)
            var unitList = new List<object> { "KM/H", "MPH" };
            int initialUnitIdx = string.Equals(ConfigManager.SpeedUnit, "MPH", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            var speedUnitItem = new UIMenuListItem(Localization.Get("Vehicle", "SpeedUnit", "Speedometer Unit"), unitList, initialUnitIdx, Localization.Get("Vehicle", "SpeedUnitDesc", "Switch between KM/H and MPH"));
            speedUnitItem.OnListChanged += (sender, index) =>
            {
                ConfigManager.SpeedUnit = (index == 1) ? "MPH" : "KM/H";
                ConfigManager.Save();
                ConfigManager.Notify(string.Format(Localization.Get("Vehicle", "SpeedUnitChanged", "~b~Speedometer unit: ~w~{0}"), ConfigManager.SpeedUnit));
            };
            vehMenu.AddItem(speedUnitItem);
            vehMenu.OnMenuOpen += (sender) =>
            {
                autoRepItem.Checked = _autoRepair;
                godItem.Checked = _vehicleGodMode;
                seatItem.Checked = _seatbelt;
                boostItem.Checked = _speedBoost;
                torqueItem.Checked = _superTorque;
                jumpItem.Checked = _vehicleJump;
                hornItem.Checked = _hornJump;
                autoFlipItem.Checked = _autoFlip;
                driftItem.Checked = _driftMode;
                speedoItem.Checked = _speedometer;
                speedUnitItem.Index = string.Equals(ConfigManager.SpeedUnit, "MPH", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            };
            autoMenu.OnMenuOpen += (sender) =>
            {
                rammerItem.Checked = _trafficRammer;
            };

            // Flip Vehicle
            var flipItem = new UIMenuItem(Localization.Get("Vehicle", "FlipVehicle", "Manually Flip Vehicle"), Localization.Get("Vehicle", "FlipVehicleDesc", "Rights the vehicle"));
            flipItem.Activated += (sender, selected) =>
            {
                Ped player = Game.Player.Character;
                if (player != null && player.Exists() && player.IsInVehicle())
                {
                    Vehicle v = player.CurrentVehicle;
                    v.Rotation = new Vector3(0.0f, 0.0f, v.Rotation.Z);
                    v.PlaceOnGround();
                    ConfigManager.Notify("~b~Vehicle flipped upright!");
                }
            };
            vehMenu.AddItem(flipItem);

            // Open/Close Doors
            var openDoors = new UIMenuItem(Localization.Get("Vehicle", "OpenAllDoors", "Open All Doors"), Localization.Get("Vehicle", "OpenAllDoorsDesc", "Opens all doors, hood, and trunk"));
            openDoors.Activated += (sender, selected) =>
            {
                Ped player = Game.Player.Character;
                if (player != null && player.Exists() && player.IsInVehicle())
                {
                    Vehicle v = player.CurrentVehicle;
                    for (int i = 0; i < 7; i++) v.OpenDoor((VehicleDoor)i, false, false);
                }
            };
            vehMenu.AddItem(openDoors);

            var closeDoors = new UIMenuItem(Localization.Get("Vehicle", "CloseAllDoors", "Close All Doors"), Localization.Get("Vehicle", "CloseAllDoorsDesc", "Closes all doors"));
            closeDoors.Activated += (sender, selected) =>
            {
                Ped player = Game.Player.Character;
                if (player != null && player.Exists() && player.IsInVehicle())
                {
                    Vehicle v = player.CurrentVehicle;
                    for (int i = 0; i < 7; i++) v.CloseDoor((VehicleDoor)i, false);
                }
            };
            vehMenu.AddItem(closeDoors);

            // Delete Vehicle
            var delItem = new UIMenuItem(Localization.Get("Vehicle", "DeleteVehicle", "Delete Current Vehicle"), Localization.Get("Vehicle", "DeleteVehicleDesc", "Deletes the vehicle"));
            delItem.Activated += (sender, selected) => { BeginDeleteCurrentVehicle(); };
            vehMenu.AddItem(delItem);

            // -------------------------------------------------------------
            // SPAWNER MENU
            // -------------------------------------------------------------
            var spawnerMenu = menuPool.AddSubMenu(vehMenu, Localization.Get("Vehicle", "SpawnVehicle", "Spawn Vehicle"));

            _quickSpawnItem = new UIMenuItem(
                Localization.Get("Vehicle", "QuickSpawnLastVehicle", "Quick Spawn Last Vehicle"),
                Localization.Get("Vehicle", "QuickSpawnLastVehicleDesc", "Immediately spawn the last vehicle created from the vehicle spawner."));
            _quickSpawnItem.Enabled = !string.IsNullOrWhiteSpace(_lastSpawnedVehicleModel);
            _quickSpawnItem.Activated += (sender, selected) =>
            {
                if (!string.IsNullOrWhiteSpace(_lastSpawnedVehicleModel))
                    SpawnVehicle(_lastSpawnedVehicleModel);
            };
            spawnerMenu.AddItem(_quickSpawnItem);

            var origCatsMenu = menuPool.AddSubMenu(spawnerMenu, Localization.Get("Vehicle", "SpawnCategories", "Original GTA V Categories"));
            origCatsMenu.OnIndexChange += (sender, newIndex) => { _lastCategorySelection = newIndex; };
            origCatsMenu.OnMenuOpen += (sender) =>
            {
                if (origCatsMenu.MenuItems.Count > 0)
                    origCatsMenu.CurrentSelection = Math.Max(0, Math.Min(_lastCategorySelection, origCatsMenu.MenuItems.Count - 1));
            };
            origCatsMenu.OnMenuClose += (sender) => { _lastCategorySelection = origCatsMenu.CurrentSelection; };

            AddCategoryMenu(origCatsMenu, menuPool, Localization.Get("Vehicle", "CategorySuper", "Super"), new[]
            {
                "adder", "autarch", "banshee2", "bullet", "cheetah", "cyclone", "deveste", "entity2", "entityxf",
                "emerus", "fmj", "furia", "gp1", "infernus", "italigtb", "italigtb2", "krieger", "le7b", "nero",
                "nero2", "osiris", "penetrator", "pfister811", "prototipo", "reaper", "sc1", "sheava", "sultanrs",
                "t20", "taipan", "tempesta", "tezeract", "thrax", "tigon", "turismor", "tyrant", "tyrus",
                "vacca", "vagner", "visione", "voltic", "xa21", "zentorno", "zorrusso"
            });

            AddCategoryMenu(origCatsMenu, menuPool, Localization.Get("Vehicle", "CategorySports", "Sports Cars"), new[]
            {
                "alpha", "banshee", "bestiagts", "blista2", "buffalo", "buffalo2", "buffalo3", "carbonizzare", "comet2",
                "comet3", "comet4", "comet5", "coquette", "coquette4", "drafter", "elegy", "elegy2", "feltzer2", "flashgt",
                "furoregt", "fusilade", "futo", "gb200", "hotring", "infernus2", "issi7", "italigto", "jester", "jester2",
                "jugular", "khamelion", "komoda", "kuruma", "locust", "lynx", "massacro", "massacro2", "neo", "neon",
                "ninef", "ninef2", "omnis", "paragon", "pariah", "penumbra", "raiden", "rapidgt", "raptor", "revolter",
                "ruston", "schafter2", "schafter3", "schafter4", "schlagen", "schwarzer", "sentinel3", "seven70", "specter",
                "streiter", "sugoi", "sultan", "surano", "tropos", "verlierer2"
            });

            AddCategoryMenu(origCatsMenu, menuPool, Localization.Get("Vehicle", "CategoryClassics", "Sports Classics"), new[]
            {
                "casco", "cheetah2", "coquette2", "deluxo", "dynasty", "gt500", "jb700", "jb7002", "mamba", "manana", "manana2", "michelli", "monroe", "nebula", "peyote", "peyote2",
                "pigalle", "retinue", "retinue2", "savestra", "stinger", "stingergt", "stromberg", "swinger", "torero",
                "turismo2", "viseris", "ztype", "zion3"
            });

            AddCategoryMenu(origCatsMenu, menuPool, Localization.Get("Vehicle", "CategoryMuscle", "Muscle Cars"), new[]
            {
                "blade", "buccaneer", "buccaneer2", "chino", "chino2", "clique", "coquette3", "deviant", "dominator",
                "dominator2", "dominator3", "dukes", "dukes2", "ellie", "faction", "faction2", "faction3", "gauntlet",
                "gauntlet2", "gauntlet3", "gauntlet4", "hermes", "hotknife", "hustler", "impaler", "imperator", "imperator2",
                "imperator3", "lurcher", "moonbeam", "moonbeam2", "nightshade", "phoenix", "picador", "ratloader", "ratloader2",
                "ruiner", "ruiner2", "sabregt", "sabregt2", "slamvan", "slamvan2", "slamvan3", "stalion", "tampa", "tampa3",
                "tulip", "vamos", "vigilante", "virgo", "virgo2", "virgo3", "voodoo", "voodoo2", "yosemite", "yosemite2"
            });

            AddCategoryMenu(origCatsMenu, menuPool, Localization.Get("Vehicle", "CategorySedans", "Sedans, Coupes & SUVs"), new[]
            {
                "asea", "asterope", "cog55", "cognoscenti", "emperor", "fugitive", "glendale", "ingot", "intruder",
                "premier", "primo", "primo2", "regina", "romero", "stanier", "stratum", "surge", "tailgater",
                "warrener", "washington", "exemplar", "f620", "felon", "felon2", "jackal", "oracle", "oracle2", "sentinel",
                "sentinel2", "windsor", "windsor2", "zion", "zion2", "baller", "baller2", "baller3", "baller4", "baller5",
                "baller6", "bjxl", "cavalcade", "cavalcade2", "contender", "dubsta", "dubsta2", "dubsta3", "fq2", "granger",
                "gresley", "habanero", "huntley", "landstalker", "landstalker2", "mesa", "mesa2", "mesa3", "novak", "patriot",
                "patriot2", "radi", "rebla", "rocoto", "seminole", "serrano", "toros", "xls"
            });

            AddCategoryMenu(origCatsMenu, menuPool, Localization.Get("Vehicle", "CategoryMotorcycles", "Motorcycles & Quad Bikes"), new[]
            {
                "akuma", "avarus", "bagger", "bati", "bati2", "bf400", "carbonrs", "chimera", "cliffhanger", "daemon",
                "daemon2", "defiler", "deathbike", "deathbike2", "deathbike3", "diablous", "diablous2", "double", "enduro",
                "esskey", "faggio", "faggio2", "faggio3", "fcr", "fcr2", "gargoyle", "hakuchou", "hakuchou2", "hexer",
                "innovation", "lectro", "manchez", "nemesis", "nightblade", "oppressor", "oppressor2", "pcj", "ratbike",
                "rrocket", "ruffian", "sanchez", "sanchez2", "sanctus", "shotaro", "sovereign", "stryder", "thrust", "vader",
                "vindicator", "vortex", "wolfsbane", "zombiea", "zombieb", "bmx", "cruiser", "fixter", "scorcher", "tribike",
                "tribike2", "tribike3"
            });

            AddCategoryMenu(origCatsMenu, menuPool, Localization.Get("Vehicle", "CategoryOffroad", "Off-Road"), new[]
            {
                "bfinjection", "bifta", "blazer", "blazer2", "blazer3", "blazer4", "blazer5", "bodhi2", "brawler", "bruiser",
                "bruiser2", "bruiser3", "caracara", "caracara2", "dloader", "dune", "dune2", "dune3", "dune4", "dune5",
                "everon", "freecrawler", "hellion", "insurgent", "insurgent2", "insurgent3", "kamacho", "kalahari", "marshall",
                "menacer", "monster", "nightshark", "outlaw", "rancherxl", "rebel", "rebel2", "riata", "sandking", "sandking2",
                "technical", "technical2", "technical3", "trophytruck", "trophytruck2", "vagrant", "wastelander", "zhaba"
            });

            AddCategoryMenu(origCatsMenu, menuPool, Localization.Get("Vehicle", "CategoryAircraft", "Helicopters & Planes"), new[]
            {
                "akula", "annihilator", "buzzard", "buzzard2", "cargobob", "cargobob2", "cargobob3", "cargobob4", "frogger",
                "frogger2", "havok", "hunter", "maverick", "savage", "seasparrow", "skylift", "supervolito", "supervolito2",
                "swift", "swift2", "valkyrie", "valkyrie2", "volatus", "alphaz1", "avenger", "avenger2", "besra", "blimp",
                "blimp2", "blimp3", "bombushka", "cargoplane", "cuban800", "dodo", "duster", "howard", "hydra", "jet",
                "lazer", "luxor", "luxor2", "mammatus", "microlight", "miljet", "mogul", "molotok", "nimbus", "nokota",
                "pyro", "rogue", "seabreeze", "shamal", "starling", "strikeforce", "titan", "tula", "velum", "velum2",
                "vestra", "volatol"
            });

            AddCategoryMenu(origCatsMenu, menuPool, Localization.Get("Vehicle", "CategorySpecial", "Boats, Military & Emergency"), new[]
            {
                "dinghy", "dinghy2", "dinghy3", "dinghy4", "jetmax", "marquis", "seashark", "seashark2", "seashark3",
                "speeder", "speeder2", "squalo", "submersible", "submersible2", "suntrap", "toro", "toro2", "tropic",
                "tropic2", "tug", "apc", "barracks", "barracks2", "barracks3", "chernobog", "crusader", "halftrack",
                "khanjali", "minitank", "rhino", "scarab", "scarab2", "scarab3", "thruster", "trailersmall2", "vetir",
                "ambulance", "fbi", "fbi2", "firetruk", "pbus", "police", "police2", "police3", "police4", "policeb",
                "policet", "pranger", "predator", "riot", "riot2", "sheriff", "sheriff2"
            });

            AddCategoryMenu(origCatsMenu, menuPool, Localization.Get("Vehicle", "CategoryAdditional", "Additional Vehicles (Build 2245)"), VehicleDatabase.AdditionalModels);

            // Manual model entry follows all built-in GTA V categories.
            var modelInputItem = new UIMenuItem(
                Localization.Get("Vehicle", "SpawnModelInput", "Enter Vehicle Model"),
                Localization.Get("Vehicle", "SpawnModelInputDesc", "Enter a GTA V or add-on model name"));
            modelInputItem.Activated += (sender, selected) =>
            {
                string input = Game.GetUserInput(30);
                if (!string.IsNullOrWhiteSpace(input)) SpawnVehicle(input.Trim());
            };
            spawnerMenu.AddItem(modelInputItem);
        }

        private void StartAutopilot()
        {
            Ped player = Game.Player.Character;
            if (player == null || !player.Exists() || !player.IsInVehicle())
            {
                ConfigManager.Notify("~r~You must be in a vehicle to activate autopilot!");
                return;
            }

            if (!Game.IsWaypointActive)
            {
                ConfigManager.Notify("~r~Set a destination waypoint on the map first!");
                return;
            }

            Vehicle v = player.CurrentVehicle;
            if (v == null || !v.Exists()) return;

            Vector3 wp = World.GetWaypointPosition();
            using (OutputArgument groundZ = new OutputArgument())
            {
                if (Function.Call<bool>(Hash.GET_GROUND_Z_FOR_3D_COORD, wp.X, wp.Y, 500.0f, groundZ, false))
                {
                    wp.Z = groundZ.GetResult<float>();
                }
                else
                {
                    wp.Z = player.Position.Z;
                }
            }

            _autopilotDestination = wp;
            _autopilotStartTime = Game.GameTime;
            _brakeHoldCounter = 0;
            _stuckSinceTime = 0;
            _lastStuckTrafficCheckTime = 0;
            _lastAutopilotReissueTime = 0;
            _autopilotDriver = player;
            _autopilotDriverHandle = player.Handle;
            _autopilotActive = true;

            // Configure AI driver capability
            Function.Call(Hash.SET_DRIVER_ABILITY, player.Handle, 1.0f);
            Function.Call(Hash.SET_DRIVER_AGGRESSIVENESS, player.Handle, _autopilotAggressiveness);
            Function.Call(Hash.SET_PED_KEEP_TASK, player.Handle, true);

            // Execute long range navigation native
            Function.Call(Hash.TASK_VEHICLE_DRIVE_TO_COORD_LONGRANGE,
                player.Handle,
                v.Handle,
                wp.X, wp.Y, wp.Z,
                _autopilotSpeed,
                _autopilotStyle,
                20.0f
            );

            // Close all trainer menus so controls don't clash
            if (_pool != null)
            {
                _pool.CloseAllMenus();
            }

            int dist = (int)World.GetDistance(v.Position, wp);
            ConfigManager.Notify("~g~Autopilot activated!\n~w~Destination: ~y~" + dist + "m\n~w~Hold ~r~BRAKE (S) ~w~or honk to cancel.");
        }

        private void CancelAutopilot(bool clearTask, string notifyMsg = null)
        {
            if (!_autopilotActive) return;
            _autopilotActive = false;
            _brakeHoldCounter = 0;
            _stuckSinceTime = 0;
            _lastStuckTrafficCheckTime = 0;
            _lastAutopilotReissueTime = 0;

            Ped driver = _autopilotDriver;
            if (driver != null && driver.Exists() && driver.Handle == _autopilotDriverHandle)
            {
                if (clearTask)
                {
                    driver.Task.ClearAll();
                    if (driver.IsInVehicle()) driver.CurrentVehicle.HandbrakeOn = false;
                }
                Function.Call(Hash.SET_PED_KEEP_TASK, driver.Handle, false);
                Function.Call(Hash.SET_DRIVER_ABILITY, driver.Handle, 0.5f);
            }
            _autopilotDriver = null;
            _autopilotDriverHandle = 0;

            if (!string.IsNullOrEmpty(notifyMsg))
            {
                ConfigManager.Notify(notifyMsg);
            }
        }

        private void AddCategoryMenu(UIMenu parent, MenuPool pool, string title, string[] models)
        {
            var catMenu = pool.AddSubMenu(parent, title);
            string selectionKey = models != null && models.Length > 0 ? models[0] : title;
            catMenu.OnIndexChange += (sender, newIndex) => { _categorySelectionByName[selectionKey] = newIndex; };
            catMenu.OnMenuOpen += (sender) =>
            {
                int rememberedIndex;
                if (_categorySelectionByName.TryGetValue(selectionKey, out rememberedIndex) && catMenu.MenuItems.Count > 0)
                    catMenu.CurrentSelection = Math.Max(0, Math.Min(rememberedIndex, catMenu.MenuItems.Count - 1));
            };
            catMenu.OnMenuClose += (sender) => { _categorySelectionByName[selectionKey] = catMenu.CurrentSelection; };

            foreach (var modelName in models)
            {
                string m = modelName;
                var item = new UIMenuItem(m.ToUpper(), Localization.Get("Vehicle", "SpawnModel", "Spawn ") + m);
                item.Activated += (sender, selected) => { SpawnVehicle(m); };
                catMenu.AddItem(item);
            }
        }

        private static bool IsKnownDriftVehicle(int modelHash)
        {
            if (_knownDriftVehicleModelHashes == null)
            {
                HashSet<int> hashes = new HashSet<int>();
                for (int i = 0; i < KnownDriftVehicleModels.Length; i++)
                {
                    int hash = Function.Call<int>(Hash.GET_HASH_KEY, KnownDriftVehicleModels[i]);
                    if (hash != 0) hashes.Add(hash);
                }
                _knownDriftVehicleModelHashes = hashes;
            }
            return modelHash != 0 && _knownDriftVehicleModelHashes.Contains(modelHash);
        }

        private void ApplyMaximumVehicleTuning(Vehicle vehicle)
        {
            if (vehicle == null || !vehicle.Exists()) return;

            vehicle.InstallModKit();

            // GTA vehicle classes: 4=muscle, 5=sports classics, 6=sports,
            // 7=super, 9=off-road. Wheel type indices follow GTA's native enum.
            int vehicleClass = Function.Call<int>(Hash.GET_VEHICLE_CLASS, vehicle.Handle);
            int wheelType = 0; // Sport is the safe general-purpose default.
            if (IsKnownDriftVehicle(vehicle.Model.Hash)) wheelType = 5; // Tuner / drift style
            else if (vehicleClass == 9) wheelType = 4;     // Off-road
            else if (vehicleClass == 2) wheelType = 3;     // SUV
            else if (vehicleClass == 4) wheelType = 1;     // Muscle
            else if (vehicleClass == 5 || vehicleClass == 7) wheelType = 7; // High End
            else if (vehicleClass == 6) wheelType = 0;     // Sport
            else if (vehicleClass == 8 || vehicleClass == 13) wheelType = 6; // Bike

            // Set wheel category before installing the best compatible rim.
            try { Function.Call((Hash)0x487EB21CC7295BA1, vehicle.Handle, wheelType); }
            catch (Exception ex) { DiagnosticsManager.LogException("Vehicle.MaxTuning.Wheels", ex); }

            foreach (VehicleMod mod in Enum.GetValues(typeof(VehicleMod)))
            {
                // VehicleMod.Horns is slot 14. Never read or write it: preserving
                // the player's current horn is a hard requirement of max tuning.
                if ((int)mod == 14) continue;
                try
                {
                    int count = vehicle.GetModCount(mod);
                    if (count > 0) vehicle.SetMod(mod, count - 1, false);
                }
                catch { }
            }

            foreach (VehicleToggleMod toggle in Enum.GetValues(typeof(VehicleToggleMod)))
            {
                try { vehicle.ToggleMod(toggle, true); } catch { }
            }

            // Visual max-tuning defaults: full blackout tint, yellow plate with black lettering,
            // and all four neon positions enabled in white.
            try { vehicle.WindowTint = VehicleWindowTint.PureBlack; }
            catch (Exception ex) { DiagnosticsManager.LogException("Vehicle.MaxTuning.WindowTint", ex); }
            try { vehicle.NumberPlateType = (NumberPlateType)1; }
            catch (Exception ex) { DiagnosticsManager.LogException("Vehicle.MaxTuning.Plate", ex); }
            try
            {
                vehicle.SetNeonLightsOn(VehicleNeonLight.Left, true);
                vehicle.SetNeonLightsOn(VehicleNeonLight.Right, true);
                vehicle.SetNeonLightsOn(VehicleNeonLight.Front, true);
                vehicle.SetNeonLightsOn(VehicleNeonLight.Back, true);
                vehicle.NeonLightsColor = Color.White;
            }
            catch (Exception ex) { DiagnosticsManager.LogException("Vehicle.MaxTuning.Neons", ex); }
        }

        private bool TryFindVehicleSpawnPosition(Ped player, out Vector3 spawnPosition)
        {
            spawnPosition = Vector3.Zero;
            if (player == null || !player.Exists()) return false;

            // Probe progressively farther positions. The player may already be
            // inside a previously spawned car, so the first point is deliberately
            // beyond normal vehicle length. Reject any point with a nearby vehicle.
            float[] forwardOffsets = new float[] { 12.0f, 22.0f, 32.0f, 42.0f };
            for (int i = 0; i < forwardOffsets.Length; i++)
            {
                Vector3 candidate = player.Position + player.ForwardVector * forwardOffsets[i];
                Vehicle[] nearby = World.GetNearbyVehicles(candidate, 10.0f);
                bool blocked = false;
                if (nearby != null)
                {
                    for (int j = 0; j < nearby.Length; j++)
                    {
                        Vehicle other = nearby[j];
                        if (other == null || !other.Exists()) continue;
                        if (World.GetDistance(candidate, other.Position) < 10.0f)
                        {
                            blocked = true;
                            break;
                        }
                    }
                }

                if (!blocked)
                {
                    spawnPosition = candidate;
                    return true;
                }
            }

            return false;
        }

        private void SpawnVehicle(string modelName)
        {
            if (string.IsNullOrWhiteSpace(modelName))
            {
                ConfigManager.Notify("~r~Vehicle not found: empty model name.");
                return;
            }

            Ped player;
            if (!PlayerStateService.TryGetCharacter(out player))
            {
                ConfigManager.Notify("~r~Vehicle spawn unavailable: player not found.");
                return;
            }

            if (_pendingVehicleSpawnRequestId != 0 || _pendingSpawnEntryVehicleHandle != 0)
            {
                ConfigManager.Notify(Localization.Get("Vehicle", "ModelLoading", "~y~A model is already loading or the previous vehicle is settling."));
                return;
            }

            string cleanModelName = modelName.Trim();
            int modelHash = Function.Call<int>(Hash.GET_HASH_KEY, cleanModelName);
            Model model = new Model(modelHash);

            // Validate before requesting a streamed asset.
            if (modelHash == 0 || !model.IsInCdImage || !model.IsValid ||
                !Function.Call<bool>(Hash.IS_MODEL_A_VEHICLE, modelHash))
            {
                ConfigManager.Notify("~r~This model is not a valid vehicle: " + cleanModelName);
                DiagnosticsManager.LogWarning("VehicleSpawner", "Rejected invalid or non-vehicle model " + cleanModelName + ".");
                return;
            }

            if (Function.Call<bool>((Hash)0xAB935175B22E822B, modelHash))
            {
                ConfigManager.Notify("~y~Train locomotives and carriages require a dedicated train spawner; this menu supports road vehicles.");
                DiagnosticsManager.LogWarning("VehicleSpawner", "Rejected train model from standard CreateVehicle path: " + cleanModelName + ".");
                return;
            }

            int playerHandle = player.Handle;
            DiagnosticsManager.LogInfo("VehicleSpawner", "Spawn requested: model=" + cleanModelName + ", hash=" + modelHash + ".");
            int requestId = 0;
            requestId = ModelStreamingService.Enqueue(model, 5000, delegate(bool loaded)
            {
                if (_pendingVehicleSpawnRequestId != requestId) return;
                _pendingVehicleSpawnRequestId = 0;
                _pendingVehicleSpawnPlayerHandle = 0;
                _pendingVehicleSpawnModelName = null;

                if (!loaded)
                {
                    ConfigManager.Notify("~r~Vehicle model could not be loaded: " + cleanModelName);
                    DiagnosticsManager.LogWarning("VehicleSpawner", "Model streaming timed out or failed: " + cleanModelName + ".");
                    return;
                }

                Ped activePlayer;
                if (!PlayerStateService.TryGetCharacter(out activePlayer) || activePlayer.Handle != playerHandle)
                {
                    ConfigManager.Notify(Localization.Get("Vehicle", "SpawnCancelled", "~y~Vehicle spawn cancelled because the active character changed."));
                    return;
                }

                CreateVehicleFromLoadedModel(model, cleanModelName, activePlayer);
            });

            if (requestId == 0) return;
            _pendingVehicleSpawnRequestId = requestId;
            _pendingVehicleSpawnPlayerHandle = playerHandle;
            _pendingVehicleSpawnModelName = cleanModelName;
            ConfigManager.Notify(Localization.Get("Vehicle", "ModelLoading", "~b~Loading model..."));
        }

        private void CreateVehicleFromLoadedModel(Model model, string modelName, Ped player)
        {
            Vehicle createdVehicle = null;
            try
            {
                if (player == null || !player.Exists() || !model.IsLoaded)
                {
                    ConfigManager.Notify("~r~Vehicle spawn cancelled: player or model is no longer available.");
                    return;
                }

                // Some valid vehicle models are trailers or special vehicles with
                // no driver seat. Spawn them normally, but never try to put the
                // protagonist into a nonexistent seat.
                int modelSeatCount = Function.Call<int>((Hash)0x2AD93716F184EDA4, model.Hash);
                if (modelSeatCount < 0) modelSeatCount = 0;

                Vector3 spawnPosition;
                if (!TryFindVehicleSpawnPosition(player, out spawnPosition))
                {
                    ConfigManager.Notify("~y~No clear space nearby. Move to an open area and try again.");
                    DiagnosticsManager.LogWarning("VehicleSpawner", "No collision-free spawn position was found.");
                    return;
                }

                createdVehicle = World.CreateVehicle(model, spawnPosition, player.Heading);
                if (createdVehicle == null || !createdVehicle.Exists())
                {
                    createdVehicle = null;
                    ConfigManager.Notify("~r~Vehicle could not be created: " + modelName);
                    DiagnosticsManager.LogWarning("VehicleSpawner", "CreateVehicle returned no valid entity for " + modelName + ".");
                    return;
                }

                Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, createdVehicle.Handle, true, true);
                createdVehicle.IsPersistent = true;
                TrackSpawnedVehicle(createdVehicle);
                Function.Call(Hash.SET_VEHICLE_HAS_BEEN_OWNED_BY_PLAYER, createdVehicle.Handle, true);
                createdVehicle.NeedsToBeHotwired = false;

                if (!Function.Call<bool>(Hash.DECOR_IS_REGISTERED_AS_TYPE, "Player_Vehicle", 3))
                    Function.Call(Hash.DECOR_REGISTER, "Player_Vehicle", 3);
                Function.Call(Hash.DECOR_SET_INT, createdVehicle.Handle, "Player_Vehicle", Game.Player.Handle);

                // Request collision and let the new vehicle's suspension settle for
                // a short period before seating the protagonist. Entering immediately
                // after creation can transfer unsettled collision impulses into the
                // occupied vehicle and produce continuous vibration.
                Function.Call(Hash.REQUEST_COLLISION_AT_COORD,
                    spawnPosition.X, spawnPosition.Y, spawnPosition.Z);
                createdVehicle.PlaceOnGround();
                if (modelSeatCount > 0)
                {
                    _pendingSpawnEntryVehicleHandle = createdVehicle.Handle;
                    _pendingSpawnEntryPlayerHandle = player.Handle;
                    _pendingSpawnEntryModelHash = model.Hash;
                    _pendingSpawnEntryStartedTime = Game.GameTime;
                    _pendingSpawnEntryModelName = modelName;
                    DiagnosticsManager.LogDetail("VehicleSpawner",
                        "Vehicle created; delaying driver entry until collision settles. Handle: " +
                        createdVehicle.Handle + ".");
                    return;
                }

                ConfigManager.Notify("~y~This vehicle has no driver seat; it was spawned without entering it.");
                DiagnosticsManager.LogInfo("VehicleSpawner", "Spawned seatless vehicle without attempting driver entry: " + modelName + ".");
                CompleteSpawnedVehicle(createdVehicle, modelName);
            }
            catch (Exception ex)
            {
                DiagnosticsManager.LogException("VehicleSpawner", ex);
                try
                {
                    if (createdVehicle != null && createdVehicle.Exists() &&
                        (!player.IsInVehicle() || player.CurrentVehicle.Handle != createdVehicle.Handle))
                    {
                        int failedHandle = createdVehicle.Handle;
                        Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, failedHandle, true, true);
                        using (OutputArgument vehicleHandle = new OutputArgument(failedHandle))
                            Function.Call(Hash.DELETE_VEHICLE, vehicleHandle);
                    }
                }
                catch (Exception cleanupException)
                {
                    DiagnosticsManager.LogException("VehicleSpawner.Cleanup", cleanupException);
                }
                ConfigManager.Notify("~r~Vehicle spawn failed: " + modelName + " (" + ex.Message + ")");
            }
        }

        private void ProcessPendingVehicleSpawnEntry()
        {
            if (_pendingSpawnEntryVehicleHandle == 0) return;

            int now = Game.GameTime;
            if (now < _pendingSpawnEntryStartedTime)
                _pendingSpawnEntryStartedTime = now;
            if (now - _pendingSpawnEntryStartedTime < SpawnVehiclePhysicsSettleMilliseconds)
                return;

            int vehicleHandle = _pendingSpawnEntryVehicleHandle;
            int playerHandle = _pendingSpawnEntryPlayerHandle;
            int modelHash = _pendingSpawnEntryModelHash;
            string modelName = _pendingSpawnEntryModelName;
            _pendingSpawnEntryVehicleHandle = 0;
            _pendingSpawnEntryPlayerHandle = 0;
            _pendingSpawnEntryModelHash = 0;
            _pendingSpawnEntryStartedTime = 0;
            _pendingSpawnEntryModelName = null;

            Vehicle vehicle = new Vehicle(vehicleHandle);
            if (vehicle == null || !vehicle.Exists() ||
                Function.Call<int>(Hash.GET_ENTITY_MODEL, vehicleHandle) != modelHash)
            {
                DiagnosticsManager.LogWarning("VehicleSpawner",
                    "Delayed vehicle entry cancelled because the spawned vehicle no longer exists.");
                return;
            }

            Vector3 position = vehicle.Position;
            Function.Call(Hash.REQUEST_COLLISION_AT_COORD, position.X, position.Y, position.Z);
            vehicle.PlaceOnGround();

            Ped activePlayer;
            bool canEnter = PlayerStateService.TryGetCharacter(out activePlayer) &&
                activePlayer.Handle == playerHandle && !activePlayer.IsDead;
            if (canEnter)
            {
                try
                {
                    activePlayer.SetIntoVehicle(vehicle, VehicleSeat.Driver);
                    ActivateVehicleRadio(vehicle);
                }
                catch (Exception ex)
                {
                    DiagnosticsManager.LogException("VehicleSpawner.DelayedEntry", ex);
                    ConfigManager.Notify("~y~Vehicle spawned, but automatic driver entry failed.");
                }
            }
            else
            {
                ConfigManager.Notify("~y~Vehicle spawned, but driver entry was skipped because the active character changed.");
                DiagnosticsManager.LogWarning("VehicleSpawner",
                    "Spawned vehicle was retained without driver entry after the active character changed.");
            }

            CompleteSpawnedVehicle(vehicle, modelName);
        }

        private void CompleteSpawnedVehicle(Vehicle vehicle, string modelName)
        {
            if (vehicle != null && vehicle.Exists() && _vehicleGodMode)
            {
                try { ApplyVehicleGodMode(vehicle, true); }
                catch (Exception ex) { DiagnosticsManager.LogException("VehicleSpawner.GodMode", ex); }
            }

            _lastSpawnedVehicleModel = modelName;
            if (_quickSpawnItem != null) _quickSpawnItem.Enabled = true;
            int handle = vehicle != null && vehicle.Exists() ? vehicle.Handle : 0;
            DiagnosticsManager.LogInfo("VehicleSpawner",
                "Spawn completed: model=" + modelName + ", handle=" + handle + ".");
            ConfigManager.Notify("~g~Vehicle " + modelName.ToUpper() + " created!");
        }

        private void CleanupTrackedRamps(int now)
        {
            if (now < _lastRampCleanupTime) _lastRampCleanupTime = 0;
            if (now - _lastRampCleanupTime < 1000) return;
            _lastRampCleanupTime = now;

            for (int i = _spawnedRamps.Count - 1; i >= 0; i--)
            {
                Prop ramp = _spawnedRamps[i];
                if (ramp == null || !ramp.Exists())
                    _spawnedRamps.RemoveAt(i);
            }
        }

        private void BeginRampSpawn()
        {
            Ped player;
            Vehicle vehicle;
            if (!PlayerStateService.TryGetCurrentVehicle(out player, out vehicle))
            {
                ConfigManager.Notify("~r~You must be in a valid vehicle!");
                return;
            }

            if (Function.Call<bool>(Hash.GET_MISSION_FLAG))
            {
                ConfigManager.Notify(Localization.Get("Vehicle", "RampMissionBlocked", "~y~Stunt ramps are disabled during missions."));
                return;
            }

            if (_pendingRampSpawnRequestId != 0)
            {
                ConfigManager.Notify(Localization.Get("Vehicle", "ModelLoading", "~y~A model is already loading."));
                return;
            }

            Model rampModel = new Model("prop_mp_ramp_01");
            if (!rampModel.IsInCdImage || !rampModel.IsValid)
            {
                ConfigManager.Notify("~r~The ramp model is unavailable.");
                return;
            }

            int playerHandle = player.Handle;
            int vehicleHandle = vehicle.Handle;
            int vehicleModelHash = vehicle.Model.Hash;
            int requestId = 0;

            requestId = ModelStreamingService.Enqueue(rampModel, 4000, delegate(bool loaded)
            {
                if (_pendingRampSpawnRequestId != requestId) return;
                _pendingRampSpawnRequestId = 0;
                _pendingRampSpawnPlayerHandle = 0;
                _pendingRampSpawnVehicleHandle = 0;

                if (!loaded)
                {
                    ConfigManager.Notify(Localization.Get("Vehicle", "RampLoadFailed", "~r~Ramp model could not be loaded."));
                    return;
                }

                Ped activePlayer;
                Vehicle activeVehicle;
                if (!PlayerStateService.TryGetCurrentVehicle(out activePlayer, out activeVehicle) ||
                    activePlayer.Handle != playerHandle ||
                    activeVehicle.Handle != vehicleHandle ||
                    activeVehicle.Model.Hash != vehicleModelHash)
                {
                    ConfigManager.Notify(Localization.Get("Vehicle", "RampCancelled", "~y~Ramp creation cancelled because the current vehicle changed."));
                    return;
                }

                try
                {
                    Vector3 rampPosition = activeVehicle.Position + activeVehicle.ForwardVector * 16.0f;
                    Prop ramp = World.CreateProp(rampModel, rampPosition,
                        new Vector3(0, 0, activeVehicle.Heading), false, false);
                    if (ramp == null || !ramp.Exists())
                    {
                        ConfigManager.Notify("~r~Ramp could not be created.");
                        return;
                    }

                    Function.Call(Hash.PLACE_OBJECT_ON_GROUND_PROPERLY, ramp.Handle);
                    ramp.HasCollision = true;

                    while (_spawnedRamps.Count >= MaximumSpawnedRamps)
                    {
                        Prop oldest = _spawnedRamps[0];
                        _spawnedRamps.RemoveAt(0);
                        try { if (oldest != null && oldest.Exists()) oldest.Delete(); }
                        catch (Exception ex) { DiagnosticsManager.LogException("Vehicle.RampLimitCleanup", ex); }
                    }

                    _spawnedRamps.Add(ramp);
                    ConfigManager.Notify("~g~Jump ramp created! Accelerate!");
                }
                catch (Exception ex)
                {
                    DiagnosticsManager.LogException("Vehicle.RampSpawn", ex);
                    ConfigManager.Notify("~r~Ramp creation failed.");
                }
            });

            if (requestId == 0) return;
            _pendingRampSpawnRequestId = requestId;
            _pendingRampSpawnPlayerHandle = playerHandle;
            _pendingRampSpawnVehicleHandle = vehicleHandle;
            ConfigManager.Notify(Localization.Get("Vehicle", "ModelLoading", "~b~Loading model..."));
        }

        private void BeginDeleteCurrentVehicle()
        {
            Ped player;
            Vehicle vehicle;
            if (!PlayerStateService.TryGetCurrentVehicle(out player, out vehicle))
            {
                ConfigManager.Notify("~y~You must be inside a valid vehicle.");
                return;
            }

            if (_pendingDeleteVehicleHandle != 0)
            {
                ConfigManager.Notify(Localization.Get("Vehicle", "VehicleDeletePending", "~y~Vehicle exit/deletion is already pending."));
                return;
            }

            int handle = vehicle.Handle;
            int modelHash = vehicle.Model.Hash;
            bool trackedVehicle = IsTrackedVehicleInstanceValid(handle, vehicle);
            bool missionEntity = Function.Call<bool>((Hash)0x0A7B270912999B3C, handle);

            if (Function.Call<bool>(Hash.GET_MISSION_FLAG) ||
                _protectedSavedVehicles.Contains(handle) ||
                (missionEntity && !trackedVehicle))
            {
                ConfigManager.Notify(Localization.Get("Vehicle", "VehicleDeleteMissionBlocked", "~y~This vehicle is protected by a mission or saved-vehicle state."));
                return;
            }

            CancelAutopilot(true);
            _pendingDeleteVehicle = vehicle;
            _pendingDeleteVehicleHandle = handle;
            _pendingDeleteVehicleModelHash = modelHash;
            _pendingDeletePlayerHandle = player.Handle;
            _pendingDeleteStartedTime = Game.GameTime;

            // Ask GTA to perform a normal exit. Deletion happens only after the
            // player has actually left and every remaining seat is confirmed empty.
            Function.Call((Hash)0xD3DBCE61A490BE02, player.Handle, handle, 0);
            ConfigManager.Notify(Localization.Get("Vehicle", "VehicleDeleteExitFirst", "~b~Exit the vehicle; it will be deleted safely afterward."));
        }

        private void ProcessPendingCurrentVehicleDeletion(int now)
        {
            if (_pendingDeleteVehicleHandle == 0) return;

            if (now < _pendingDeleteStartedTime)
                _pendingDeleteStartedTime = now;

            if (now - _pendingDeleteStartedTime > 10000)
            {
                ClearPendingVehicleDeletion();
                ConfigManager.Notify(Localization.Get("Vehicle", "VehicleDeleteTimedOut", "~y~Vehicle was not deleted because the exit did not complete."));
                return;
            }

            Ped player;
            if (!PlayerStateService.TryGetCharacter(out player) || player.Handle != _pendingDeletePlayerHandle)
            {
                ClearPendingVehicleDeletion();
                return;
            }

            Vehicle vehicle = _pendingDeleteVehicle;
            int handle = _pendingDeleteVehicleHandle;
            if (vehicle == null || !vehicle.Exists() || vehicle.Handle != handle ||
                Function.Call<int>(Hash.GET_ENTITY_MODEL, handle) != _pendingDeleteVehicleModelHash)
            {
                ClearPendingVehicleDeletion();
                ConfigManager.Notify(Localization.Get("Vehicle", "VehicleDeleteFailed", "~r~Vehicle changed or disappeared before deletion."));
                return;
            }

            if (player.IsInVehicle() && player.CurrentVehicle.Handle == handle)
                return;

            int driverHandle = Function.Call<int>(Hash.GET_PED_IN_VEHICLE_SEAT, handle, -1);
            int passengerCount = Function.Call<int>(Hash.GET_VEHICLE_NUMBER_OF_PASSENGERS, handle);
            if (driverHandle != 0 || passengerCount > 0)
            {
                ClearPendingVehicleDeletion();
                ConfigManager.Notify(Localization.Get("Vehicle", "VehicleDeleteOccupied", "~y~Vehicle was kept because another occupant is still inside."));
                return;
            }

            bool trackedVehicle = IsTrackedVehicleInstanceValid(handle, vehicle);
            bool missionEntity = Function.Call<bool>((Hash)0x0A7B270912999B3C, handle);
            if (Function.Call<bool>(Hash.GET_MISSION_FLAG) ||
                _protectedSavedVehicles.Contains(handle) ||
                (missionEntity && !trackedVehicle))
            {
                ClearPendingVehicleDeletion();
                ConfigManager.Notify(Localization.Get("Vehicle", "VehicleDeleteMissionBlocked", "~y~This vehicle is protected by a mission or saved-vehicle state."));
                return;
            }

            try
            {
                Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, handle, true, true);
                using (OutputArgument vehicleHandle = new OutputArgument(handle))
                    Function.Call(Hash.DELETE_VEHICLE, vehicleHandle);

                bool stillExists = Function.Call<bool>(Hash.DOES_ENTITY_EXIST, handle);
                if (!stillExists && trackedVehicle)
                    ForgetTrackedVehicle(handle);

                ClearPendingVehicleDeletion();
                ConfigManager.Notify(!stillExists
                    ? Localization.Get("Vehicle", "VehicleDeleted", "~y~Vehicle deleted.")
                    : Localization.Get("Vehicle", "VehicleDeleteFailed", "~r~Vehicle could not be deleted safely."));
            }
            catch (Exception ex)
            {
                DiagnosticsManager.LogException("Vehicle.SafeDelete", ex);
                ClearPendingVehicleDeletion();
                ConfigManager.Notify(Localization.Get("Vehicle", "VehicleDeleteFailed", "~r~Vehicle could not be deleted safely."));
            }
        }

        private void ClearPendingVehicleDeletion()
        {
            _pendingDeleteVehicleHandle = 0;
            _pendingDeleteVehicleModelHash = 0;
            _pendingDeletePlayerHandle = 0;
            _pendingDeleteStartedTime = 0;
            _pendingDeleteVehicle = null;
        }

        private static string GetCurrentRadioStation()
        {
            string station = Function.Call<string>(Hash.GET_PLAYER_RADIO_STATION_NAME);
            if (string.IsNullOrWhiteSpace(station) || string.Equals(station, "OFF", StringComparison.OrdinalIgnoreCase))
                station = "RADIO_01_CLASS_ROCK";
            return station;
        }

        public static void ActivateVehicleRadio(Vehicle vehicle)
        {
            if (vehicle == null || !vehicle.Exists()) return;
            int handle = vehicle.Handle;
            string station = GetCurrentRadioStation();
            Function.Call(Hash.SET_VEHICLE_RADIO_ENABLED, handle, true);
            Function.Call(Hash.SET_VEH_RADIO_STATION, handle, station);
            Function.Call(Hash.SET_VEHICLE_RADIO_LOUD, handle, true);
            RadioControlService.SetPlayerVehicleState(true);

            // Retry briefly after the player enters; some streamed vehicles initialize audio late.
            _pendingRadioVehicleHandle = handle;
            _pendingRadioUntil = Game.GameTime + 3000;
            _lastRadioRetryTime = 0;
        }

        private void MaintainSpawnedVehicleRadio(Ped player, int now)
        {
            if (_pendingRadioVehicleHandle == 0) return;
            if (now > _pendingRadioUntil || player == null || !player.Exists() ||
                !player.IsInVehicle() || player.CurrentVehicle.Handle != _pendingRadioVehicleHandle)
            {
                _pendingRadioVehicleHandle = 0;
                return;
            }

            if (now - _lastRadioRetryTime < 500) return;
            _lastRadioRetryTime = now;
            // Do not retune on every retry: repeatedly changing stations can create audio pops.
            Function.Call(Hash.SET_VEHICLE_RADIO_ENABLED, _pendingRadioVehicleHandle, true);
            Function.Call(Hash.SET_VEHICLE_RADIO_LOUD, _pendingRadioVehicleHandle, true);
            
        }

        public static void TrackSpawnedVehicle(Vehicle vehicle, bool protectFromCleanup = false)
        {
            if (vehicle == null || !vehicle.Exists()) return;
            int handle = vehicle.Handle;
            int generation;
            _trackedVehicleGenerations.TryGetValue(handle, out generation);
            _trackedVehicleGenerations[handle] = generation == int.MaxValue ? 1 : generation + 1;
            // Invalidate any queued deletion request from the previous entity that used this handle.
            _pendingVehicleDeletion.Remove(handle);
            _trackedSpawnedVehicles[handle] = vehicle;
            _trackedSpawnedVehicleModelHashes[handle] = vehicle.Model.Hash;
            if (protectFromCleanup) _protectedSavedVehicles.Add(handle);
            else _protectedSavedVehicles.Remove(handle);
            _missionSpawnedVehicles.Remove(handle);
            if (Function.Call<bool>(Hash.GET_MISSION_FLAG))
                _missionSpawnedVehicles.Add(handle);
            _abandonedSince.Remove(handle);
        }

        private static bool IsTrackedVehicleInstanceValid(int handle, Vehicle vehicle)
        {
            if (vehicle == null || !vehicle.Exists() ||
                !Function.Call<bool>(Hash.DOES_ENTITY_EXIST, handle))
                return false;

            int expectedModelHash;
            if (!_trackedSpawnedVehicleModelHashes.TryGetValue(handle, out expectedModelHash))
                return false;

            int actualModelHash = Function.Call<int>(Hash.GET_ENTITY_MODEL, handle);
            int entityType = Function.Call<int>(Hash.GET_ENTITY_TYPE, handle);
            return entityType == 2 && actualModelHash == expectedModelHash &&
                vehicle.Model.Hash == expectedModelHash;
        }

        private void CleanupExplodedSpawnedVehicles(int now)
        {
            if (now < _lastExplodedVehicleCheckTime) _lastExplodedVehicleCheckTime = 0;
            if (now - _lastExplodedVehicleCheckTime < 1000) return;
            _lastExplodedVehicleCheckTime = now;
            _explodedVehicleRemovalBuffer.Clear();

            foreach (var entry in _trackedSpawnedVehicles)
            {
                int handle = entry.Key;
                Vehicle vehicle = entry.Value;
                if (!IsTrackedVehicleInstanceValid(handle, vehicle))
                {
                    _explodedVehicleRemovalBuffer.Add(handle);
                    continue;
                }

                // Water damage can destroy the engine before the player has had
                // time to recover the vehicle. Defer trainer cleanup for ten seconds
                // while the entity remains submerged.
                bool inWater = Function.Call<bool>((Hash)0xCFB0A0D8EDD145A3, handle);
                float submergedLevel = Function.Call<float>((Hash)0xE81AFC1BC4CC41CE, handle);
                if (!float.IsNaN(submergedLevel) && !float.IsInfinity(submergedLevel) &&
                    submergedLevel > 0.01f)
                    inWater = true;
                if (inWater)
                {
                    int submergedAt;
                    if (!_submergedSince.TryGetValue(handle, out submergedAt))
                    {
                        _submergedSince[handle] = now;
                        continue;
                    }
                    if (now < submergedAt) _submergedSince[handle] = now;
                    else if (now - submergedAt < 10000) continue;
                }
                else
                {
                    _submergedSince.Remove(handle);
                }

                // Only inspect entities explicitly registered as trainer-spawned.
                bool exploded = Function.Call<bool>(Hash.IS_ENTITY_DEAD, handle) ||
                    Function.Call<float>(Hash.GET_VEHICLE_ENGINE_HEALTH, handle) <= -4000.0f;
                if (!exploded) continue;

                try
                {
                    Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, handle, true, true);
                    using (OutputArgument vehicleHandle = new OutputArgument(handle))
                        Function.Call(Hash.DELETE_VEHICLE, vehicleHandle);
                }
                catch { }

                if (Function.Call<bool>(Hash.DOES_ENTITY_EXIST, handle))
                {
                    try { if (vehicle.Exists()) vehicle.Delete(); } catch { }
                }

                if (Function.Call<bool>(Hash.DOES_ENTITY_EXIST, handle))
                {
                    // Do not forget a trainer-owned vehicle when both deletion
                    // paths fail. Route it through the bounded retry queue.
                    QueueVehicleDeletion(handle);
                    DiagnosticsManager.LogWarning("Vehicle.Cleanup",
                        "Exploded spawned vehicle could not be deleted immediately; bounded retry queued. Handle: " + handle + ".");
                }
                else
                {
                    _explodedVehicleRemovalBuffer.Add(handle);
                }
            }

            for (int i = 0; i < _explodedVehicleRemovalBuffer.Count; i++)
                ForgetTrackedVehicle(_explodedVehicleRemovalBuffer[i]);
        }

        private void CleanupAbandonedSpawnedVehicles(Ped player, int now)
        {
            if (player == null || !player.Exists()) return;

            // Capture every currently tracked, unsaved trainer vehicle when a
            // mission starts, not only vehicles spawned from inside the mission.
            // This also cleans up a trainer-spawned car left behind before driving
            // away to begin a mission. Occupancy is rechecked before deletion.
            if (Function.Call<bool>(Hash.GET_MISSION_FLAG))
            {
                if (!_missionCleanupTrackingActive)
                {
                    _missionCleanupTrackingActive = true;
                    foreach (var trackedEntry in _trackedSpawnedVehicles)
                    {
                        if (!_protectedSavedVehicles.Contains(trackedEntry.Key))
                            _missionSpawnedVehicles.Add(trackedEntry.Key);
                    }
                }
                _abandonedSince.Clear();
                return;
            }
            _missionCleanupTrackingActive = false;

            _trackedVehicleRemovalBuffer.Clear();
            foreach (var entry in _trackedSpawnedVehicles)
            {
                int handle = entry.Key;
                Vehicle vehicle = entry.Value;
                if (!IsTrackedVehicleInstanceValid(handle, vehicle))
                {
                    _trackedVehicleRemovalBuffer.Add(handle);
                    continue;
                }

                // Vehicles spawned from the Saved Vehicles catalog are user-managed
                // and must never be removed by automatic abandoned-vehicle cleanup.
                if (_protectedSavedVehicles.Contains(handle))
                {
                    _abandonedSince.Remove(handle);
                    continue;
                }

                if (_pendingVehicleDeletion.Contains(handle)) continue;

                if (player.IsInVehicle() && player.CurrentVehicle.Handle == handle)
                {
                    _abandonedSince.Remove(handle);
                    continue;
                }

                int driverHandle = Function.Call<int>(Hash.GET_PED_IN_VEHICLE_SEAT, handle, -1);
                int passengerCount = Function.Call<int>(Hash.GET_VEHICLE_NUMBER_OF_PASSENGERS, handle);
                bool occupied = driverHandle != 0 || passengerCount > 0;

                // Mission vehicles are queued as soon as the mission ends, but only
                // after confirming that no player or NPC is inside.
                if (_missionSpawnedVehicles.Contains(handle))
                {
                    if (occupied)
                    {
                        _abandonedSince.Remove(handle);
                        continue;
                    }

                    QueueVehicleDeletion(handle);
                    continue;
                }

                if (World.GetDistance(player.Position, vehicle.Position) <= 150.0f)
                {
                    _abandonedSince.Remove(handle);
                    continue;
                }

                // Never remove a trainer vehicle that is occupied or still moving.
                if (occupied || vehicle.Speed > 0.5f)
                {
                    _abandonedSince.Remove(handle);
                    continue;
                }

                int abandonedAt;
                if (!_abandonedSince.TryGetValue(handle, out abandonedAt))
                {
                    _abandonedSince[handle] = now;
                    continue;
                }

                if (now - abandonedAt >= 60000)
                    QueueVehicleDeletion(handle);
            }

            for (int i = 0; i < _trackedVehicleRemovalBuffer.Count; i++)
                ForgetTrackedVehicle(_trackedVehicleRemovalBuffer[i]);
        }

        private void QueueVehicleDeletion(int handle)
        {
            int now = Game.GameTime;
            int lastFailureTime;
            if (_vehicleDeletionLastFailureTime.TryGetValue(handle, out lastFailureTime))
            {
                // A failed batch gets a cooldown before another bounded batch starts.
                // Treat a backwards game clock as a timer reset, not a 60-second lockout.
                if (now >= lastFailureTime && now - lastFailureTime < 60000) return;
                _vehicleDeletionLastFailureTime.Remove(handle);
            }
            if (!_pendingVehicleDeletion.Add(handle)) return;
            int generation;
            if (!_trackedVehicleGenerations.TryGetValue(handle, out generation))
            {
                _pendingVehicleDeletion.Remove(handle);
                return;
            }
            _vehicleDeletionQueue.Enqueue(new PendingVehicleDeletion { Handle = handle, Generation = generation });
        }

        private void ProcessNextVehicleDeletion(Ped player, int now)
        {
            if (_vehicleDeletionQueue.Count == 0) return;

            PendingVehicleDeletion request = _vehicleDeletionQueue.Dequeue();
            int handle = request.Handle;
            int currentGeneration;
            if (!_trackedVehicleGenerations.TryGetValue(handle, out currentGeneration) ||
                currentGeneration != request.Generation)
                return; // A newer entity has reused this handle; ignore the stale queue entry.

            Vehicle vehicle;
            if (!_trackedSpawnedVehicles.TryGetValue(handle, out vehicle) ||
                !IsTrackedVehicleInstanceValid(handle, vehicle))
            {
                ForgetTrackedVehicle(handle);
                return;
            }

            // Revalidate all safety conditions immediately before deletion. The
            // player or an NPC may have entered the vehicle while it was queued.
            if (Function.Call<bool>(Hash.GET_MISSION_FLAG))
            {
                _pendingVehicleDeletion.Remove(handle);
                return;
            }

            if (player == null || !player.Exists())
            {
                _pendingVehicleDeletion.Remove(handle);
                return;
            }

            if (player.IsInVehicle() && player.CurrentVehicle.Handle == handle)
            {
                _abandonedSince.Remove(handle);
                _pendingVehicleDeletion.Remove(handle);
                return;
            }

            int driverHandle = Function.Call<int>(Hash.GET_PED_IN_VEHICLE_SEAT, handle, -1);
            int passengerCount = Function.Call<int>(Hash.GET_VEHICLE_NUMBER_OF_PASSENGERS, handle);
            if (driverHandle != 0 || passengerCount > 0)
            {
                _abandonedSince.Remove(handle);
                _pendingVehicleDeletion.Remove(handle);
                return;
            }

            bool missionVehicle = _missionSpawnedVehicles.Contains(handle);
            if (!missionVehicle)
            {
                if (_protectedSavedVehicles.Contains(handle) ||
                    World.GetDistance(player.Position, vehicle.Position) <= 150.0f ||
                    vehicle.Speed > 0.5f)
                {
                    _abandonedSince.Remove(handle);
                    _pendingVehicleDeletion.Remove(handle);
                    return;
                }

                int abandonedAt;
                if (!_abandonedSince.TryGetValue(handle, out abandonedAt) ||
                    now - abandonedAt < 60000)
                {
                    _pendingVehicleDeletion.Remove(handle);
                    return;
                }
            }

            try
            {
                vehicle.IsPersistent = true;
                using (OutputArgument vehicleHandle = new OutputArgument(handle))
                    Function.Call(Hash.DELETE_VEHICLE, vehicleHandle);
            }
            catch { }

            // Some entity wrappers/native calls can fail without deleting the
            // entity. Verify the actual game handle, then try the wrapper fallback.
            if (Function.Call<bool>(Hash.DOES_ENTITY_EXIST, handle))
            {
                try { if (vehicle.Exists()) vehicle.Delete(); } catch { }
            }

            if (!Function.Call<bool>(Hash.DOES_ENTITY_EXIST, handle))
            {
                ForgetTrackedVehicle(handle);
                return;
            }

            // Retry a failed native deletion only a bounded number of times.
            // Keep the vehicle tracked after the final failure so a later cleanup
            // pass can reconsider it without creating an unbounded queue loop.
            request.Attempts++;
            if (request.Attempts < MaximumVehicleDeletionAttempts)
            {
                _vehicleDeletionQueue.Enqueue(request);
            }
            else
            {
                _pendingVehicleDeletion.Remove(handle);
                _vehicleDeletionLastFailureTime[handle] = now;
                DiagnosticsManager.LogWarning("Vehicle.Cleanup",
                    "Vehicle deletion abandoned after " + request.Attempts +
                    " attempts; entity remains tracked and retry is deferred for 60 seconds. Handle: " + handle + ".");
            }
        }

        private void ForgetTrackedVehicle(int handle)
        {
            int generation;
            _trackedVehicleGenerations.TryGetValue(handle, out generation);
            _trackedVehicleGenerations[handle] = generation == int.MaxValue ? 1 : generation + 1;
            _trackedSpawnedVehicles.Remove(handle);
            _trackedSpawnedVehicleModelHashes.Remove(handle);
            _submergedSince.Remove(handle);
            _abandonedSince.Remove(handle);
            _vehicleDeletionLastFailureTime.Remove(handle);
            _missionSpawnedVehicles.Remove(handle);
            _protectedSavedVehicles.Remove(handle);
            _pendingVehicleDeletion.Remove(handle);
        }

        private void RepairVehicleWindows(Vehicle vehicle)
        {
            if (vehicle == null || !vehicle.Exists()) return;

            // FIX_VEHICLE_WINDOW repairs only the indexed glass; it does not
            // force the window to roll up. Recheck on the existing 250 ms
            // maintenance cadence while God Mode is enabled.
            for (int windowIndex = 0; windowIndex < 8; windowIndex++)
            {
                try { Function.Call((Hash)0x772282EBEB95E682, vehicle.Handle, windowIndex); }
                catch { }
            }
        }

        private void ApplyVehicleGodMode(Vehicle vehicle, bool enabled)
        {
            if (vehicle == null || !vehicle.Exists()) return;
            int modelHash = Function.Call<int>(Hash.GET_ENTITY_MODEL, vehicle.Handle);
            if (_godModeVehicle != null && _godModeVehicle.Exists() &&
                (_godModeVehicle.Handle != vehicle.Handle || _godModeVehicleModelHash != modelHash))
                RestoreVehicleGodMode();

            bool newTarget = _godModeVehicle == null || !_godModeVehicle.Exists() ||
                _godModeVehicle.Handle != vehicle.Handle || _godModeVehicleModelHash != modelHash;
            if (enabled && newTarget)
                Function.Call(Hash.SET_VEHICLE_DEFORMATION_FIXED, vehicle.Handle);

            // Prevent detachable vehicle parts from breaking during high-speed
            // impacts. This complements entity collision proofs; it is not the
            // glass-processing native, which is intentionally not used.
            Function.Call((Hash)0x59BF8C3D52C92F66, vehicle.Handle, !enabled);
            vehicle.IsInvincible = enabled;
            vehicle.CanBeVisiblyDamaged = !enabled;
            Function.Call(Hash.SET_ENTITY_PROOFS, vehicle.Handle,
                enabled, enabled, enabled, enabled, enabled, enabled, enabled, enabled);
            Function.Call(Hash.SET_VEHICLE_TYRES_CAN_BURST, vehicle.Handle, !enabled);
            // Zero the vehicle damage scale while protected; deformation repair alone
            // removes dents but does not suppress every cosmetic collision mark.
            Function.Call((Hash)0x4E20D2A627011E8E, vehicle.Handle, enabled ? 0.0f : 1.0f);
            Function.Call(Hash.SET_VEHICLE_STRONG, vehicle.Handle, enabled);
            if (enabled) DiagnosticsManager.LogInfo("VehicleGodMode", "Protection enabled for vehicle model " + modelHash + ".");
            _godModeVehicle = enabled ? vehicle : null;
            _godModeVehicleModelHash = enabled ? modelHash : 0;
        }

        private void RestoreVehicleGodMode()
        {
            if (_godModeVehicle != null && _godModeVehicle.Exists() &&
                (_godModeVehicleModelHash == 0 ||
                 Function.Call<int>(Hash.GET_ENTITY_MODEL, _godModeVehicle.Handle) == _godModeVehicleModelHash))
            {
                Function.Call((Hash)0x59BF8C3D52C92F66, _godModeVehicle.Handle, true);
                _godModeVehicle.IsInvincible = false;
                _godModeVehicle.CanBeVisiblyDamaged = true;
                Function.Call(Hash.SET_ENTITY_PROOFS, _godModeVehicle.Handle,
                    false, false, false, false, false, false, false, false);
                Function.Call(Hash.SET_VEHICLE_TYRES_CAN_BURST, _godModeVehicle.Handle, true);
                Function.Call((Hash)0x4E20D2A627011E8E, _godModeVehicle.Handle, 1.0f);
                Function.Call(Hash.SET_VEHICLE_STRONG, _godModeVehicle.Handle, false);
                DiagnosticsManager.LogInfo("VehicleGodMode", "Vehicle protection disabled and original damage behavior restored.");
            }
            _godModeVehicle = null;
            _godModeVehicleModelHash = 0;
        }

        private void RestoreNitroSpeedLimit()
        {
            if (_nitroVehicle != null)
            {
                try
                {
                    if (_nitroVehicle.Exists() && Function.Call<int>(Hash.GET_ENTITY_MODEL, _nitroVehicle.Handle) == _nitroVehicleModelHash)
                    {
                        // Reset the handling-derived top-speed modifier before restoring
                        // the vehicle's original hard speed ceiling.
                        Function.Call((Hash)0x93A3996368C94158, _nitroVehicle.Handle, 0.0f);
                        _nitroVehicle.MaxSpeed = _nitroOriginalMaxSpeed;
                    }
                }
                catch (Exception ex) { DiagnosticsManager.LogException("Vehicle.NitroRestore", ex); }
            }
            _nitroVehicle = null;
            _nitroVehicleModelHash = 0;
            _nitroOriginalMaxSpeed = 0.0f;
            _nitroWasActive = false;
        }

        private void MaintainNitroSpeedLimit(Vehicle vehicle, bool active)
        {
            if (vehicle == null || !vehicle.Exists()) { RestoreNitroSpeedLimit(); return; }
            int modelHash = Function.Call<int>(Hash.GET_ENTITY_MODEL, vehicle.Handle);
            if (!active) { RestoreNitroSpeedLimit(); return; }
            if (_nitroVehicle == null || !_nitroVehicle.Exists() || _nitroVehicle.Handle != vehicle.Handle || _nitroVehicleModelHash != modelHash)
            {
                RestoreNitroSpeedLimit();
                _nitroVehicle = vehicle;
                _nitroVehicleModelHash = modelHash;
                _nitroOriginalMaxSpeed = Function.Call<float>((Hash)0x53AF99BAA671CA47, vehicle.Handle);
                // MaxSpeed is only a hard ceiling. Also raise the handling-derived
                // top speed by 100% so the engine does not hit its stock flat-velocity
                // limit around 260-300 km/h while Nitro is active.
                Function.Call((Hash)0x93A3996368C94158, vehicle.Handle, 100.0f);
                vehicle.MaxSpeed = 400.0f;
                DiagnosticsManager.LogInfo("Nitro", "Nitro top-speed and hard-limit overrides enabled for vehicle model " + modelHash + ".");
            }
            if (!_nitroWasActive) { _nitroWasActive = true; DiagnosticsManager.LogInfo("Nitro", "Nitro boost activated."); }
        }

        private void ApplyDriftMode(Vehicle vehicle)
{
            if (vehicle == null || !vehicle.Exists()) return;
            int modelHash = Function.Call<int>(Hash.GET_ENTITY_MODEL, vehicle.Handle);
            if (_driftVehicle != null && _driftVehicle.Exists() &&
                (_driftVehicle.Handle != vehicle.Handle || _driftVehicleModelHash != modelHash))
                RestoreDriftMode();
            Function.Call(Hash.SET_VEHICLE_REDUCE_GRIP, vehicle.Handle, true);
            _driftVehicle = vehicle;
            _driftVehicleModelHash = modelHash;
        }

        private void RestoreDriftMode()
        {
            if (_driftVehicle != null && _driftVehicle.Exists() &&
                (_driftVehicleModelHash == 0 ||
                 Function.Call<int>(Hash.GET_ENTITY_MODEL, _driftVehicle.Handle) == _driftVehicleModelHash))
                Function.Call(Hash.SET_VEHICLE_REDUCE_GRIP, _driftVehicle.Handle, false);
            _driftVehicle = null;
            _driftVehicleModelHash = 0;
        }

        private void RestoreSuperTorqueMultiplier()
        {
            if (_superTorqueVehicle != null)
            {
                try
                {
                    if (_superTorqueVehicle.Exists() &&
                        Function.Call<int>(Hash.GET_ENTITY_MODEL, _superTorqueVehicle.Handle) == _superTorqueVehicleModelHash)
                        _superTorqueVehicle.EnginePowerMultiplier = _superTorqueOriginalMultiplier;
                }
                catch (Exception ex) { DiagnosticsManager.LogException("Vehicle.TorqueRestore", ex); }
            }
            _superTorqueVehicle = null;
            _superTorqueVehicleModelHash = 0;
            _superTorqueOriginalMultiplier = 1.0f;
        }

        private void MaintainSuperTorqueMultiplier(Vehicle vehicle, bool active)
        {
            if (vehicle == null || !vehicle.Exists())
            {
                RestoreSuperTorqueMultiplier();
                return;
            }

            int modelHash = Function.Call<int>(Hash.GET_ENTITY_MODEL, vehicle.Handle);
            bool nitroActive = _speedBoost && Game.IsKeyPressed(Keys.NumPad0);
            bool powerBoostActive = active || nitroActive;
            if (!powerBoostActive)
            {
                RestoreSuperTorqueMultiplier();
                return;
            }

            if (_superTorqueVehicle == null || !_superTorqueVehicle.Exists() ||
                _superTorqueVehicle.Handle != vehicle.Handle || _superTorqueVehicleModelHash != modelHash)
            {
                RestoreSuperTorqueMultiplier();
                _superTorqueVehicle = vehicle;
                _superTorqueVehicleModelHash = modelHash;
                // SHVDN 2.10.13 exposes this property as write-only; stock multiplier is 1.0f.
                _superTorqueOriginalMultiplier = 1.0f;
            }

            // Nitro receives a moderate engine/top-speed multiplier. Super Torque
            // takes precedence while the accelerator is held, and the shared state
            // restores the stock multiplier when both features become inactive.
            vehicle.EnginePowerMultiplier = active ? 3.0f : 2.0f;
        }

        public void OnAborted()
        {
            try { CancelAutopilot(true); }
            catch (Exception ex) { DiagnosticsManager.LogException("Vehicle.Abort.Autopilot", ex); }

            if (_pendingVehicleSpawnRequestId != 0)
            {
                try { ModelStreamingService.Cancel(_pendingVehicleSpawnRequestId); }
                catch (Exception ex) { DiagnosticsManager.LogException("Vehicle.Abort.VehicleSpawn", ex); }
            }
            if (_pendingRampSpawnRequestId != 0)
            {
                try { ModelStreamingService.Cancel(_pendingRampSpawnRequestId); }
                catch (Exception ex) { DiagnosticsManager.LogException("Vehicle.Abort.RampSpawn", ex); }
            }
            _pendingVehicleSpawnRequestId = 0;
            _pendingVehicleSpawnPlayerHandle = 0;
            _pendingVehicleSpawnModelName = null;
            _pendingSpawnEntryVehicleHandle = 0;
            _pendingSpawnEntryPlayerHandle = 0;
            _pendingSpawnEntryModelHash = 0;
            _pendingSpawnEntryStartedTime = 0;
            _pendingSpawnEntryModelName = null;
            _pendingRampSpawnRequestId = 0;
            _pendingRampSpawnPlayerHandle = 0;
            _pendingRampSpawnVehicleHandle = 0;
            ClearPendingVehicleDeletion();

            try { RestoreVehicleGodMode(); }
            catch (Exception ex) { DiagnosticsManager.LogException("Vehicle.Abort.GodMode", ex); }
            try { RestoreNitroSpeedLimit(); }
            catch (Exception ex) { DiagnosticsManager.LogException("Vehicle.Abort.Nitro", ex); }

            try { RestoreDriftMode(); }
            catch (Exception ex) { DiagnosticsManager.LogException("Vehicle.Abort.DriftMode", ex); }

            try
            {
                Ped player = Game.Player.Character;
                if (player != null && player.Exists())
                {
                    Function.Call(Hash.SET_PED_CONFIG_FLAG, player.Handle, 32, true);
                    Function.Call(Hash.SET_PED_CAN_BE_KNOCKED_OFF_VEHICLE, player.Handle, 0);
                }
            }
            catch (Exception ex) { DiagnosticsManager.LogException("Vehicle.Abort.PlayerState", ex); }

            try { RestoreSuperTorqueMultiplier(); }
            catch (Exception ex) { DiagnosticsManager.LogException("Vehicle.Abort.SuperTorque", ex); }

            for (int i = _spawnedRamps.Count - 1; i >= 0; i--)
            {
                try
                {
                    Prop ramp = _spawnedRamps[i];
                    if (ramp != null && ramp.Exists()) ramp.Delete();
                }
                catch (Exception ex) { DiagnosticsManager.LogException("Vehicle.Abort.RampCleanup", ex); }
            }
            _spawnedRamps.Clear();

            _pendingRadioVehicleHandle = 0;
            _pendingRadioUntil = 0;
            _lastRadioRetryTime = 0;
            _lastEnteredVehicleHandle = 0;
            _vehicleDeletionQueue.Clear();
            _pendingVehicleDeletion.Clear();
            _missionCleanupTrackingActive = false;
        }

        public void ReloadSettings()
        {
            bool wasGodMode = _vehicleGodMode;
            bool wasDriftMode = _driftMode;
            bool wasSeatbelt = _seatbelt;
            bool wasSuperTorque = _superTorque;

            _vehicleGodMode = ConfigManager.GetBool("Vehicle", "VehicleGodMode", false);
            _speedBoost = ConfigManager.GetBool("Vehicle", "SpeedBoost", false);
            _hornJump = ConfigManager.GetBool("Vehicle", "HornJump", false);
            _vehicleJump = ConfigManager.GetBool("Vehicle", "VehicleJump", false);
            _speedometer = ConfigManager.GetBool("Vehicle", "Speedometer", false);
            _driftMode = ConfigManager.GetBool("Vehicle", "DriftMode", false);
            _seatbelt = ConfigManager.GetBool("Vehicle", "Seatbelt", true);
            _autoRepair = ConfigManager.GetBool("Vehicle", "AutoRepair", false);
            _superTorque = ConfigManager.GetBool("Vehicle", "SuperTorque", false);
            _autoFlip = ConfigManager.GetBool("Vehicle", "AutoFlip", false);
            _trafficRammer = ConfigManager.GetBool("Vehicle", "TrafficRammer", false);

            if (wasGodMode && !_vehicleGodMode) RestoreVehicleGodMode();
            if (!_speedBoost) RestoreNitroSpeedLimit();
            if (wasDriftMode && !_driftMode) RestoreDriftMode();

            Ped player = Game.Player.Character;
            if (wasSeatbelt && !_seatbelt && player != null && player.Exists())
            {
                Function.Call(Hash.SET_PED_CONFIG_FLAG, player.Handle, 32, true);
                Function.Call(Hash.SET_PED_CAN_BE_KNOCKED_OFF_VEHICLE, player.Handle, 0);
            }
            if (wasSuperTorque && !_superTorque)
                RestoreSuperTorqueMultiplier();
            _lastEnteredVehicleHandle = 0;
        }

        public void OnTick()
        {
            try
            {
            ProcessPendingVehicleSpawnEntry();
            Ped player;
            if (!PlayerStateService.TryGetCharacter(out player))
            {
                if (_autopilotActive) CancelAutopilot(true);
                // The player ped can temporarily disappear during death, respawn,
                // or a model switch. Never leave proofs/strong state on the last
                // trainer-protected vehicle when its owner is unavailable.
                RestoreVehicleGodMode();
                RestoreNitroSpeedLimit();
                RestoreSuperTorqueMultiplier();
                RestoreDriftMode();
                ClearPendingVehicleDeletion();
                return;
            }

            if (_autopilotActive && _autopilotDriverHandle != player.Handle)
                CancelAutopilot(true);

            int currentTime = Game.GameTime;
            RadioControlService.SetPlayerVehicleState(player.IsInVehicle());
            if (_lastObservedGameTime != 0 && currentTime < _lastObservedGameTime)
            {
                _lastMaintenanceTime = 0;
                _lastAutoFlipTime = 0;
                _lastTrafficRammerCheckTime = 0;
                _stuckSinceTime = 0;
                _lastStuckTrafficCheckTime = 0;
                _lastAutopilotReissueTime = 0;
                _lastSpawnCleanupTime = 0;
                _lastVehicleDeletionTime = 0;
                _lastExplodedVehicleCheckTime = 0;
                _lastRampCleanupTime = 0;
                _lastVehicleGodModeMaintenanceTime = currentTime - 1000;
                _lastRadioControlTime = 0;
                _lastRadioRetryTime = 0;
                _lastOnTickErrorLogTime = 0;
                _suppressedOnTickErrors = 0;
                _abandonedSince.Clear();
                _submergedSince.Clear();
                if (_autopilotActive)
                {
                    _autopilotStartTime = currentTime;
                    _stuckSinceTime = 0;
                }
                if (_pendingRadioVehicleHandle != 0)
                    _pendingRadioUntil = currentTime + 3000;
                if (_pendingDeleteVehicleHandle != 0)
                    _pendingDeleteStartedTime = currentTime;
            }
            _lastObservedGameTime = currentTime;
            CleanupTrackedRamps(currentTime);
            ProcessPendingCurrentVehicleDeletion(currentTime);
            MaintainSpawnedVehicleRadio(player, currentTime);
            CleanupExplodedSpawnedVehicles(currentTime);
            if (currentTime - _lastSpawnCleanupTime >= 1000)
            {
                _lastSpawnCleanupTime = currentTime;
                CleanupAbandonedSpawnedVehicles(player, currentTime);
            }
            if (_vehicleDeletionQueue.Count > 0 && currentTime - _lastVehicleDeletionTime >= 500)
            {
                _lastVehicleDeletionTime = currentTime;
                ProcessNextVehicleDeletion(player, currentTime);
            }
            bool maintenanceTick = currentTime - _lastMaintenanceTime >= 250;
            if (maintenanceTick) _lastMaintenanceTime = currentTime;

            // Seatbelt
            if (_seatbelt && maintenanceTick)
            {
                Function.Call(Hash.SET_PED_CONFIG_FLAG, player.Handle, 32, false);
                Function.Call(Hash.SET_PED_CAN_BE_KNOCKED_OFF_VEHICLE, player.Handle, 1);
            }

            if (!player.IsInVehicle())
            {
                _lastRadioControlVehicleHandle = 0;
                RestoreNitroSpeedLimit();
                RestoreSuperTorqueMultiplier();
                // Vehicle God Mode belongs only to the vehicle currently occupied.
                // Restore the previous vehicle as soon as the player exits (including
                // water bail-outs and teleport transitions), then reapply on re-entry.
                if (_godModeVehicle != null) RestoreVehicleGodMode();
            }

            if (player != null && player.Exists() && player.IsInVehicle())
            {
                Vehicle v = player.CurrentVehicle;
                if (v != null && v.Exists())
                {
                    if (v.Handle != _lastRadioControlVehicleHandle ||
                        currentTime - _lastRadioControlTime >= 1000)
                    {
                        // Re-enable user radio controls without selecting a new station.
                        Function.Call(Hash.SET_VEHICLE_RADIO_ENABLED, v.Handle, true);
                        
                        _lastRadioControlVehicleHandle = v.Handle;
                        _lastRadioControlTime = currentTime;
                    }

                    if (_vehicleGodMode)
                    {
                        int currentVehicleModelHash = Function.Call<int>(Hash.GET_ENTITY_MODEL, v.Handle);
                        bool newGodModeTarget = _godModeVehicle == null || !_godModeVehicle.Exists() ||
                            _godModeVehicle.Handle != v.Handle || _godModeVehicleModelHash != currentVehicleModelHash;
                        if (newGodModeTarget)
                        {
                            ApplyVehicleGodMode(v, true);
                            RepairVehicleWindows(v);
                            _lastVehicleGodModeMaintenanceTime = currentTime;
                        }
                        else if (maintenanceTick && currentTime - _lastVehicleGodModeMaintenanceTime >= 250)
                        {
                            // Protection flags persist until restored. Only deformation and
                            // glass need a throttled maintenance pass while God Mode is active.
                            _lastVehicleGodModeMaintenanceTime = currentTime;
                            // Repair both structural deformation and residual body damage;
                            // deformation-only repair can leave small collision scratches.
                            Function.Call(Hash.SET_VEHICLE_FIXED, v.Handle);
                            Function.Call(Hash.SET_VEHICLE_DEFORMATION_FIXED, v.Handle);
                            RepairVehicleWindows(v);
                            v.CanBeVisiblyDamaged = false;
                            Function.Call((Hash)0x4E20D2A627011E8E, v.Handle, 0.0f);
                        }
                    }
                    else if (_godModeVehicle != null)
                        RestoreVehicleGodMode();

                    // Auto repair runs once per vehicle entry, never as a continuous repair loop.
                    if (_autoRepair && v.Handle != _lastEnteredVehicleHandle)
                    {
                        _lastEnteredVehicleHandle = v.Handle;
                        // Use the game repair natives directly; Vehicle.Repair() alone can
                        // leave deformation/body state behind on some vehicle classes.
                        Function.Call(Hash.SET_VEHICLE_FIXED, v.Handle);
                        Function.Call(Hash.SET_VEHICLE_DEFORMATION_FIXED, v.Handle);
                        Function.Call(Hash.SET_VEHICLE_DIRT_LEVEL, v.Handle, 0.0f);
                        Function.Call(Hash.SET_VEHICLE_ENGINE_HEALTH, v.Handle, 1000.0f);
                        Function.Call(Hash.SET_VEHICLE_BODY_HEALTH, v.Handle, 1000.0f);
                        Function.Call(Hash.SET_VEHICLE_PETROL_TANK_HEALTH, v.Handle, 1000.0f);
                        ConfigManager.Notify("~g~Vehicle repaired on entry.");
                    }

                    // Nitro temporarily raises the vehicle speed ceiling and applies forward force.
                    bool nitroActive = _speedBoost && Game.IsKeyPressed(Keys.NumPad0);
                    MaintainNitroSpeedLimit(v, nitroActive);
                    if (nitroActive)
                    {
                        Vector3 forward = v.ForwardVector;
                        float horizontalLength = (float)Math.Sqrt(forward.X * forward.X + forward.Y * forward.Y);
                        if (horizontalLength > 0.001f)
                        {
                            Vector3 horizontalForce = new Vector3(
                                forward.X / horizontalLength * 1.8f,
                                forward.Y / horizontalLength * 1.8f,
                                0.0f);
                            v.ApplyForce(horizontalForce);
                        }
                    }

                    // Restore the original multiplier whenever acceleration or the feature stops.
                    bool torqueActive = _superTorque &&
                        Game.IsControlPressed(0, GTA.Control.VehicleAccelerate);
                    MaintainSuperTorqueMultiplier(v, torqueActive);

                    if (_driftMode && maintenanceTick)
                        ApplyDriftMode(v);
                    else if (!_driftMode && _driftVehicle != null)
                        RestoreDriftMode();

                    // Horn Jump
                    if (_hornJump && Game.IsControlJustPressed(0, GTA.Control.VehicleHorn))
                    {
                        v.ApplyForce(new Vector3(0.0f, 0.0f, 9.0f));
                    }

                    // Vehicle Jump (Space)
                    if (_vehicleJump && Game.IsControlJustPressed(0, GTA.Control.VehicleHandbrake))
                    {
                        if (v.IsOnAllWheels || v.HeightAboveGround < 1.5f)
                        {
                            v.ApplyForce(new Vector3(0.0f, 0.0f, 9.5f));
                        }
                    }

                    // Auto-Flip (if upside down)
                    if (_autoFlip && currentTime - _lastAutoFlipTime >= 100)
                    {
                        _lastAutoFlipTime = currentTime;
                        if (!Function.Call<bool>(Hash.IS_ENTITY_IN_AIR, v.Handle) &&
                            (v.UpVector.Z < -0.1f || Math.Abs(v.Rotation.Y) > 75.0f || Math.Abs(v.Rotation.X) > 75.0f))
                        {
                            v.Rotation = new Vector3(0f, 0f, v.Rotation.Z);
                            v.PlaceOnGround();
                        }
                    }

                    // Digital Speedometer HUD (KM/H & MPH Support)
                    if (_speedometer)
                    {
                        bool isMph = string.Equals(ConfigManager.SpeedUnit, "MPH", StringComparison.OrdinalIgnoreCase);
                        float speedVal = isMph ? (v.Speed * 2.236936f) : (v.Speed * 3.6f);
                        string unitStr = isMph ? "MPH" : "KM/H";
                        int gear = v.CurrentGear;
                        string gearText = (gear == 0) ? "R" : gear.ToString();
                        string gearLabel = Localization.Get("Vehicle", "GearLabel", "Gear");
                        string caption = string.Format("{0:0} {1}  |  {2}: {3}", speedVal, unitStr, gearLabel, gearText);
                        if (_speedometerText == null)
                        {
                            _speedometerText = new UIText(caption, new System.Drawing.Point(UI.WIDTH - 200, UI.HEIGHT - 70), 0.6f, System.Drawing.Color.FromArgb(255, 0, 230, 255), GTA.Font.ChaletComprimeCologne, false, true, true);
                            _lastSpeedometerCaption = caption;
                        }
                        else if (!string.Equals(_lastSpeedometerCaption, caption, StringComparison.Ordinal))
                        {
                            _speedometerText.Caption = caption;
                            _lastSpeedometerCaption = caption;
                        }
                        _speedometerText.Draw();
                    }

                    // ---------------------------------------------------------
                    // Robust Autopilot Loop
                    // ---------------------------------------------------------
                    if (_autopilotActive)
                    {
                        // Check if player erased waypoint
                        if (!Game.IsWaypointActive)
                        {
                            CancelAutopilot(true, "~y~Autopilot ended: Waypoint removed.");
                            return;
                        }

                        // Check arrival distance
                        float dist = World.GetDistance(v.Position, _autopilotDestination);
                        if (dist < 22.0f)
                        {
                            CancelAutopilot(true, "~g~Destination reached successfully!");
                            return;
                        }

                        float currentKmh = v.Speed * 3.6f;

                        // Traffic Rammer (Plow through blocking traffic)
                        if ((_trafficRammer || _autopilotAggressiveness >= 1.0f) &&
                            currentTime - _lastTrafficRammerCheckTime >= 350)
                        {
                            _lastTrafficRammerCheckTime = currentTime;
                            Vehicle[] ahead = World.GetNearbyVehicles(v.Position + v.ForwardVector * 4.5f, 3.5f);
                            foreach (var b in ahead)
                            {
                                if (b != null && b.Exists() && b != v)
                                {
                                    Vector3 pushDelta = b.Position - v.Position;
                                    float pushLengthSquared = pushDelta.X * pushDelta.X + pushDelta.Y * pushDelta.Y + pushDelta.Z * pushDelta.Z;
                                    if (pushLengthSquared > 0.0001f)
                                    {
                                        Vector3 pushDir = pushDelta.Normalized;
                                        b.ApplyForce(pushDir * 2.5f + new Vector3(0, 0, 0.4f));
                                    }
                                }
                            }
                        }

                        // Anti-Stuck & Overtake Watchdog (time-based, not frame-count based)
                        if (currentKmh < 3.0f && (currentTime - _autopilotStartTime > 2000))
                        {
                            if (_stuckSinceTime == 0) _stuckSinceTime = currentTime;
                            int stuckDuration = currentTime - _stuckSinceTime;

                            if (_autopilotAggressiveness > 0.3f)
                            {
                                // Nearby traffic scans are limited to once per second.
                                if (stuckDuration > 1000 && currentTime - _lastStuckTrafficCheckTime >= 1000)
                                {
                                    _lastStuckTrafficCheckTime = currentTime;
                                    v.SoundHorn(800);

                                    Vehicle[] blockingVehs = World.GetNearbyVehicles(v.Position + v.ForwardVector * 8.0f, 7.0f);
                                    foreach (var b in blockingVehs)
                                    {
                                        if (b != null && b.Exists() && b != v)
                                        {
                                            Ped d = b.GetPedOnSeat(VehicleSeat.Driver);
                                            if (d != null && d.Exists() && !d.IsPlayer)
                                                d.Task.FleeFrom(player);
                                        }
                                    }
                                }

                                // Re-issue the driving task at a bounded interval.
                                if (stuckDuration > 2500 && currentTime - _lastAutopilotReissueTime >= 2500)
                                {
                                    _lastAutopilotReissueTime = currentTime;
                                    v.Speed = 8.0f;
                                    v.ApplyForce(v.ForwardVector * 2.0f);

                                    Function.Call(Hash.SET_DRIVER_AGGRESSIVENESS, player.Handle, _autopilotAggressiveness);
                                    Function.Call(Hash.SET_DRIVE_TASK_DRIVING_STYLE, player.Handle, _autopilotStyle);
                                    Function.Call(Hash.TASK_VEHICLE_DRIVE_TO_COORD_LONGRANGE,
                                        player.Handle,
                                        v.Handle,
                                        _autopilotDestination.X, _autopilotDestination.Y, _autopilotDestination.Z,
                                        _autopilotSpeed,
                                        _autopilotStyle,
                                        20.0f
                                    );
                                }
                            }
                        }
                        else
                        {
                            _stuckSinceTime = 0;
                        }

                        // Draw Autopilot HUD status
                        bool hudMph = string.Equals(ConfigManager.SpeedUnit, "MPH", StringComparison.OrdinalIgnoreCase);
                        float hudSpeed = hudMph ? v.Speed * 2.236936f : currentKmh;
                        string hudUnit = hudMph ? "mph" : "km/h";
                        string hudCaption = string.Format("~b~AUTOPILOT ~w~| Distance: ~y~{0:0}m ~w~| Speed: ~g~{1:0} {2} ~w~| Hold ~r~[S] ~w~or honk", dist, hudSpeed, hudUnit);
                        if (_autopilotHudText == null)
                        {
                            _autopilotHudText = new UIText(hudCaption, new System.Drawing.Point(UI.WIDTH / 2, UI.HEIGHT - 35), 0.45f, System.Drawing.Color.White, GTA.Font.ChaletComprimeCologne, true, false, true);
                            _lastAutopilotHudCaption = hudCaption;
                        }
                        else if (!string.Equals(_lastAutopilotHudCaption, hudCaption, StringComparison.Ordinal))
                        {
                            _autopilotHudText.Caption = hudCaption;
                            _lastAutopilotHudCaption = hudCaption;
                        }
                        _autopilotHudText.Draw();

                        // Cancellation check (only after 1.5s grace period)
                        if (Game.GameTime - _autopilotStartTime > 1500)
                        {
                            // 1. Horn key
                            if (Game.IsControlJustPressed(0, GTA.Control.VehicleHorn) || Game.IsKeyPressed(Keys.E))
                            {
                                CancelAutopilot(true, "~g~Autopilot cancelled by horn.");
                                return;
                            }

                            // 2. Handbrake
                            if (Game.IsControlJustPressed(0, GTA.Control.VehicleHandbrake) || Game.IsKeyPressed(Keys.Space))
                            {
                                CancelAutopilot(true, "~g~Handbrake engaged: Manual control restored.");
                                return;
                            }

                            // 3. Holding brake / reverse
                            if (Game.IsControlPressed(0, GTA.Control.VehicleBrake) || Game.IsKeyPressed(Keys.S))
                            {
                                _brakeHoldCounter++;
                                if (_brakeHoldCounter > 15) // ~250ms hold
                                {
                                    CancelAutopilot(true, "~g~Brake pressed: Manual control restored.");
                                    return;
                                }
                            }
                            else
                            {
                                _brakeHoldCounter = 0;
                            }
                        }
                    }
                }
            }
            else
            {
                _lastEnteredVehicleHandle = 0;
                if (_driftVehicle != null) RestoreDriftMode();
                if (_godModeVehicle != null) RestoreVehicleGodMode();
                if (_autopilotActive)
                {
                    CancelAutopilot(true);
                }
            }
            }
            catch (Exception ex)
            {
                try
                {
                    int now = Game.GameTime;
                    if (_lastOnTickErrorLogTime == 0 || now < _lastOnTickErrorLogTime || now - _lastOnTickErrorLogTime >= 5000)
                    {
                        DiagnosticsManager.LogException("Vehicle.OnTick", ex);
                        if (_suppressedOnTickErrors > 0)
                            DiagnosticsManager.LogWarning("Vehicle.OnTick", "Suppressed " + _suppressedOnTickErrors + " repeated tick exceptions.");
                        _suppressedOnTickErrors = 0;
                        _lastOnTickErrorLogTime = now;
                    }
                    else _suppressedOnTickErrors++;
                }
                catch { }
            }
        }
    }
}
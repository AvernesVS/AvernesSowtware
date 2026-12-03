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
    public class WeaponModule : IAvernesModule, IAvernesAbortableModule
    {
        public string Name { get { return "Weapon"; } }

        private bool _infiniteAmmo = ConfigManager.GetBool("Weapons", "InfiniteAmmo", false);
        private bool _explosiveAmmo = ConfigManager.GetBool("Weapons", "ExplosiveAmmo", false);
        private bool _fireAmmo = ConfigManager.GetBool("Weapons", "FireAmmo", false);
        private bool _superDamage = ConfigManager.GetBool("Weapons", "SuperDamage", false);
        private bool _teleportGun = ConfigManager.GetBool("Weapons", "TeleportGun", false);
        private bool _forceGun = ConfigManager.GetBool("Weapons", "ForceGun", false);
        private bool _rpgAmmo = ConfigManager.GetBool("Weapons", "RpgAmmo", false);
        private bool _infiniteClip = ConfigManager.GetBool("Weapons", "InfiniteClip", false);
        private bool _antiRecoil = ConfigManager.GetBool("Weapons", "AntiRecoil", false);
        private bool _increasedFireRate = ConfigManager.GetBool("Weapons", "IncreasedFireRate", false);
        private bool _recommendedAttachments = ConfigManager.GetBool("Weapons", "RecommendedAttachments", true);
        private uint _lastRecommendedAttachmentWeaponHash;
        private int _lastRecommendedAttachmentPedHandle;
        private int _lastAmmoRefreshTime = 0;
        private int _lastClipRefreshTime = 0;
        private int _lastWeaponPedHandle = 0;
        private readonly HashSet<int> _affectedWeaponPedHandles = new HashSet<int>();
        private readonly Dictionary<int, int> _affectedWeaponPedModelHashes = new Dictionary<int, int>();
        private int _lastForcedReloadTime = 0;
        private readonly Dictionary<string, WeaponInventoryData> _savedInventories =
            new Dictionary<string, WeaponInventoryData>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<uint, List<uint>> CompatibleWeaponComponentsCache =
            new Dictionary<uint, List<uint>>();
        private static readonly string[] PreferredExtendedMagazineComponentNames = new string[]
        {
            // Real 100-round drums/box magazines available to compatible base-game weapons.
            // Mk II rifles and weapons without a 100-round component fall back to their
            // highest compatible extended magazine instead of receiving a fake drum.
            "COMPONENT_ASSAULTRIFLE_CLIP_03", "COMPONENT_CARBINERIFLE_CLIP_03",
            "COMPONENT_SPECIALCARBINE_CLIP_03", "COMPONENT_COMPACTRIFLE_CLIP_03",
            "COMPONENT_SMG_CLIP_03", "COMPONENT_COMBATPDW_CLIP_03",
            "COMPONENT_PISTOL_CLIP_02", "COMPONENT_COMBATPISTOL_CLIP_02",
            "COMPONENT_APPISTOL_CLIP_02", "COMPONENT_PISTOL50_CLIP_02",
            "COMPONENT_MICROSMG_CLIP_02", "COMPONENT_SMG_CLIP_02",
            "COMPONENT_ASSAULTSMG_CLIP_02", "COMPONENT_ASSAULTRIFLE_CLIP_02",
            "COMPONENT_CARBINERIFLE_CLIP_02", "COMPONENT_ADVANCEDRIFLE_CLIP_02",
            "COMPONENT_MG_CLIP_02", "COMPONENT_COMBATMG_CLIP_02",
            "COMPONENT_ASSAULTSHOTGUN_CLIP_02", "COMPONENT_BULLPUPSHOTGUN_CLIP_02",
            "COMPONENT_HEAVYSHOTGUN_CLIP_02", "COMPONENT_SNSPISTOL_CLIP_02",
            "COMPONENT_HEAVYPISTOL_CLIP_02", "COMPONENT_BULLPUPRIFLE_CLIP_02",
            "COMPONENT_SPECIALCARBINE_CLIP_02", "COMPONENT_MARKSMANRIFLE_CLIP_02",
            "COMPONENT_COMBATPDW_CLIP_02", "COMPONENT_MACHINEPISTOL_CLIP_02",
            "COMPONENT_COMPACTRIFLE_CLIP_02", "COMPONENT_MINISMG_CLIP_02",
            "COMPONENT_SNSPISTOL_MK2_CLIP_02", "COMPONENT_PISTOL_MK2_CLIP_02",
            "COMPONENT_REVOLVER_MK2_CLIP_02", "COMPONENT_SMG_MK2_CLIP_02",
            "COMPONENT_ASSAULTRIFLE_MK2_CLIP_02", "COMPONENT_CARBINERIFLE_MK2_CLIP_02",
            "COMPONENT_COMBATMG_MK2_CLIP_02", "COMPONENT_BULLPUPRIFLE_MK2_CLIP_02",
            "COMPONENT_SPECIALCARBINE_MK2_CLIP_02", "COMPONENT_PUMPSHOTGUN_MK2_CLIP_02",
            "COMPONENT_MARKSMANRIFLE_MK2_CLIP_02", "COMPONENT_HEAVYSNIPER_MK2_CLIP_02",
            "COMPONENT_TECPISTOL_CLIP_02"
        };
        private string _lastInventoryJson = string.Empty;
        private int _lastInventoryPedHandle;
        private int _lastInventoryModelHash;
        private int _lastInventorySnapshotTime;
        private int _restoreInventoryAt;
        private bool _inventoryRestorePending;
        private bool _inventoryFileLoaded;
        private bool _inventoryStorageRecoveryRequired;
        private bool _inventorySaveErrorNotified;
        private static bool _inventoryModelHashesInitialized;
        private static int _michaelInventoryModelHash;
        private static int _franklinInventoryModelHash;
        private static int _trevorInventoryModelHash;
        // Includes DLC weapon hashes not present in the older SHVDN2 WeaponHash enum.
        // Unknown hashes are harmless: HAS_PED_GOT_WEAPON filters them on the target game build.
        private static readonly uint[] KnownWeaponHashes = new uint[]
        {
            0xA2719263u, // WEAPON_UNARMED
            0x99B507EAu, // WEAPON_KNIFE
            0x678B81B1u, // WEAPON_NIGHTSTICK
            0x4E875F73u, // WEAPON_HAMMER
            0x958A4A8Fu, // WEAPON_BAT
            0x440E4788u, // WEAPON_GOLFCLUB
            0x84BD7BFDu, // WEAPON_CROWBAR
            0x1B06D571u, // WEAPON_PISTOL
            0x5EF9FEC4u, // WEAPON_COMBATPISTOL
            0x22D8FE39u, // WEAPON_APPISTOL
            0x99AEEB3Bu, // WEAPON_PISTOL50
            0x13532244u, // WEAPON_MICROSMG
            0x2BE6766Bu, // WEAPON_SMG
            0xEFE7E2DFu, // WEAPON_ASSAULTSMG
            0xBFEFFF6Du, // WEAPON_ASSAULTRIFLE
            0x83BF0278u, // WEAPON_CARBINERIFLE
            0xAF113F99u, // WEAPON_ADVANCEDRIFLE
            0x9D07F764u, // WEAPON_MG
            0x7FD62962u, // WEAPON_COMBATMG
            0x1D073A89u, // WEAPON_PUMPSHOTGUN
            0x7846A318u, // WEAPON_SAWNOFFSHOTGUN
            0xE284C527u, // WEAPON_ASSAULTSHOTGUN
            0x9D61E50Fu, // WEAPON_BULLPUPSHOTGUN
            0x3656C8C1u, // WEAPON_STUNGUN
            0x05FC3C11u, // WEAPON_SNIPERRIFLE
            0x0C472FE2u, // WEAPON_HEAVYSNIPER
            0xA284510Bu, // WEAPON_GRENADELAUNCHER
            0x4DD2DC56u, // WEAPON_GRENADELAUNCHER_SMOKE
            0xB1CA77B1u, // WEAPON_RPG
            0x42BF8A85u, // WEAPON_MINIGUN
            0x93E220BDu, // WEAPON_GRENADE
            0x2C3731D9u, // WEAPON_STICKYBOMB
            0xFDBC8A50u, // WEAPON_SMOKEGRENADE
            0xA0973D5Eu, // WEAPON_BZGAS
            0x24B17070u, // WEAPON_MOLOTOV
            0x060EC506u, // WEAPON_FIREEXTINGUISHER
            0x34A67B97u, // WEAPON_PETROLCAN
            0xFDBADCEDu, // WEAPON_DIGISCANNER
            0xA720365Cu, // GADGET_NIGHTVISION
            0xFBAB5776u, // GADGET_PARACHUTE
            0x88C78EB7u, // WEAPON_BRIEFCASE
            0x01B79F17u, // WEAPON_BRIEFCASE_02
            0x23C9F95Cu, // WEAPON_BALL
            0x497FACC3u, // WEAPON_FLARE
            0xF9E6AA4Bu, // WEAPON_BOTTLE
            0xBFD21232u, // WEAPON_SNSPISTOL
            0xD205520Eu, // WEAPON_HEAVYPISTOL
            0x7F229F94u, // WEAPON_BULLPUPRIFLE
            0xC0A3098Du, // WEAPON_SPECIALCARBINE
            0x88374054u, // WEAPON_SNSPISTOL_MK2
            0x6A6C02E0u, // WEAPON_MARKSMANRIFLE_MK2
            0x555AF99Au, // WEAPON_PUMPSHOTGUN_MK2
            0x84D6FAFDu, // WEAPON_BULLPUPRIFLE_MK2
            0x969C3D67u, // WEAPON_SPECIALCARBINE_MK2
            0xF7F1E25Eu, // WEAPON_ACIDPACKAGE
            0x6589186Au, // WEAPON_CANDYCANE
            0xFEA23564u, // WEAPON_RAILGUNXM3
            0x1BC4FDB9u, // WEAPON_PISTOLXM3
            0xAF3696A1u, // WEAPON_RAYPISTOL
            0x476BF155u, // WEAPON_RAYCARBINE
            0xB62D1F67u, // WEAPON_RAYMINIGUN
            0x97EA20B8u, // WEAPON_DOUBLEACTION
            0x0787F0BBu, // WEAPON_SNOWBALL
            0xAB564B93u, // WEAPON_PROXMINE
            0x63AB0442u, // WEAPON_HOMINGLAUNCHER
            0xCB96392Fu, // WEAPON_REVOLVER_MK2
            0x61012683u, // WEAPON_GUSENBERG
            0x92A27487u, // WEAPON_DAGGER
            0x083839C4u, // WEAPON_VINTAGEPISTOL
            0xA89CB99Eu, // WEAPON_MUSKET
            0x7F7497E5u, // WEAPON_FIREWORK
            0xF9DCBF2Du, // WEAPON_HATCHET
            0x6D544C99u, // WEAPON_RAILGUN
            0x3AABBBAAu, // WEAPON_HEAVYSHOTGUN
            0xC734385Au, // WEAPON_MARKSMANRIFLE
            0x2B5EF5ECu, // WEAPON_CERAMICPISTOL
            0x9D1F17E6u, // WEAPON_MILITARYRIFLE
            0x05A96BA4u, // WEAPON_COMBATSHOTGUN
            0xBA536372u, // WEAPON_HAZARDCAN
            0x47757124u, // WEAPON_FLAREGUN
            0x57A4368Cu, // WEAPON_GADGETPISTOL
            0x917F6C8Cu, // WEAPON_NAVYREVOLVER
            0xD8DF3C3Cu, // WEAPON_KNUCKLE
            0x0A3D4D34u, // WEAPON_COMBATPDW
            0xDC4DB296u, // WEAPON_MARKSMANPISTOL
            0xEF951FBBu, // WEAPON_DBSHOTGUN
            0xDD5DF8D9u, // WEAPON_MACHETE
            0xDB1AA450u, // WEAPON_MACHINEPISTOL
            0x624FE830u, // WEAPON_COMPACTRIFLE
            0x8BB05FD7u, // WEAPON_FLASHLIGHT
            0xDFE37640u, // WEAPON_SWITCHBLADE
            0xC1B3C3D1u, // WEAPON_REVOLVER
            0x0781FE4Au, // WEAPON_COMPACTLAUNCHER
            0xBD248B55u, // WEAPON_MINISMG
            0x19044EE0u, // WEAPON_WRENCH
            0x12E82D3Du, // WEAPON_AUTOSHOTGUN
            0x94117305u, // WEAPON_POOLCUE
            0xCD274149u, // WEAPON_BATTLEAXE
            0xBA45E8B8u, // WEAPON_PIPEBOMB
            0xFAD1F1C9u, // WEAPON_CARBINERIFLE_MK2
            0xDBBD7280u, // WEAPON_COMBATMG_MK2
            0x78A97CD0u, // WEAPON_SMG_MK2
            0x394F415Cu, // WEAPON_ASSAULTRIFLE_MK2
            0x0A914799u, // WEAPON_HEAVYSNIPER_MK2
            0xBFE256D4u, // WEAPON_PISTOL_MK2
            0x3813FC08u, // WEAPON_STONE_HATCHET
            0xD1D5F52Bu, // WEAPON_TACTICALRIFLE
            0xDBA2E809u, // WEAPON_METALDETECTOR
            0x6E7DDDECu, // WEAPON_PRECISIONRIFLE
            0xC78D71B4u, // WEAPON_HEAVYRIFLE
            0x184140A1u, // WEAPON_FERTILIZERCAN
            0xDB26713Au, // WEAPON_EMPLAUNCHER
            0x45CD9CF3u, // WEAPON_STUNGUN_MP
            0x14E5AFD5u, // WEAPON_TECPISTOL
            0x03BF5575u, // WEAPON_SNOWLAUNCHER
            0x72B66B11u, // WEAPON_BATTLERIFLE
            0x1CF5FA48u, // WEAPON_HACKINGDEVICE
        };
        // These hashes are unavailable in the pinned GTA V build 1.0.2245.0.
        // Retain them for forward-compatible inventory parsing, but skip them in Story Mode.
        private static readonly HashSet<uint> UnavailableGiveAllWeaponHashes = new HashSet<uint>
        {
            0x184140A1u, 0x1BC4FDB9u, 0x45CD9CF3u, 0x6589186Au, 0x6E7DDDECu,
            0xC78D71B4u, 0xD1D5F52Bu, 0xDB26713Au, 0xDBA2E809u, 0xF7F1E25Eu, 0xFEA23564u
        };

        private static string WeaponInventoryPath
{
            get { return Path.Combine(ConfigManager.UserDataDirectoryPath, "WeaponInventory.json"); }
        }

        public void Initialize(UIMenu mainMenu, MenuPool menuPool)
        {
            LoadWeaponInventories();
            var weapMenu = menuPool.AddSubMenu(mainMenu, Localization.Get("General", "SubmenuWeapons", "Weapons & Ammo"));

            // Give all weapons, verify components, then prioritize extended magazines.
            var giveAll = new UIMenuItem(Localization.Get("Weapons", "GiveAllWeapons", "Get All Weapons"), Localization.Get("Weapons", "GiveAllWeaponsDesc", "Gives you all weapons"));
            giveAll.Activated += (sender, selected) =>
            {
                Ped player = Game.Player.Character;
                if (player == null || !player.Exists()) return;
                int grantedWeapons = 0;
                int attachedComponents = 0;
                int extendedMagazines = 0;
                int skippedUnsupportedWeapons = 0;
                HashSet<uint> weaponsToGrant = new HashSet<uint>(KnownWeaponHashes);
                foreach (WeaponHash weapon in Enum.GetValues(typeof(WeaponHash))) weaponsToGrant.Add((uint)weapon);
                foreach (uint weaponHash in weaponsToGrant)
                {
                    if (UnavailableGiveAllWeaponHashes.Contains(weaponHash) || !Function.Call<bool>((Hash)0x937C71165CF334B3, weaponHash))
                    {
                        skippedUnsupportedWeapons++;
                        continue;
                    }
                    try
                    {
                        player.Weapons.Give((WeaponHash)weaponHash, 9999, false, true);
                        if (!Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player.Handle, weaponHash, false))
                        {
                            DiagnosticsManager.LogWarning("Weapons", "Give All Weapons could not verify weapon " + weaponHash + ".");
                            continue;
                        }
                        grantedWeapons++;
                        List<uint> compatibleComponents = GetCompatibleWeaponComponents(weaponHash);
                        for (int i = 0; i < compatibleComponents.Count; i++)
                        {
                            uint componentHash = compatibleComponents[i];
                            try
                            {
                                if (Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON_COMPONENT, player.Handle, weaponHash, componentHash))
                                    continue;
                                Function.Call(Hash.GIVE_WEAPON_COMPONENT_TO_PED, player.Handle, weaponHash, componentHash);
                                if (Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON_COMPONENT, player.Handle, weaponHash, componentHash))
                                    attachedComponents++;
                            }
                            catch (Exception ex)
                            {
                                DiagnosticsManager.LogWarning("Weapons", "Attachment check failed for weapon " + weaponHash + ", component " + componentHash + ": " + ex.Message);
                            }
                        }
                        if (EnsurePreferredExtendedMagazine(player, weaponHash)) extendedMagazines++;
                    }
                    catch (Exception ex)
                    {
                        DiagnosticsManager.LogWarning("Weapons", "Could not grant weapon " + weaponHash + ": " + ex.Message);
                    }
                }
                DiagnosticsManager.LogInfo("Weapons", "Give All Weapons completed: " + grantedWeapons + " weapons, " + attachedComponents + " verified attachments, " + extendedMagazines + " verified extended magazines, " + skippedUnsupportedWeapons + " unsupported hashes skipped.");
                ConfigManager.Notify("~g~Weapons: " + grantedWeapons + " | Attachments: " + attachedComponents + " | Skipped: " + skippedUnsupportedWeapons);
            };
            weapMenu.AddItem(giveAll);

            // Remove All Weapons
            var removeAll = new UIMenuItem(Localization.Get("Weapons", "RemoveAllWeapons", "Remove All Weapons"), Localization.Get("Weapons", "RemoveAllWeaponsDesc", "Removes your inventory"));
            removeAll.Activated += (sender, selected) =>
            {
                Ped player;
                if (!PlayerStateService.TryGetCharacter(out player))
                {
                    ConfigManager.Notify("~y~Remove All Weapons unavailable: player not found.");
                    return;
                }
                player.Weapons.RemoveAll();
                ConfigManager.Notify("~y~All weapons removed.");
            };
            weapMenu.AddItem(removeAll);

            // Infinite Ammo
            var infAmmo = new UIMenuCheckboxItem(Localization.Get("Weapons", "InfiniteAmmo", "Infinite Ammo"), _infiniteAmmo, Localization.Get("Weapons", "InfiniteAmmoDesc", "Infinite ammo"));
            infAmmo.CheckboxEvent += (sender, state) =>
            {
                _infiniteAmmo = state;
                ConfigManager.SetBool("Weapons", "InfiniteAmmo", _infiniteAmmo);
                _lastAmmoRefreshTime = 0;
                _lastForcedReloadTime = 0;
            };
            weapMenu.AddItem(infAmmo);

            // Bottomless Clip (No reload)
            var clipItem = new UIMenuCheckboxItem(Localization.Get("Weapons", "InfiniteClip", "Infinite Clip (Never Reload)"), _infiniteClip, Localization.Get("Weapons", "InfiniteClipDesc", "Fire without changing magazines"));
            clipItem.CheckboxEvent += (sender, state) =>
            {
                _infiniteClip = state;

                ConfigManager.SetBool("Weapons", "InfiniteClip", _infiniteClip);
                Ped player = Game.Player.Character;
                if (player != null && player.Exists())
                {
                    TrackAffectedWeaponPed(player);
                    Function.Call(Hash.SET_PED_INFINITE_AMMO_CLIP, player.Handle, _infiniteClip);
                }
            };
            weapMenu.AddItem(clipItem);
            if (_infiniteClip)
            {
                Ped currentPlayer = Game.Player.Character;
                if (currentPlayer != null && currentPlayer.Exists())
                    Function.Call(Hash.SET_PED_INFINITE_AMMO_CLIP, currentPlayer.Handle, true);
            }

            // Teleport Gun
            var teleGunItem = new UIMenuCheckboxItem(Localization.Get("Weapons", "TeleportGun", "Teleport Gun"), _teleportGun, Localization.Get("Weapons", "TeleportGunDesc", "Teleports the player to the shot impact"));
            teleGunItem.CheckboxEvent += (sender, state) => { _teleportGun = state;
 ConfigManager.SetBool("Weapons", "TeleportGun", _teleportGun); };
            weapMenu.AddItem(teleGunItem);

            // Force Gun
            var forceGunItem = new UIMenuCheckboxItem(Localization.Get("Weapons", "ForceGun", "Force / Gravity Gun"), _forceGun, Localization.Get("Weapons", "ForceGunDesc", "Pushes vehicles and people hit by the shot"));
            forceGunItem.CheckboxEvent += (sender, state) => { _forceGun = state;
 ConfigManager.SetBool("Weapons", "ForceGun", _forceGun); };
            weapMenu.AddItem(forceGunItem);

            // RPG Ammo
            var rpgAmmoItem = new UIMenuCheckboxItem(Localization.Get("Weapons", "RpgAmmo", "RPG Ammo (Real Explosive Rounds)"), _rpgAmmo, Localization.Get("Weapons", "RpgAmmoDesc", "Each shot causes a missile explosion"));
            rpgAmmoItem.CheckboxEvent += (sender, state) => { _rpgAmmo = state;
 ConfigManager.SetBool("Weapons", "RpgAmmo", _rpgAmmo); };
            weapMenu.AddItem(rpgAmmoItem);

            // Explosive Ammo
            var expAmmo = new UIMenuCheckboxItem(Localization.Get("Weapons", "ExplosiveAmmo", "Explosive Ammo"), _explosiveAmmo, Localization.Get("Weapons", "ExplosiveAmmoDesc", "Shots explode"));
            expAmmo.CheckboxEvent += (sender, state) => { _explosiveAmmo = state;
 ConfigManager.SetBool("Weapons", "ExplosiveAmmo", _explosiveAmmo); };
            weapMenu.AddItem(expAmmo);

            // Fire Ammo
            var fireAmmo = new UIMenuCheckboxItem(Localization.Get("Weapons", "FireAmmo", "Incendiary Ammo"), _fireAmmo, Localization.Get("Weapons", "FireAmmoDesc", "Shots set targets on fire"));
            fireAmmo.CheckboxEvent += (sender, state) => { _fireAmmo = state;
 ConfigManager.SetBool("Weapons", "FireAmmo", _fireAmmo); };
            weapMenu.AddItem(fireAmmo);

            // Super Damage
            var superDmg = new UIMenuCheckboxItem(Localization.Get("Weapons", "SuperDamage", "Super Damage (One-Hit Kill)"), _superDamage, Localization.Get("Weapons", "SuperDamageDesc", "Kills in one shot"));
            superDmg.CheckboxEvent += (sender, state) =>
            {
                _superDamage = state;
                ConfigManager.SetBool("Weapons", "SuperDamage", _superDamage);
                Function.Call(Hash.SET_PLAYER_WEAPON_DAMAGE_MODIFIER, Game.Player.Handle, _superDamage ? 100.0f : 1.0f);
            };
            weapMenu.AddItem(superDmg);
            if (_superDamage)
                Function.Call(Hash.SET_PLAYER_WEAPON_DAMAGE_MODIFIER, Game.Player.Handle, 100.0f);

            var antiRecoilItem = new UIMenuCheckboxItem(
                Localization.Get("Weapons", "AntiRecoil", "Anti-Recoil"),
                _antiRecoil,
                Localization.Get("Weapons", "AntiRecoilDesc", "Suppresses weapon camera kick while firing; does not change bullet spread."));
            antiRecoilItem.CheckboxEvent += (sender, state) =>
            {
                _antiRecoil = state;
                ConfigManager.SetBool("Weapons", "AntiRecoil", _antiRecoil);
                if (_antiRecoil) Function.Call(Hash.STOP_GAMEPLAY_CAM_SHAKING, true);
            };
            weapMenu.AddItem(antiRecoilItem);

            var fireRateItem = new UIMenuCheckboxItem(
                Localization.Get("Weapons", "IncreasedFireRate", "Increased Fire Rate"),
                _increasedFireRate,
                Localization.Get("Weapons", "IncreasedFireRateDesc", "Raises the player's weapon shooting rate."));
            fireRateItem.CheckboxEvent += (sender, state) =>
            {
                _increasedFireRate = state;
                ConfigManager.SetBool("Weapons", "IncreasedFireRate", _increasedFireRate);
                Ped current = Game.Player.Character;
                if (current != null && current.Exists())
                    ApplyFireRateBoost(current);
            };
            weapMenu.AddItem(fireRateItem);

            var recommendedAttachmentsItem = new UIMenuCheckboxItem(
                Localization.Get("Weapons", "RecommendedAttachments", "Auto Recommended Attachments"),
                _recommendedAttachments,
                Localization.Get("Weapons", "RecommendedAttachmentsDesc", "Automatically add recommended scopes and suppressors to compatible weapons."));
            recommendedAttachmentsItem.CheckboxEvent += (sender, state) =>
            {
                _recommendedAttachments = state;
                ConfigManager.SetBool("Weapons", "RecommendedAttachments", _recommendedAttachments);
                _lastRecommendedAttachmentWeaponHash = 0;
                _lastRecommendedAttachmentPedHandle = 0;
            };
            weapMenu.AddItem(recommendedAttachmentsItem);
        }

        private static void EnsureInventoryModelHashes()
        {
            if (_inventoryModelHashesInitialized) return;
            _michaelInventoryModelHash = Function.Call<int>(Hash.GET_HASH_KEY, "player_zero");
            _franklinInventoryModelHash = Function.Call<int>(Hash.GET_HASH_KEY, "player_one");
            _trevorInventoryModelHash = Function.Call<int>(Hash.GET_HASH_KEY, "player_two");
            _inventoryModelHashesInitialized = true;
        }

        private static string GetInventorySlot(int modelHash)
        {
            EnsureInventoryModelHashes();
            if (modelHash == _michaelInventoryModelHash) return "SP0";
            if (modelHash == _franklinInventoryModelHash) return "SP1";
            if (modelHash == _trevorInventoryModelHash) return "SP2";
            return null;
        }

        private void LoadWeaponInventories()
        {
            if (_inventoryFileLoaded) return;

            bool inventoryFilesFound = false;
            try
            {
                string directory = Path.GetDirectoryName(WeaponInventoryPath);
                if (!Directory.Exists(directory)) Directory.CreateDirectory(directory);

                string backupPath = WeaponInventoryPath + ".bak";
                inventoryFilesFound = File.Exists(WeaponInventoryPath) || File.Exists(backupPath);
                string[] candidates = new string[] { WeaponInventoryPath, backupPath };
                for (int candidateIndex = 0; candidateIndex < candidates.Length; candidateIndex++)
                {
                    string candidate = candidates[candidateIndex];
                    if (!File.Exists(candidate)) continue;

                    try
                    {
                        string json = File.ReadAllText(candidate);
                        var loaded = new JavaScriptSerializer().Deserialize<Dictionary<string, WeaponInventoryData>>(json);
                        if (loaded == null) continue;

                        _savedInventories.Clear();
                        foreach (var pair in loaded)
                        {
                            if (pair.Value == null ||
                                (pair.Key != "SP0" && pair.Key != "SP1" && pair.Key != "SP2"))
                                continue;

                            if (pair.Value.Weapons == null)
                                pair.Value.Weapons = new List<WeaponInventoryEntry>();
                            for (int i = 0; i < pair.Value.Weapons.Count; i++)
                            {
                                if (pair.Value.Weapons[i] != null && pair.Value.Weapons[i].Components == null)
                                    pair.Value.Weapons[i].Components = new List<uint>();
                                if (pair.Value.Weapons[i] != null && pair.Value.Weapons[i].ComponentTints == null)
                                    pair.Value.Weapons[i].ComponentTints = new List<WeaponComponentTintEntry>();
                            }
                            _savedInventories[pair.Key] = pair.Value;
                        }

                        _lastInventoryJson = json;
                        if (candidateIndex == 1)
                        {
                            // A valid backup remains usable in memory even if restoring the primary fails.
                            try
                            {
                                if (File.Exists(WeaponInventoryPath))
                                {
                                    string corruptPath = WeaponInventoryPath + ".corrupt-" +
                                        DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
                                    File.Copy(WeaponInventoryPath, corruptPath, false);
                                }
                                File.Copy(candidate, WeaponInventoryPath, true);
                            }
                            catch (Exception ex)
                            {
                                _inventoryStorageRecoveryRequired = true;
                                DiagnosticsManager.LogException("Weapons.InventoryBackupRestore", ex);
                            }
                        }
                        return;
                    }
                    catch
                    {
                        // Try the backup if the primary is damaged or incompatible.
                    }
                }

                if (inventoryFilesFound)
                {
                    // Do not replace unreadable inventory files with a fresh snapshot automatically.
                    _inventoryStorageRecoveryRequired = true;
                    DiagnosticsManager.LogWarning("Weapons",
                        "Weapon inventory files are unreadable; automatic writes are disabled to preserve them.");
                    ConfigManager.Notify("~r~Weapon inventory data is damaged. Original files have been preserved.");
                }
            }
            catch (Exception ex)
            {
                _savedInventories.Clear();
                _lastInventoryJson = string.Empty;
                _inventoryStorageRecoveryRequired = inventoryFilesFound;
                DiagnosticsManager.LogException("Weapons.InventoryLoad", ex);
                if (_inventoryStorageRecoveryRequired)
                    ConfigManager.Notify("~r~Weapon inventory could not be recovered. Original files have been preserved.");
            }
            finally
            {
                _inventoryFileLoaded = true;
            }
        }

        private bool SaveWeaponInventories()
        {
            if (_inventoryStorageRecoveryRequired) return false;
            try
            {
                string json = new JavaScriptSerializer().Serialize(_savedInventories);
                if (string.Equals(json, _lastInventoryJson, StringComparison.Ordinal)) return true;

                string directory = Path.GetDirectoryName(WeaponInventoryPath);
                if (!Directory.Exists(directory)) Directory.CreateDirectory(directory);
                string tempPath = WeaponInventoryPath + ".tmp";
                File.WriteAllText(tempPath, json);
                if (File.Exists(WeaponInventoryPath))
                {
                    string backupPath = WeaponInventoryPath + ".bak";
                    if (File.Exists(backupPath)) File.Delete(backupPath);
                    File.Replace(tempPath, WeaponInventoryPath, backupPath);
                }
                else
                {
                    File.Move(tempPath, WeaponInventoryPath);
                }
                _lastInventoryJson = json;
                return true;
            }
            catch
            {
                try
                {
                    string tempPath = WeaponInventoryPath + ".tmp";
                    if (File.Exists(tempPath)) File.Delete(tempPath);
                }
                catch { }
                return false;
            }
        }

        private static List<uint> GetCompatibleWeaponComponents(uint weaponHash)
        {
            List<uint> components;
            if (CompatibleWeaponComponentsCache.TryGetValue(weaponHash, out components))
                return components;

            components = new List<uint>();
            HashSet<uint> seen = new HashSet<uint>();
            foreach (object value in Enum.GetValues(typeof(WeaponComponent)))
            {
                uint componentHash = unchecked((uint)Convert.ToInt64(value));
                if (componentHash == 0 || !seen.Add(componentHash)) continue;
                if (Function.Call<bool>(Hash.DOES_WEAPON_TAKE_WEAPON_COMPONENT,
                    weaponHash, componentHash))
                    components.Add(componentHash);
            }

            // Supplement the older SHVDN2 enum with game-resolved magazine hashes.
            for (int i = 0; i < PreferredExtendedMagazineComponentNames.Length; i++)
            {
                uint componentHash = Function.Call<uint>(Hash.GET_HASH_KEY, PreferredExtendedMagazineComponentNames[i]);
                if (componentHash == 0 || !seen.Add(componentHash)) continue;
                if (Function.Call<bool>(Hash.DOES_WEAPON_TAKE_WEAPON_COMPONENT, weaponHash, componentHash))
                    components.Add(componentHash);
            }

            CompatibleWeaponComponentsCache[weaponHash] = components;
            return components;
        }

        private static bool EnsurePreferredExtendedMagazine(Ped player, uint weaponHash)
        {
            if (player == null || !player.Exists() || weaponHash == 0) return false;
            for (int i = 0; i < PreferredExtendedMagazineComponentNames.Length; i++)
            {
                string componentName = PreferredExtendedMagazineComponentNames[i];
                uint componentHash = Function.Call<uint>(Hash.GET_HASH_KEY, componentName);
                if (componentHash == 0 || !Function.Call<bool>(Hash.DOES_WEAPON_TAKE_WEAPON_COMPONENT, weaponHash, componentHash))
                    continue;
                if (!Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON_COMPONENT, player.Handle, weaponHash, componentHash))
                    Function.Call(Hash.GIVE_WEAPON_COMPONENT_TO_PED, player.Handle, weaponHash, componentHash);
                bool installed = Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON_COMPONENT, player.Handle, weaponHash, componentHash);
                if (installed)
                {
                    DiagnosticsManager.LogInfo("Weapons", "Verified extended magazine " + componentName + " on weapon " + weaponHash + ".");
                    return true;
                }
                DiagnosticsManager.LogWarning("Weapons", "Game did not install extended magazine " + componentName + " on weapon " + weaponHash + ".");
            }
            return false;
        }

        private WeaponInventoryData CaptureWeaponInventory(Ped player)
        {
            WeaponInventoryData snapshot = new WeaponInventoryData();
            snapshot.SelectedWeapon = Function.Call<uint>(Hash.GET_SELECTED_PED_WEAPON, player.Handle);
            HashSet<uint> seenWeapons = new HashSet<uint>();
            HashSet<uint> weaponHashesToCapture = new HashSet<uint>(KnownWeaponHashes);
            // Capture every weapon known to this SHVDN2 build as well as DLC hashes
            // maintained locally. Otherwise an owned, non-selected enum weapon can
            // disappear when Story Mode swaps protagonists.
            foreach (WeaponHash weapon in Enum.GetValues(typeof(WeaponHash)))
                weaponHashesToCapture.Add((uint)weapon);
            // Include an unknown DLC weapon when it is currently selected.
            if (snapshot.SelectedWeapon != 0)
                weaponHashesToCapture.Add(snapshot.SelectedWeapon);
            foreach (uint weaponHash in weaponHashesToCapture)
            {
                if (weaponHash == 0 || !seenWeapons.Add(weaponHash)) continue;
                if (!Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player.Handle, weaponHash, false))
                    continue;

                WeaponInventoryEntry entry = new WeaponInventoryEntry();
                entry.WeaponHash = weaponHash;
                entry.Ammo = Function.Call<int>(Hash.GET_AMMO_IN_PED_WEAPON, player.Handle, weaponHash);
                entry.Tint = Function.Call<int>(Hash.GET_PED_WEAPON_TINT_INDEX, player.Handle, weaponHash);

                // Cache compatible component hashes per weapon so the periodic snapshots
                // only probe attachments that this weapon can actually use.
                List<uint> compatibleComponents = GetCompatibleWeaponComponents(weaponHash);
                for (int componentIndex = 0; componentIndex < compatibleComponents.Count; componentIndex++)
                {
                    uint componentHash = compatibleComponents[componentIndex];
                    if (!Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON_COMPONENT,
                        player.Handle, weaponHash, componentHash))
                        continue;

                    entry.Components.Add(componentHash);
                    int componentTint = Function.Call<int>((Hash)0xF0A60040BE558F2D,
                        player.Handle, weaponHash, componentHash);
                    if (componentTint >= 0)
                    {
                        entry.ComponentTints.Add(new WeaponComponentTintEntry
                        {
                            ComponentHash = componentHash,
                            Tint = componentTint
                        });
                    }
                }

                // Read the clip only after recording the installed magazine component.
                using (OutputArgument clip = new OutputArgument())
                {
                    entry.ClipAmmo = Function.Call<bool>(Hash.GET_AMMO_IN_CLIP,
                        player.Handle, weaponHash, clip) ? clip.GetResult<int>() : -1;
                }

                snapshot.Weapons.Add(entry);
            }
            return snapshot;
        }

        private void EnsureRecommendedWeaponComponents(Ped player, uint weaponHash)
        {
            if (player == null || !player.Exists() || weaponHash == 0) return;
            uint heavySniper = Function.Call<uint>(Hash.GET_HASH_KEY, "WEAPON_HEAVYSNIPER");
            uint heavySniperMk2 = Function.Call<uint>(Hash.GET_HASH_KEY, "WEAPON_HEAVYSNIPER_MK2");
            bool isHeavySniper = weaponHash == heavySniper;
            bool isHeavySniperMk2 = weaponHash == heavySniperMk2;
            if (!isHeavySniper && !isHeavySniperMk2) return;

            // The base Heavy Sniper has no suppressor slot; Mk II supports the SR suppressor.
            List<string> recommendedComponents = new List<string> { "COMPONENT_AT_SCOPE_MAX" };
            if (isHeavySniperMk2) recommendedComponents.Add("COMPONENT_AT_SR_SUPP_03");
            for (int i = 0; i < recommendedComponents.Count; i++)
            {
                uint componentHash = Function.Call<uint>(Hash.GET_HASH_KEY, recommendedComponents[i]);
                if (componentHash == 0 || !Function.Call<bool>(Hash.DOES_WEAPON_TAKE_WEAPON_COMPONENT, weaponHash, componentHash))
                    continue;
                if (Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON_COMPONENT, player.Handle, weaponHash, componentHash))
                    continue;
                Function.Call(Hash.GIVE_WEAPON_COMPONENT_TO_PED, player.Handle, weaponHash, componentHash);
                if (Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON_COMPONENT, player.Handle, weaponHash, componentHash))
                    DiagnosticsManager.LogInfo("Weapons", "Applied supported recommended attachment " + recommendedComponents[i] + " to weapon " + weaponHash + ".");
                else
                    DiagnosticsManager.LogWarning("Weapons", "Game rejected recommended attachment " + recommendedComponents[i] + " for weapon " + weaponHash + ".");
            }
        }

        private void RestoreWeaponInventory(Ped player, WeaponInventoryData snapshot)
        {
            if (snapshot == null || snapshot.Weapons == null) return;
            for (int i = 0; i < snapshot.Weapons.Count; i++)
            {
                WeaponInventoryEntry entry = snapshot.Weapons[i];
                if (entry == null || entry.WeaponHash == 0) continue;
                uint weaponHash = entry.WeaponHash;
                bool hasWeapon = Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON,
                    player.Handle, weaponHash, false);
                if (!hasWeapon)
                {
                    Function.Call(Hash.GIVE_WEAPON_TO_PED, player.Handle, weaponHash,
                        Math.Max(0, entry.Ammo), false, false);
                    hasWeapon = Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON,
                        player.Handle, weaponHash, false);
                }
                if (!hasWeapon) continue;

                // Restore the magazine and every other attachment before touching clip ammo.
                if (entry.Components != null)
                {
                    for (int componentIndex = 0; componentIndex < entry.Components.Count; componentIndex++)
                    {
                        uint componentHash = entry.Components[componentIndex];
                        if (componentHash == 0 ||
                            !Function.Call<bool>(Hash.DOES_WEAPON_TAKE_WEAPON_COMPONENT,
                                weaponHash, componentHash))
                            continue;

                        if (!Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON_COMPONENT,
                            player.Handle, weaponHash, componentHash))
                        {
                            Function.Call(Hash.GIVE_WEAPON_COMPONENT_TO_PED,
                                player.Handle, weaponHash, componentHash);
                        }
                    }
                }

                Function.Call(Hash.SET_PED_WEAPON_TINT_INDEX,
                    player.Handle, weaponHash, entry.Tint);

                if (entry.ComponentTints != null)
                {
                    for (int tintIndex = 0; tintIndex < entry.ComponentTints.Count; tintIndex++)
                    {
                        WeaponComponentTintEntry componentTint = entry.ComponentTints[tintIndex];
                        if (componentTint == null || componentTint.ComponentHash == 0 ||
                            !Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON_COMPONENT,
                                player.Handle, weaponHash, componentTint.ComponentHash))
                            continue;

                        Function.Call((Hash)0x9FE5633880ECD8ED, player.Handle, weaponHash,
                            componentTint.ComponentHash, componentTint.Tint);
                    }
                }

                // The magazine is now installed, so the game sees its expanded clip capacity.
                int currentAmmo = Function.Call<int>(Hash.GET_AMMO_IN_PED_WEAPON,
                    player.Handle, weaponHash);
                if (entry.Ammo > currentAmmo)
                    Function.Call(Hash.SET_PED_AMMO, player.Handle, weaponHash, entry.Ammo, false);

                uint ammoType = Function.Call<uint>((Hash)0x7FEAD38B326B9F74,
                    player.Handle, weaponHash);
                if (ammoType != 0 &&
                    entry.Ammo > Function.Call<int>(Hash.GET_PED_AMMO_BY_TYPE, player.Handle, ammoType))
                    Function.Call(Hash.SET_PED_AMMO_BY_TYPE, player.Handle, ammoType, entry.Ammo);

                if (entry.ClipAmmo >= 0)
                    Function.Call(Hash.SET_AMMO_IN_CLIP, player.Handle, weaponHash, entry.ClipAmmo);
            }

            if (snapshot.SelectedWeapon != 0 &&
                Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON,
                    player.Handle, snapshot.SelectedWeapon, false))
                Function.Call(Hash.SET_CURRENT_PED_WEAPON,
                    player.Handle, snapshot.SelectedWeapon, true);
        }

        private void MaintainStoryModeWeaponInventory(Ped player, int now)
        {
            if (!_inventoryFileLoaded) LoadWeaponInventories();
            int modelHash = Function.Call<int>(Hash.GET_ENTITY_MODEL, player.Handle);
            string slot = GetInventorySlot(modelHash);
            if (slot == null) return;

            if (player.Handle != _lastInventoryPedHandle || modelHash != _lastInventoryModelHash)
            {
                _lastInventoryPedHandle = player.Handle;
                _lastInventoryModelHash = modelHash;
                _inventoryRestorePending = true;
                _restoreInventoryAt = now + 2500;
                _lastInventorySnapshotTime = now;
            }

            if (_inventoryRestorePending && now >= _restoreInventoryAt)
            {
                WeaponInventoryData saved;
                if (_savedInventories.TryGetValue(slot, out saved))
                    RestoreWeaponInventory(player, saved);
                _inventoryRestorePending = false;
                _lastInventorySnapshotTime = now;
                return;
            }

            if (!_inventoryRestorePending && now - _lastInventorySnapshotTime >= 2500)
            {
                _lastInventorySnapshotTime = now;
                _savedInventories[slot] = CaptureWeaponInventory(player);
                if (SaveWeaponInventories())
                    _inventorySaveErrorNotified = false;
                else if (!_inventorySaveErrorNotified)
                {
                    _inventorySaveErrorNotified = true;
                    ConfigManager.Notify("~r~Weapon inventory could not be saved. Check Documents\\AvernesTreiner.");
                }
            }
        }

        public void OnAborted()
        {
            Ped currentPlayer;
            if (PlayerStateService.TryGetCharacter(out currentPlayer))
                TrackAffectedWeaponPed(currentPlayer);

            foreach (int pedHandle in _affectedWeaponPedHandles)
            {
                try
                {
                    if (!Function.Call<bool>(Hash.DOES_ENTITY_EXIST, pedHandle)) continue;
                    int expectedModelHash;
                    if (!_affectedWeaponPedModelHashes.TryGetValue(pedHandle, out expectedModelHash) ||
                        expectedModelHash == 0 ||
                        Function.Call<int>(Hash.GET_ENTITY_MODEL, pedHandle) != expectedModelHash)
                        continue;
                    // A recycled handle must never receive cleanup intended for a previous protagonist.
                    Function.Call(Hash.SET_PED_INFINITE_AMMO_CLIP, pedHandle, false);
                    Function.Call((Hash)0x614DA022990752DC, pedHandle, 100);
                }
                catch (Exception ex)
                {
                    DiagnosticsManager.LogException("Weapons.AbortPed." + pedHandle, ex);
                }
            }

            try { Function.Call(Hash.SET_PLAYER_WEAPON_DAMAGE_MODIFIER, Game.Player.Handle, 1.0f); }
            catch (Exception ex) { DiagnosticsManager.LogException("Weapons.AbortDamageModifier", ex); }

            _affectedWeaponPedHandles.Clear();
            _affectedWeaponPedModelHashes.Clear();
            _lastWeaponPedHandle = 0;
            _lastClipRefreshTime = 0;
            _lastAmmoRefreshTime = 0;
            _lastRecommendedAttachmentWeaponHash = 0;
            _lastRecommendedAttachmentPedHandle = 0;
        }

        public void ReloadSettings()
        {
            _infiniteAmmo = ConfigManager.GetBool("Weapons", "InfiniteAmmo", false);
            _explosiveAmmo = ConfigManager.GetBool("Weapons", "ExplosiveAmmo", false);
            _fireAmmo = ConfigManager.GetBool("Weapons", "FireAmmo", false);
            _superDamage = ConfigManager.GetBool("Weapons", "SuperDamage", false);
            try { Function.Call(Hash.SET_PLAYER_WEAPON_DAMAGE_MODIFIER, Game.Player.Handle, _superDamage ? 100.0f : 1.0f); }
            catch (Exception ex) { DiagnosticsManager.LogException("Weapons.ReloadDamageModifier", ex); }
            _teleportGun = ConfigManager.GetBool("Weapons", "TeleportGun", false);
            _forceGun = ConfigManager.GetBool("Weapons", "ForceGun", false);
            _rpgAmmo = ConfigManager.GetBool("Weapons", "RpgAmmo", false);
            _infiniteClip = ConfigManager.GetBool("Weapons", "InfiniteClip", false);
            _antiRecoil = ConfigManager.GetBool("Weapons", "AntiRecoil", false);
            _increasedFireRate = ConfigManager.GetBool("Weapons", "IncreasedFireRate", false);
            _recommendedAttachments = ConfigManager.GetBool("Weapons", "RecommendedAttachments", true);
            Ped current;
            if (PlayerStateService.TryGetCharacter(out current))
            {
                // ReloadSettings must apply both enabled and disabled ped-scoped states immediately.
                TrackAffectedWeaponPed(current);
                Function.Call(Hash.SET_PED_INFINITE_AMMO_CLIP, current.Handle, _infiniteClip);
                ApplyFireRateBoost(current);
                _lastWeaponPedHandle = current.Handle;
                _lastClipRefreshTime = Game.GameTime;
            }
            _lastAmmoRefreshTime = 0;
            _lastForcedReloadTime = 0;
        }

        private void TrackAffectedWeaponPed(Ped ped)
        {
            if (ped == null || !ped.Exists()) return;
            int modelHash = Function.Call<int>(Hash.GET_ENTITY_MODEL, ped.Handle);
            if (modelHash == 0) return;
            _affectedWeaponPedHandles.Add(ped.Handle);
            _affectedWeaponPedModelHashes[ped.Handle] = modelHash;
        }

        private void ApplyFireRateBoost(Ped player)
        {
            if (player == null || !player.Exists()) return;
            TrackAffectedWeaponPed(player);
            Function.Call((Hash)0x614DA022990752DC, player.Handle, _increasedFireRate ? 1000 : 100);
        }

        private void RefreshInfiniteAmmoForCurrentWeapon(Ped player, int now)
        {
            uint weaponHash = Function.Call<uint>(Hash.GET_SELECTED_PED_WEAPON, player.Handle);
            if (weaponHash == 0) return;

            // Mk II magazines use the currently selected ammo-type hash, not the
            // weapon's default ammo pool. This also works for ordinary weapons.
            // GET_PED_AMMO_TYPE_FROM_WEAPON (native hash used because SHVDN2 2.10.13 omits its enum member).
            uint ammoTypeHash = Function.Call<uint>((Hash)0x7FEAD38B326B9F74, player.Handle, weaponHash);
            if (ammoTypeHash == 0) return;

            int maxAmmo = 0;
            using (OutputArgument maxAmmoArg = new OutputArgument())
            {
                // GET_MAX_AMMO_BY_TYPE(Ped, Hash, int*) is available in GTA V
                // build 1.0.2245.0; use its native hash for SHVDN2 compatibility.
                bool hasMaxAmmo = Function.Call<bool>((Hash)0x585847C5E4E11709, player.Handle, ammoTypeHash, maxAmmoArg);
                if (hasMaxAmmo) maxAmmo = maxAmmoArg.GetResult<int>();
            }
            if (maxAmmo <= 0) maxAmmo = 9999;

            int currentAmmo = Function.Call<int>(Hash.GET_PED_AMMO_BY_TYPE, player.Handle, ammoTypeHash);
            if (currentAmmo < maxAmmo)
            {
                // ADD creates the ammo-type pool when it does not exist yet;
                // SET then keeps an existing pool at its supported maximum.
                if (currentAmmo <= 0)
                    Function.Call((Hash)0x2472622CE1F2D45F, player.Handle, ammoTypeHash, maxAmmo); // ADD_PED_AMMO_BY_TYPE
                else
                    Function.Call(Hash.SET_PED_AMMO_BY_TYPE, player.Handle, ammoTypeHash, maxAmmo);
            }

            // Mk II clip counts cannot reliably be repaired by setting the clip
            // directly. Force a real reload and complete it immediately instead.
            if (!_infiniteClip && now - _lastForcedReloadTime >= 1000 &&
                !Function.Call<bool>(Hash.IS_PED_RELOADING, player.Handle))
            {
                using (OutputArgument clipAmmoArg = new OutputArgument())
                {
                    bool hasClipAmmo = Function.Call<bool>(Hash.GET_AMMO_IN_CLIP, player.Handle, weaponHash, clipAmmoArg);
                    if (hasClipAmmo && clipAmmoArg.GetResult<int>() <= 0)
                    {
                        _lastForcedReloadTime = now;
                        if (Function.Call<bool>(Hash.MAKE_PED_RELOAD, player.Handle))
                            Function.Call((Hash)0x8C0D57EA686FAD87, player.Handle); // REFILL_AMMO_INSTANTLY
                    }
                }
            }
        }

        public void OnTick()
        {
            Ped player;
            if (!PlayerStateService.TryGetCharacter(out player)) return;
            MaintainStoryModeWeaponInventory(player, Game.GameTime);

            uint selectedWeaponHash = Function.Call<uint>(Hash.GET_SELECTED_PED_WEAPON, player.Handle);
            if (_recommendedAttachments &&
                (selectedWeaponHash != _lastRecommendedAttachmentWeaponHash ||
                 player.Handle != _lastRecommendedAttachmentPedHandle))
            {
                _lastRecommendedAttachmentWeaponHash = selectedWeaponHash;
                _lastRecommendedAttachmentPedHandle = player.Handle;
                EnsureRecommendedWeaponComponents(player, selectedWeaponHash);
            }
            else if (!_recommendedAttachments)
            {
                _lastRecommendedAttachmentWeaponHash = 0;
                _lastRecommendedAttachmentPedHandle = 0;
            }

            bool needsUpdate = _infiniteAmmo || _infiniteClip || _explosiveAmmo || _fireAmmo || _superDamage ||
                               _teleportGun || _forceGun || _rpgAmmo || _antiRecoil || _increasedFireRate;
            if (!needsUpdate) return;

            int now = Game.GameTime;
            bool characterChanged = player.Handle != _lastWeaponPedHandle;
            if (characterChanged)
            {
                _lastWeaponPedHandle = player.Handle;
                // Player-specific weapon flags are not inherited when Story Mode swaps characters.
                Function.Call(Hash.SET_PED_INFINITE_AMMO_CLIP, player.Handle, _infiniteClip);
                ApplyFireRateBoost(player);
                _lastClipRefreshTime = now;
                _lastAmmoRefreshTime = 0;
            }
            else if (_infiniteClip && now - _lastClipRefreshTime >= 500)
            {
                Function.Call(Hash.SET_PED_INFINITE_AMMO_CLIP, player.Handle, true);
                _lastClipRefreshTime = now;
            }

            // Fire-rate state is applied on toggle, settings reload and protagonist change.
            // Reissuing the same ped native every frame adds cost without changing the state.

            if (_infiniteAmmo && (characterChanged || now - _lastAmmoRefreshTime >= 150))
            {
                _lastAmmoRefreshTime = now;
                RefreshInfiniteAmmoForCurrentWeapon(player, now);
            }

            // Suppress the gameplay camera kick only while a shot is being fired.
            if (_antiRecoil && player.IsShooting)
                Function.Call(Hash.STOP_GAMEPLAY_CAM_SHAKING, true);

            // These natives are frame-scoped and must remain in the frame tick.
            if (_explosiveAmmo) Game.Player.SetExplosiveAmmoThisFrame();
            if (_fireAmmo) Game.Player.SetFireAmmoThisFrame();

            // Avoid querying the impact coordinate unless a shot-triggered feature is enabled.
            if ((_teleportGun || _forceGun || _rpgAmmo) && player.IsShooting)
            {
                using (OutputArgument outCoord = new OutputArgument())
                {
                    bool hit = Function.Call<bool>(Hash.GET_PED_LAST_WEAPON_IMPACT_COORD, player.Handle, outCoord);
                    if (hit)
                    {
                        Vector3 hitPos = outCoord.GetResult<Vector3>();
                        if (hitPos != Vector3.Zero)
                        {
                            if (_teleportGun) player.Position = hitPos + new Vector3(0, 0, 1.0f);
                            if (_forceGun) World.AddExplosion(hitPos, ExplosionType.Extinguisher, 6.0f, 0.0f, false, true);
                            if (_rpgAmmo) World.AddExplosion(hitPos, ExplosionType.GrenadeL, 3.5f, 1.0f, true, false);
                        }
                    }
                }
            }
        }
    }

    public class WeaponInventoryData
    {
        public uint SelectedWeapon { get; set; }
        public List<WeaponInventoryEntry> Weapons { get; set; }

        public WeaponInventoryData()
        {
            Weapons = new List<WeaponInventoryEntry>();
        }
    }

    public class WeaponInventoryEntry
    {
        public uint WeaponHash { get; set; }
        public int Ammo { get; set; }
        public int ClipAmmo { get; set; }
        public int Tint { get; set; }
        public List<uint> Components { get; set; }
        public List<WeaponComponentTintEntry> ComponentTints { get; set; }

        public WeaponInventoryEntry()
        {
            Components = new List<uint>();
            ComponentTints = new List<WeaponComponentTintEntry>();
        }
    }

    public class WeaponComponentTintEntry
    {
        public uint ComponentHash { get; set; }
        public int Tint { get; set; }
    }
}

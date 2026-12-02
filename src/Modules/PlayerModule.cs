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
using System.Globalization;

namespace AvernesTreiner.Modules
{
    public class PlayerModule : IAvernesModule, IAvernesAbortableModule
    {
        public string Name { get { return "Player"; } }

        private static bool _isGodModeActive = ConfigManager.GetBool("Player", "GodMode", false);
        public static bool IsGodModeActive { get { return _isGodModeActive; } }
        private bool _neverWanted = ConfigManager.GetBool("Player", "NeverWanted", false);
        private bool _superJump = ConfigManager.GetBool("Player", "SuperJump", false);
        private bool _fastRun = ConfigManager.GetBool("Player", "FastRun", false);
        private bool _fastSwim = ConfigManager.GetBool("Player", "FastSwim", false);
        private bool _unlimitedStamina = ConfigManager.GetBool("Player", "UnlimitedStamina", false);
        private bool _unlimitedOxygen = ConfigManager.GetBool("Player", "UnlimitedOxygen", false);
        private bool _infiniteSpecialAbility = ConfigManager.GetBool("Player", "InfiniteSpecialAbility", false);
        private bool _maxStatsEnabled = ConfigManager.GetBool("Player", "MaxAllStatsEnabled", false);
        private bool _maxStatsApplied;
        private int _lastActiveStatsRefreshTime;
        private int _lastSpecialAbilityRefillTime = 0;
        private int _lastPlayerModelCheckTime = 0;
        private int _lastObservedPedHandle = 0;
        private int _currentPlayerModelHash = 0;
        private int _lastStatsPedHandle = 0;
        private int _lastStatsModelHash = 0;
        private int _lastMaxStatsAbilityRefillTime = 0;
        private static bool _characterModelHashesInitialized = false;
        private static int _michaelModelHash = 0;
        private static int _franklinModelHash = 0;
        private static int _trevorModelHash = 0;
        private static readonly string[] CharacterStatPrefixes = new string[] { "SP0_", "SP1_", "SP2_" };
        // Story Mode keeps these eight integer skill stats in a separate slot for each protagonist.
        // The Driving bar is stored as WHEELIE_ABILITY; Special uses SPECIAL_ABILITY.
        private static readonly string[] MaxSkillStatNames = new string[]
        {
            "SPECIAL_ABILITY", "STAMINA", "STRENGTH", "LUNG_CAPACITY",
            "WHEELIE_ABILITY", "FLYING_ABILITY", "SHOOTING_ABILITY", "STEALTH_ABILITY"
        };
        private static readonly Dictionary<string, int> StatHashCache = new Dictionary<string, int>();
        private bool _isInvisible = ConfigManager.GetBool("Player", "Invisibility", false);
        private bool _mobileRadio = ConfigManager.GetBool("Player", "MobileRadio", false);
        private int _lastMaintenanceTime = 0;
        private int _lastWantedMaintenanceTime = 0;
        private int _lastGodModePedHandle = 0;
        private int _lastInvisiblePedHandle = 0;
        private int _lastOxygenPedHandle = 0;
        private Ped _lastPlayerEffectsPed;
        private int _lastPlayerEffectsModelHash;
        private int _lastPlayerEffectsModelCheckTime;
        private int _lastUnlockedSpecialAbilityModelHash = 0;
        private int _originalMaxWantedLevel = 5;
        private bool _neverWantedApplied = false;

        public void Initialize(UIMenu mainMenu, MenuPool menuPool)
        {
            var playerMenu = menuPool.AddSubMenu(mainMenu, Localization.Get("General", "SubmenuPlayer", "Player Options"));

            // God Mode
            var godItem = new UIMenuCheckboxItem(Localization.Get("Player", "GodMode", "God Mode (Invincibility)"), _isGodModeActive, Localization.Get("Player", "GodModeDesc", "Immune to all damage"));
            godItem.CheckboxEvent += (sender, state) =>
            {
                _isGodModeActive = state;

                ConfigManager.SetBool("Player", "GodMode", _isGodModeActive);
                Ped current = Game.Player.Character;
                if (current != null && current.Exists())
                    ApplyGodModeProtection(current, _isGodModeActive);
                else
                    _lastGodModePedHandle = 0;
            };
            playerMenu.AddItem(godItem);

            // Never Wanted
            var neverWantedItem = new UIMenuCheckboxItem(Localization.Get("Player", "NeverWanted", "Never Wanted"), _neverWanted, Localization.Get("Player", "NeverWantedDesc", "Police will not pursue you"));
            neverWantedItem.CheckboxEvent += (sender, state) =>
            {
                _neverWanted = state;

                ConfigManager.SetBool("Player", "NeverWanted", _neverWanted);
                if (_neverWanted) EnableNeverWanted();
                else DisableNeverWanted();
            };
            playerMenu.AddItem(neverWantedItem);
            if (_neverWanted) EnableNeverWanted();

            // Clear Wanted Level
            var clearWantedItem = new UIMenuItem(Localization.Get("Player", "ClearWanted", "Clear Wanted Level"), Localization.Get("Player", "ClearWantedDesc", "Instantly removes wanted stars"));
            clearWantedItem.Activated += (sender, selected) =>
            {
                Game.Player.WantedLevel = 0;
                ConfigManager.Notify(Localization.Get("Player", "WantedCleared", "~g~Wanted level cleared!"));
            };
            playerMenu.AddItem(clearWantedItem);

            // Wanted Level List
            var wantedList = new List<object> { 0, 1, 2, 3, 4, 5 };
            int initialWantedIndex = Math.Max(0, Math.Min(5, Game.Player.WantedLevel));
            var wantedItem = new UIMenuListItem(Localization.Get("Player", "WantedLevel", "Wanted Level"), wantedList, initialWantedIndex, Localization.Get("Player", "WantedLevelDesc", "Set wanted stars"));
            wantedItem.OnListChanged += (sender, index) =>
            {
                int safeIndex = Math.Max(0, Math.Min(wantedList.Count - 1, index));
                if (_neverWanted)
                {
                    Game.Player.WantedLevel = 0;
                    ConfigManager.Notify(Localization.Get("Player", "WantedBlockedByNeverWanted", "~y~Disable Never Wanted before setting a wanted level."));
                    return;
                }
                Game.Player.WantedLevel = (int)wantedList[safeIndex];
            };
            playerMenu.AddItem(wantedItem);

            // Heal Player
            var healItem = new UIMenuItem(Localization.Get("Player", "HealPlayer", "Restore Health & Armor"), Localization.Get("Player", "HealPlayerDesc", "Restores health and armor"));
            healItem.Activated += (sender, selected) =>
            {
                Ped p = Game.Player.Character;
                if (p != null && p.Exists())
                {
                    p.Health = p.MaxHealth;
                    p.Armor = 100;
                    ConfigManager.Notify(Localization.Get("Player", "HealSuccess", "~g~Health and armor restored!"));
                }
            };
            playerMenu.AddItem(healItem);

            // Mobile Radio (Listen on foot)
            var radioItem = new UIMenuCheckboxItem(Localization.Get("Player", "MobileRadio", "Mobile Radio on Foot"), _mobileRadio, Localization.Get("Player", "MobileRadioDesc", "Allows listening to radio on foot"));
            radioItem.CheckboxEvent += (sender, state) =>
            {
                _mobileRadio = state;

                ConfigManager.SetBool("Player", "MobileRadio", _mobileRadio);
                RadioControlService.SetMobileRadioEnabled(_mobileRadio);
                ConfigManager.Notify(Localization.Get("Player", _mobileRadio ? "MobileRadioEnabled" : "MobileRadioDisabled", _mobileRadio ? "~g~Mobile radio enabled!" : "~y~Mobile radio disabled."));
            };
            playerMenu.AddItem(radioItem);

            // Invisibility
            var invisItem = new UIMenuCheckboxItem(Localization.Get("Player", "Invisibility", "Invisibility"), _isInvisible, Localization.Get("Player", "InvisibilityDesc", "Become invisible"));
            invisItem.CheckboxEvent += (sender, state) =>
            {
                _isInvisible = state;

                ConfigManager.SetBool("Player", "Invisibility", _isInvisible);
                Ped current = Game.Player.Character;
                if (current != null && current.Exists())
                {
                    current.IsVisible = !_isInvisible;
                    _lastInvisiblePedHandle = _isInvisible ? current.Handle : 0;
                }
                else
                    _lastInvisiblePedHandle = 0;
            };
            playerMenu.AddItem(invisItem);

            // Super Jump
            var jumpItem = new UIMenuCheckboxItem(Localization.Get("Player", "SuperJump", "Super Jump"), _superJump, Localization.Get("Player", "SuperJumpDesc", "Super-sized jumps"));
            jumpItem.CheckboxEvent += (sender, state) => { _superJump = state;
 ConfigManager.SetBool("Player", "SuperJump", _superJump); };
            playerMenu.AddItem(jumpItem);

            // Fast Run
            var runItem = new UIMenuCheckboxItem(Localization.Get("Player", "FastRun", "Super Speed"), _fastRun, Localization.Get("Player", "FastRunDesc", "Fast running"));
            runItem.CheckboxEvent += (sender, state) => { _fastRun = state;
 ConfigManager.SetBool("Player", "FastRun", _fastRun); };
            playerMenu.AddItem(runItem);

            // Fast Swim
            var swimItem = new UIMenuCheckboxItem(Localization.Get("Player", "FastSwim", "Fast Swim"), _fastSwim, Localization.Get("Player", "FastSwimDesc", "Fast swimming"));
            swimItem.CheckboxEvent += (sender, state) =>
            {
                _fastSwim = state;
                ConfigManager.SetBool("Player", "FastSwim", _fastSwim);
                Function.Call(Hash.SET_SWIM_MULTIPLIER_FOR_PLAYER, Game.Player, _fastSwim ? 1.49f : 1.0f);
            };
            playerMenu.AddItem(swimItem);

            // Unlimited Stamina
            var stamItem = new UIMenuCheckboxItem(Localization.Get("Player", "UnlimitedStamina", "Infinite Stamina"), _unlimitedStamina, Localization.Get("Player", "UnlimitedStaminaDesc", "Never get tired"));
            stamItem.CheckboxEvent += (sender, state) => { _unlimitedStamina = state;
 ConfigManager.SetBool("Player", "UnlimitedStamina", _unlimitedStamina); };
            playerMenu.AddItem(stamItem);

            // Unlimited Oxygen
            var oxyItem = new UIMenuCheckboxItem(Localization.Get("Player", "UnlimitedOxygen", "Infinite Oxygen"), _unlimitedOxygen, Localization.Get("Player", "UnlimitedOxygenDesc", "Unlimited breathing"));
            oxyItem.CheckboxEvent += (sender, state) =>
            {
                _unlimitedOxygen = state;
                ConfigManager.SetBool("Player", "UnlimitedOxygen", _unlimitedOxygen);
                Ped current = Game.Player.Character;
                if (current != null && current.Exists())
                {
                    current.DrownsInWater = !_unlimitedOxygen;
                    current.DrownsInSinkingVehicle = !_unlimitedOxygen;
                    Function.Call(Hash.SET_PED_MAX_TIME_UNDERWATER, current, _unlimitedOxygen ? 50.0f : 10.0f);
                    _lastOxygenPedHandle = _unlimitedOxygen ? current.Handle : 0;
                }
                else
                    _lastOxygenPedHandle = 0;
            };
            playerMenu.AddItem(oxyItem);

            // Infinite Special Ability
            var specialAbilityItem = new UIMenuCheckboxItem(
                Localization.Get("Player", "InfiniteSpecialAbility", "Infinite Special Ability"),
                _infiniteSpecialAbility,
                Localization.Get("Player", "InfiniteSpecialAbilityDesc", "Keep the special ability meter filled while enabled"));
            specialAbilityItem.CheckboxEvent += (sender, state) =>
            {
                _infiniteSpecialAbility = state;
                ConfigManager.SetBool("Player", "InfiniteSpecialAbility", _infiniteSpecialAbility);
                _lastSpecialAbilityRefillTime = 0;
            };
            playerMenu.AddItem(specialAbilityItem);

            // Max all protagonist skills
            var maxStatsItem = new UIMenuCheckboxItem(
                Localization.Get("Player", "MaxAllStats", "Max All Character Stats"), _maxStatsEnabled,
                Localization.Get("Player", "MaxAllStatsDesc", "Set all eight skills to 100% for Michael, Franklin and Trevor"));
            maxStatsItem.CheckboxEvent += (sender, state) =>
            {
                if (state)
                {
                    try { MaxAllCharacterStats(); }
                    catch (Exception ex)
                    {
                        maxStatsItem.Checked = _maxStatsEnabled;
                        DiagnosticsManager.LogException("PlayerStats.Enable", ex);
                        ConfigManager.Notify(Localization.Get("Player", "MaxStatsFailed", "~r~Max Stats could not be applied. The setting was not enabled."));
                    }
                }
                else
                {
                    _maxStatsEnabled = false;
                    _maxStatsApplied = false;
                    _lastActiveStatsRefreshTime = 0;
                    ConfigManager.SetBool("Player", "MaxAllStatsEnabled", false);
                }
            };
            playerMenu.AddItem(maxStatsItem);

            // Money Submenu
            var moneyMenu = menuPool.AddSubMenu(playerMenu, Localization.Get("Player", "MoneyGenerator", "Money Generator"));
            AddCashOption(moneyMenu, Localization.Get("Player", "AddCash100K", "Add $100,000"), 100000);
            AddCashOption(moneyMenu, Localization.Get("Player", "AddCash1M", "Add $1,000,000"), 1000000);
            AddCashOption(moneyMenu, Localization.Get("Player", "AddCash10M", "Add $10,000,000"), 10000000);
            AddCashOption(moneyMenu, Localization.Get("Player", "AddCash100M", "Add $100,000,000"), 100000000);

            var maxCashItem = new UIMenuItem(Localization.Get("Player", "MaximumMoney", "Maximum Money ($2,147,483,647)"), Localization.Get("Player", "MaximumMoneyDesc", "Sets your bank account to the maximum amount"));
            maxCashItem.Activated += (sender, selected) =>
            {
                Game.Player.Money = 2147483647;
                ConfigManager.Notify(Localization.Get("Player", "MaximumMoneyApplied", "~g~Maximum cash applied to the active character!"));
            };
            moneyMenu.AddItem(maxCashItem);

            // Clean Clothes
            var cleanItem = new UIMenuItem(Localization.Get("Player", "CleanClothes", "Clean Clothes & Blood"), Localization.Get("Player", "CleanClothesDesc", "Cleans your character"));
            cleanItem.Activated += (sender, selected) =>
            {
                Ped character = Game.Player.Character;
                if (character != null && character.Exists())
                {
                    character.ClearBloodDamage();
                    Function.Call((Hash)0x3AC1F7B898F30C05, character.Handle);
                    Function.Call((Hash)0x6585D955A68452A5, character.Handle);
                    Function.Call((Hash)0x9C720776DAA43E7E, character.Handle);
                    ConfigManager.Notify(Localization.Get("Player", "CleanClothesSuccess", "~b~Clothes cleaned!"));
                }
            };
            playerMenu.AddItem(cleanItem);

            // Suicide
            var suicideItem = new UIMenuItem(Localization.Get("Player", "Suicide", "Suicide"), Localization.Get("Player", "SuicideDesc", "Kills your character"));
            suicideItem.Activated += (sender, selected) =>
            {
                Ped character = Game.Player.Character;
                if (character != null && character.Exists())
                {
                    if (_isGodModeActive)
                    {
                        _isGodModeActive = false;
                        ConfigManager.SetBool("Player", "GodMode", false);
                        godItem.Checked = false;
                    }
                    ApplyGodModeProtection(character, false);
                    character.Kill();
                }
            };
            playerMenu.AddItem(suicideItem);

            // Keep the NativeUI checkboxes aligned with the persisted settings after a reload.
            playerMenu.OnMenuOpen += (sender) =>
            {
                godItem.Checked = _isGodModeActive;
                neverWantedItem.Checked = _neverWanted;
                radioItem.Checked = _mobileRadio;
                invisItem.Checked = _isInvisible;
                jumpItem.Checked = _superJump;
                runItem.Checked = _fastRun;
                swimItem.Checked = _fastSwim;
                stamItem.Checked = _unlimitedStamina;
                oxyItem.Checked = _unlimitedOxygen;
                specialAbilityItem.Checked = _infiniteSpecialAbility;
                maxStatsItem.Checked = _maxStatsEnabled;
                int currentWantedIndex = Math.Max(0, Math.Min(wantedList.Count - 1, Game.Player.WantedLevel));
                wantedItem.Index = _neverWanted ? 0 : currentWantedIndex;
            };

            // Restore persisted player-level controls on initial script load.
            Function.Call(Hash.SET_SWIM_MULTIPLIER_FOR_PLAYER, Game.Player, _fastSwim ? 1.49f : 1.0f);
            RadioControlService.SetMobileRadioEnabled(_mobileRadio);
        }

        private static void EnsureCharacterModelHashes()
        {
            if (_characterModelHashesInitialized) return;
            _michaelModelHash = Function.Call<int>(Hash.GET_HASH_KEY, "player_zero");
            _franklinModelHash = Function.Call<int>(Hash.GET_HASH_KEY, "player_one");
            _trevorModelHash = Function.Call<int>(Hash.GET_HASH_KEY, "player_two");

            // Do not cache an invalid zero hash: it could make an unknown model look like Michael.
            _characterModelHashesInitialized =
                _michaelModelHash != 0 && _franklinModelHash != 0 && _trevorModelHash != 0;
        }

        private static string GetCharacterStatPrefix(int modelHash)
        {
            EnsureCharacterModelHashes();
            if (modelHash == 0 || !_characterModelHashesInitialized) return null;
            if (modelHash == _michaelModelHash) return "SP0_";
            if (modelHash == _franklinModelHash) return "SP1_";
            if (modelHash == _trevorModelHash) return "SP2_";
            return null;
        }

        private static int GetCachedStatHash(string statName)
        {
            int hash;
            if (StatHashCache.TryGetValue(statName, out hash)) return hash;
            hash = Function.Call<int>(Hash.GET_HASH_KEY, statName);
            StatHashCache[statName] = hash;
            return hash;
        }

        private void ApplyStatsForPrefix(string prefix, ref int updated, ref int verified, bool logDetails = false)
        {
            for (int statIndex = 0; statIndex < MaxSkillStatNames.Length; statIndex++)
            {
                int statHash = GetCachedStatHash(prefix + MaxSkillStatNames[statIndex]);
                if (!logDetails)
                {
                    if (Function.Call<bool>(Hash.STAT_SET_INT, statHash, 100, true)) updated++;
                    continue;
                }

                bool readBackAtMaximum = false;
                int observedValue = int.MinValue;
                if (Function.Call<bool>(Hash.STAT_SET_INT, statHash, 100, true)) updated++;
                using (OutputArgument statValue = new OutputArgument())
                {
                    bool readBack = Function.Call<bool>(Hash.STAT_GET_INT, statHash, statValue, -1);
                    if (readBack)
                    {
                        observedValue = statValue.GetResult<int>();
                        readBackAtMaximum = observedValue >= 100;
                    }
                }

                if (readBackAtMaximum) verified++;
                DiagnosticsManager.LogInfo("PlayerStats",
                    prefix + MaxSkillStatNames[statIndex] + " readback=" +
                    (observedValue == int.MinValue ? "unavailable" : observedValue.ToString()) +
                    (readBackAtMaximum ? " (maximum)" : " (below maximum)"));
            }
        }

        private void MaxAllCharacterStats()
        {
            EnsureCharacterModelHashes();

            int[] updatedByCharacter = new int[CharacterStatPrefixes.Length];
            int[] verifiedByCharacter = new int[CharacterStatPrefixes.Length];
            for (int characterIndex = 0; characterIndex < CharacterStatPrefixes.Length; characterIndex++)
            {
                ApplyStatsForPrefix(CharacterStatPrefixes[characterIndex],
                    ref updatedByCharacter[characterIndex], ref verifiedByCharacter[characterIndex], true);
            }

            // Persist the toggle only after the initial write pass completed without an exception.
            _maxStatsEnabled = true;
            ConfigManager.SetBool("Player", "MaxAllStatsEnabled", true);

            _lastStatsPedHandle = 0;
            _lastStatsModelHash = 0;
            _lastActiveStatsRefreshTime = 0;
            _maxStatsApplied = true;
            _lastMaxStatsAbilityRefillTime = 0;

            // The meter native addresses the currently active player. The eight saved
            // skill stats above are written and read back independently for all three heroes.
            try
            {
                bool abilityActive = Function.Call<bool>(Hash.IS_SPECIAL_ABILITY_ACTIVE, Game.Player);
                bool meterFull = Function.Call<bool>(Hash.IS_SPECIAL_ABILITY_METER_FULL, Game.Player);
                if (!abilityActive && !meterFull)
                    Function.Call(Hash.SPECIAL_ABILITY_FILL_METER, Game.Player, true);
            }
            catch (Exception ex)
            {
                DiagnosticsManager.LogException("PlayerStats.SpecialAbility", ex);
            }

            string[] names = new string[] { "Michael", "Franklin", "Trevor" };
            string result = "Max Stats readback";
            for (int i = 0; i < CharacterStatPrefixes.Length; i++)
            {
                result += "; " + names[i] + ": " + verifiedByCharacter[i] + "/8";
                DiagnosticsManager.LogInfo("PlayerStats", names[i] + " stats verified: " +
                    verifiedByCharacter[i] + "/8; writes accepted: " + updatedByCharacter[i] + "/8.");
            }
            DiagnosticsManager.LogInfo("PlayerStats", result +
                "; special ability meter refill applies to the active protagonist only.");
            ConfigManager.Notify(string.Format(Localization.Get("Player", "MaxStatsSummary", "~g~Max Stats: Michael {0}/8, Franklin {1}/8, Trevor {2}/8."),
                verifiedByCharacter[0], verifiedByCharacter[1], verifiedByCharacter[2]));
        }

        private void ApplyGodModeProtection(Ped player, bool enabled)
        {
            if (player == null || !player.Exists()) return;
            player.IsInvincible = enabled;
            // SET_ENTITY_PROOFS includes collision damage, which may bypass the
            // ordinary invincibility flag during high-speed motorcycle impacts.
            Function.Call((Hash)0xFAEE099C6F890BB8, player.Handle,
                enabled, enabled, enabled, enabled, enabled, enabled, enabled, enabled);
            _lastGodModePedHandle = enabled ? player.Handle : 0;
        }

        private void AddCashOption(UIMenu menu, string label, int amount)
        {
            var item = new UIMenuItem(label, Localization.Get("Player", "CashOptionDesc", "Adds cash to the active character's wallet"));
            item.Activated += (sender, selected) =>
            {
                long newBalance = (long)Game.Player.Money + amount;
                Game.Player.Money = (int)Math.Min(int.MaxValue, Math.Max(0L, newBalance));
                CultureInfo amountCulture = string.Equals(ConfigManager.Language, "ru-RU", StringComparison.OrdinalIgnoreCase)
                    ? CultureInfo.GetCultureInfo("ru-RU") : CultureInfo.GetCultureInfo("en-US");
                ConfigManager.Notify(string.Format(Localization.Get("Player", "CashAdded", "~g~+{0} added successfully!"), amount.ToString("N0", amountCulture)));
            };
            menu.AddItem(item);
        }

        private void EnableNeverWanted()
        {
            if (!_neverWantedApplied)
            {
                _originalMaxWantedLevel = Function.Call<int>(Hash.GET_MAX_WANTED_LEVEL);
                if (_originalMaxWantedLevel < 0 || _originalMaxWantedLevel > 5)
                    _originalMaxWantedLevel = 5;
                _neverWantedApplied = true;
            }

            Function.Call(Hash.SET_MAX_WANTED_LEVEL, 0);
            Function.Call(Hash.SET_PLAYER_WANTED_LEVEL, Game.Player, 0, false);
            Function.Call(Hash.SET_PLAYER_WANTED_LEVEL_NOW, Game.Player, false);
            Function.Call(Hash.CLEAR_PLAYER_WANTED_LEVEL, Game.Player);
        }

        private void DisableNeverWanted()
        {
            if (_neverWantedApplied)
            {
                Function.Call(Hash.SET_MAX_WANTED_LEVEL, _originalMaxWantedLevel);
                _neverWantedApplied = false;
            }
            Game.Player.WantedLevel = 0;
            Function.Call(Hash.CLEAR_PLAYER_WANTED_LEVEL, Game.Player);
        }

        public void ReloadSettings()
        {
            Ped player;
            bool hasPlayer = PlayerStateService.TryGetCharacter(out player);
            if (_lastPlayerEffectsPed != null &&
                (!hasPlayer || _lastPlayerEffectsPed.Handle != player.Handle))
                RestoreEffectsFromPed(_lastPlayerEffectsPed, _lastPlayerEffectsModelHash);

            bool wasNeverWanted = _neverWanted;
            bool wasMaxStatsEnabled = _maxStatsEnabled;

            _isGodModeActive = ConfigManager.GetBool("Player", "GodMode", false);
            _neverWanted = ConfigManager.GetBool("Player", "NeverWanted", false);
            _superJump = ConfigManager.GetBool("Player", "SuperJump", false);
            _fastRun = ConfigManager.GetBool("Player", "FastRun", false);
            _fastSwim = ConfigManager.GetBool("Player", "FastSwim", false);
            _unlimitedStamina = ConfigManager.GetBool("Player", "UnlimitedStamina", false);
            _unlimitedOxygen = ConfigManager.GetBool("Player", "UnlimitedOxygen", false);
            _infiniteSpecialAbility = ConfigManager.GetBool("Player", "InfiniteSpecialAbility", false);
            _maxStatsEnabled = ConfigManager.GetBool("Player", "MaxAllStatsEnabled", false);
            _lastSpecialAbilityRefillTime = 0;
            _lastPlayerModelCheckTime = 0;
            _lastWantedMaintenanceTime = 0;
            _lastGodModePedHandle = 0;
            _lastInvisiblePedHandle = 0;
            _lastOxygenPedHandle = 0;
            _lastObservedPedHandle = 0;
            _currentPlayerModelHash = 0;
            _lastStatsPedHandle = 0;
            _lastStatsModelHash = 0;
            _lastActiveStatsRefreshTime = 0;
            _lastMaxStatsAbilityRefillTime = 0;
            _lastMaintenanceTime = 0;
            _lastOnTickErrorLogTime = 0;
            _lastUnlockedSpecialAbilityModelHash = 0;
            _lastPlayerEffectsModelCheckTime = 0;
            _lastPlayerEffectsPed = hasPlayer ? player : null;
            _lastPlayerEffectsModelHash = hasPlayer
                ? Function.Call<int>(Hash.GET_ENTITY_MODEL, player.Handle) : 0;
            _isInvisible = ConfigManager.GetBool("Player", "Invisibility", false);
            _mobileRadio = ConfigManager.GetBool("Player", "MobileRadio", false);

            if (hasPlayer)
            {
                ApplyGodModeProtection(player, _isGodModeActive);
                player.IsVisible = !_isInvisible;
                _lastInvisiblePedHandle = _isInvisible ? player.Handle : 0;
                Function.Call(Hash.SET_SWIM_MULTIPLIER_FOR_PLAYER, Game.Player, _fastSwim ? 1.49f : 1.0f);
                player.DrownsInWater = !_unlimitedOxygen;
                player.DrownsInSinkingVehicle = !_unlimitedOxygen;
                Function.Call(Hash.SET_PED_MAX_TIME_UNDERWATER, player, _unlimitedOxygen ? 50.0f : 10.0f);
                _lastOxygenPedHandle = _unlimitedOxygen ? player.Handle : 0;
                RadioControlService.SetMobileRadioEnabled(_mobileRadio);
            }

            if (wasNeverWanted && !_neverWanted) DisableNeverWanted();
            else if (_neverWanted) EnableNeverWanted();

            if (!wasMaxStatsEnabled || !_maxStatsEnabled)
                _maxStatsApplied = false;
        }

        public void OnAborted()
        {
            Ped currentPlayer;
            if (PlayerStateService.TryGetCharacter(out currentPlayer))
            {
                if (_lastPlayerEffectsPed != null)
                    RestoreEffectsFromPed(_lastPlayerEffectsPed, _lastPlayerEffectsModelHash);

                if (_lastPlayerEffectsPed == null || _lastPlayerEffectsPed.Handle != currentPlayer.Handle)
                    RestoreEffectsFromPed(currentPlayer, Function.Call<int>(Hash.GET_ENTITY_MODEL, currentPlayer.Handle));
            }
            else if (_lastPlayerEffectsPed != null)
            {
                RestoreEffectsFromPed(_lastPlayerEffectsPed, _lastPlayerEffectsModelHash);
            }

            _lastPlayerEffectsPed = null;
            _lastPlayerEffectsModelHash = 0;
            _lastGodModePedHandle = 0;
            _lastInvisiblePedHandle = 0;
            _lastOxygenPedHandle = 0;
            try { Function.Call(Hash.SET_SWIM_MULTIPLIER_FOR_PLAYER, Game.Player, 1.0f); }
            catch (Exception ex) { DiagnosticsManager.LogException("Player.Abort.Swim", ex); }
            try { RadioControlService.RestoreAfterUnload(); }
            catch (Exception ex) { DiagnosticsManager.LogException("Player.Abort.Radio", ex); }
            if (_neverWantedApplied)
            {
                try { Function.Call(Hash.SET_MAX_WANTED_LEVEL, _originalMaxWantedLevel); }
                catch (Exception ex) { DiagnosticsManager.LogException("Player.Abort.Wanted", ex); }
                finally { _neverWantedApplied = false; }
            }
        }

        private void RestoreEffectsFromPed(Ped ped, int expectedModelHash)
        {
            if (ped == null || !ped.Exists()) return;
            try
            {
                if (expectedModelHash != 0 &&
                    Function.Call<int>(Hash.GET_ENTITY_MODEL, ped.Handle) != expectedModelHash)
                    return;

                int handle = ped.Handle;
                if (_lastGodModePedHandle == handle)
                {
                    try { ApplyGodModeProtection(ped, false); }
                    catch (Exception ex) { DiagnosticsManager.LogException("Player.RestoreGodMode", ex); }
                }

                if (_lastInvisiblePedHandle == handle)
                {
                    try { ped.IsVisible = true; }
                    catch (Exception ex) { DiagnosticsManager.LogException("Player.RestoreVisibility", ex); }
                    _lastInvisiblePedHandle = 0;
                }

                if (_lastOxygenPedHandle == handle)
                {
                    try
                    {
                        ped.DrownsInWater = true;
                        ped.DrownsInSinkingVehicle = true;
                        Function.Call(Hash.SET_PED_MAX_TIME_UNDERWATER, ped, 10.0f);
                    }
                    catch (Exception ex) { DiagnosticsManager.LogException("Player.RestoreOxygen", ex); }
                    _lastOxygenPedHandle = 0;
                }
            }
            catch (Exception ex)
            {
                DiagnosticsManager.LogException("Player.RestorePreviousPed", ex);
            }
        }

        public void OnTick()
        {
            try
            {
                OnTickCore();
            }
            catch (Exception ex)
            {
                int now = Game.GameTime;
                if (_lastOnTickErrorLogTime == 0 || now < _lastOnTickErrorLogTime || now - _lastOnTickErrorLogTime >= 5000)
                {
                    _lastOnTickErrorLogTime = now == 0 ? 1 : now;
                    DiagnosticsManager.LogException("Player.OnTick", ex);
                }
            }
        }

        private int _lastOnTickErrorLogTime;
        private int _lastObservedGameTime;

        private void OnTickCore()
        {
            Ped player;
            bool hasPlayer = PlayerStateService.TryGetCharacter(out player);
            int now = Game.GameTime;
            if (_lastObservedGameTime != 0 && now < _lastObservedGameTime)
            {
                _lastSpecialAbilityRefillTime = 0;
                _lastPlayerModelCheckTime = 0;
                _lastWantedMaintenanceTime = 0;
                _lastMaxStatsAbilityRefillTime = 0;
                _lastMaintenanceTime = 0;
                _lastPlayerEffectsModelCheckTime = 0;
                _lastOnTickErrorLogTime = 0;
                _lastObservedPedHandle = 0;
                _lastStatsPedHandle = 0;
                _lastStatsModelHash = 0;
                _lastActiveStatsRefreshTime = 0;
                _lastUnlockedSpecialAbilityModelHash = 0;
            }
            _lastObservedGameTime = now;

            // Never Wanted is maintained at the same bounded cadence as other persistent
            // player effects, rather than issuing global wanted-level natives every frame.
            if (_neverWanted && now - _lastWantedMaintenanceTime >= 250)
            {
                _lastWantedMaintenanceTime = now;
                if (Function.Call<int>(Hash.GET_MAX_WANTED_LEVEL) != 0)
                    Function.Call(Hash.SET_MAX_WANTED_LEVEL, 0);
                if (Game.Player.WantedLevel > 0)
                {
                    Game.Player.WantedLevel = 0;
                    Function.Call(Hash.CLEAR_PLAYER_WANTED_LEVEL, Game.Player);
                }
            }
            // Process death before fade/cutscene guards: GTA may keep the screen
            // faded throughout the death transition, but the God Mode marker must
            // still be cleared before the protagonist is revived.
            if (!hasPlayer)
            {
                _lastGodModePedHandle = 0;
                return;
            }
            if (player.IsDead)
            {
                // A death/respawn can reuse the same player ped handle. Clear the
                // applied marker while dead so God Mode is re-applied after revival.
                if (_lastGodModePedHandle == player.Handle)
                    ApplyGodModeProtection(player, false);
                else
                    _lastGodModePedHandle = 0;
                return;
            }
            if (Game.IsScreenFadedOut || Game.IsScreenFadingIn || Game.IsScreenFadingOut || Function.Call<bool>(Hash.IS_CUTSCENE_ACTIVE) || Function.Call<bool>(Hash.IS_PLAYER_SWITCH_IN_PROGRESS)) return;

            RadioControlService.SetPlayerVehicleState(player.IsInVehicle());

            // Restore effects on the previous protagonist before applying them to
            // the new ped. This prevents old protagonists retaining invisibility,
            // proofs or oxygen overrides after a character switch.
            if (_lastPlayerEffectsPed == null ||
                _lastPlayerEffectsPed.Handle != player.Handle ||
                now < _lastPlayerEffectsModelCheckTime ||
                now - _lastPlayerEffectsModelCheckTime >= 1000)
            {
                int currentModelHash = Function.Call<int>(Hash.GET_ENTITY_MODEL, player.Handle);
                if (_lastPlayerEffectsPed != null &&
                    (_lastPlayerEffectsPed.Handle != player.Handle ||
                     (_lastPlayerEffectsModelHash != 0 && _lastPlayerEffectsModelHash != currentModelHash)))
                {
                    RestoreEffectsFromPed(_lastPlayerEffectsPed, _lastPlayerEffectsModelHash);
                }
                _lastPlayerEffectsPed = player;
                _lastPlayerEffectsModelHash = currentModelHash;
                _lastPlayerEffectsModelCheckTime = now;
            }

            // These natives are explicitly frame-scoped and must run every frame.
            if (_superJump) Game.Player.SetSuperJumpThisFrame();
            if (_fastRun) Game.Player.SetRunSpeedMultThisFrame(1.49f);

            // Persistent states and maintenance do not need per-frame native calls.

            if (_maxStatsEnabled || _infiniteSpecialAbility)
            {
                if (player.Handle != _lastObservedPedHandle || now - _lastPlayerModelCheckTime >= 500)
                {
                    _lastObservedPedHandle = player.Handle;
                    _lastPlayerModelCheckTime = now;
                    _currentPlayerModelHash = Function.Call<int>(Hash.GET_ENTITY_MODEL, player.Handle);
                }
                EnsureCharacterModelHashes();
                if (_infiniteSpecialAbility &&
                    _currentPlayerModelHash != _lastUnlockedSpecialAbilityModelHash &&
                    !string.IsNullOrEmpty(GetCharacterStatPrefix(_currentPlayerModelHash)))
                {
                    // Unlock only the active protagonist when this feature is enabled.
                    // Max Stats must not alter special-ability unlock state for all heroes.
                    Function.Call(Hash.SPECIAL_ABILITY_UNLOCK, _currentPlayerModelHash);
                    _lastUnlockedSpecialAbilityModelHash = _currentPlayerModelHash;
                }
            }

            // Keep the active protagonist's special-ability meter full at a bounded cadence.
            // Skill stats for all three heroes are initialized once; only the active hero's
            // skill stats are refreshed periodically below.
            if (_maxStatsEnabled && now - _lastMaxStatsAbilityRefillTime >= 500)
            {
                _lastMaxStatsAbilityRefillTime = now;
                bool abilityActive = Function.Call<bool>(Hash.IS_SPECIAL_ABILITY_ACTIVE, Game.Player);
                bool meterFull = Function.Call<bool>(Hash.IS_SPECIAL_ABILITY_METER_FULL, Game.Player);
                if (!abilityActive && !meterFull)
                    Function.Call(Hash.SPECIAL_ABILITY_FILL_METER, Game.Player, true);
            }

            // Configured Max Stats is applied once at startup (or on a settings
            // transition) only after a valid active protagonist is available.
            if (_maxStatsEnabled && !_maxStatsApplied)
            {
                try
                {
                    MaxAllCharacterStats();
                    _lastStatsPedHandle = player.Handle;
                    _lastStatsModelHash = _currentPlayerModelHash;
                    _lastActiveStatsRefreshTime = now == 0 ? 1 : now;
                }
                catch (Exception ex)
                {
                    _maxStatsEnabled = false;
                    _maxStatsApplied = false;
                    ConfigManager.SetBool("Player", "MaxAllStatsEnabled", false);
                    DiagnosticsManager.LogException("PlayerStats.Initialize", ex);
                    ConfigManager.Notify(Localization.Get("Player", "MaxStatsFailed", "~r~Max Stats could not be applied. The setting was not enabled."));
                }
            }

            // Refresh only the active protagonist every 15 seconds to preserve the
            // Max Stats guarantee without rewriting all 24 persistent stats each second.
            bool activeStatsRefreshDue = _lastActiveStatsRefreshTime == 0 ||
                now < _lastActiveStatsRefreshTime || now - _lastActiveStatsRefreshTime >= 15000;
            if (_maxStatsEnabled &&
                (player.Handle != _lastStatsPedHandle ||
                 _currentPlayerModelHash != _lastStatsModelHash ||
                 activeStatsRefreshDue))
            {
                string activePrefix = GetCharacterStatPrefix(_currentPlayerModelHash);
                if (!string.IsNullOrEmpty(activePrefix))
                {
                    int activeUpdated = 0;
                    int activeVerified = 0;
                    ApplyStatsForPrefix(activePrefix, ref activeUpdated, ref activeVerified);
                    _lastStatsPedHandle = player.Handle;
                    _lastStatsModelHash = _currentPlayerModelHash;
                    _lastActiveStatsRefreshTime = now == 0 ? 1 : now;
                }
            }

            // Refill the meter directly; never simulate aiming or alter weapon controls.
            // The native is called only while the ability is inactive and the meter
            // is not full, so it cannot interrupt an active special-ability animation.
            if (_infiniteSpecialAbility && !_maxStatsEnabled && now - _lastSpecialAbilityRefillTime >= 500)
            {
                _lastSpecialAbilityRefillTime = now;
                bool abilityActive = Function.Call<bool>(Hash.IS_SPECIAL_ABILITY_ACTIVE, Game.Player);
                bool meterFull = Function.Call<bool>(Hash.IS_SPECIAL_ABILITY_METER_FULL, Game.Player);

                if (!abilityActive && !meterFull)
                    Function.Call(Hash.SPECIAL_ABILITY_FILL_METER, Game.Player, true);
            }

            // Persistent effects are applied once per active ped (or on toggle/reload),
            // not reissued on every maintenance tick.
            if (IsGodModeActive && _lastGodModePedHandle != player.Handle)
                ApplyGodModeProtection(player, true);
            if (_isInvisible && _lastInvisiblePedHandle != player.Handle)
            {
                player.IsVisible = false;
                _lastInvisiblePedHandle = player.Handle;
            }
            if (_unlimitedOxygen && _lastOxygenPedHandle != player.Handle)
            {
                player.DrownsInWater = false;
                player.DrownsInSinkingVehicle = false;
                Function.Call(Hash.SET_PED_MAX_TIME_UNDERWATER, player, 50.0f);
                _lastOxygenPedHandle = player.Handle;
            }

            if (now - _lastMaintenanceTime < 250) return;
            _lastMaintenanceTime = now;

            if (_unlimitedStamina) Function.Call(Hash.RESET_PLAYER_STAMINA, Game.Player);
        }
    }
}

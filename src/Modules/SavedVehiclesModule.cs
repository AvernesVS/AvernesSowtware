using AvernesTreiner.Core;
using GTA;
using GTA.Math;
using GTA.Native;
using NativeUI;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace AvernesTreiner.Modules
{
    /// <summary>
    /// Manual personal vehicle catalog. Saves vehicle model and customization to
    /// Documents/AvernesTreiner/SavedVehicles.json; no per-frame or automatic disk writes.
    /// </summary>
    public class SavedVehiclesModule : IAvernesModule, IAvernesAbortableModule
    {
        private static string StoragePath { get { return Path.Combine(ConfigManager.UserDataDirectoryPath, "SavedVehicles.json"); } }
        private readonly List<SavedVehicleData> _saved = new List<SavedVehicleData>();
        private UIMenu _savedMenu;
        private MenuPool _menuPool;
        private JavaScriptSerializer _serializer;
        private bool _hasLoadedFromDisk;
        private bool _storageRecoveryRequired;
        private UIMenuItem _saveCurrentVehicleItem;
        private readonly List<UIMenu> _vehicleSubMenus = new List<UIMenu>();
        private readonly List<UIMenuItem> _vehicleSubMenuItems = new List<UIMenuItem>();
        private bool _menuRefreshPending;
        private long _nextVehicleId;
        private int _pendingSpawnRequestId;
        private int _pendingSpawnPlayerHandle;

        public string Name { get { return "Saved Vehicles"; } }

        public void Initialize(UIMenu mainMenu, MenuPool menuPool)
        {
            // Core rebuilds NativeUI menus when settings are reloaded. Detach child
            // submenu bindings from the previous pool before replacing its references.
            if (_savedMenu != null && _menuPool != null)
            {
                for (int i = 0; i < _vehicleSubMenus.Count; i++)
                {
                    try
                    {
                        UIMenu oldSubMenu = _vehicleSubMenus[i];
                        if (oldSubMenu != null) oldSubMenu.Visible = false;
                        if (i < _vehicleSubMenuItems.Count)
                            _savedMenu.ReleaseMenuFromItem(_vehicleSubMenuItems[i]);
                    }
                    catch (Exception ex)
                    {
                        DiagnosticsManager.LogException("SavedVehicles.RebuildCleanup", ex);
                    }
                }
            }
            _vehicleSubMenus.Clear();
            _vehicleSubMenuItems.Clear();
            _savedMenu = null;
            _menuPool = menuPool;

            if (_serializer == null)
            {
                _serializer = new JavaScriptSerializer();
                _serializer.MaxJsonLength = int.MaxValue;
            }
            if (!_hasLoadedFromDisk) LoadFromDisk();

            _savedMenu = menuPool.AddSubMenu(mainMenu,
                Localization.Get("General", "SubmenuSavedVehicles", "Saved Vehicles"));

            _saveCurrentVehicleItem = new UIMenuItem(
                Localization.Get("Vehicle", "SaveCurrentVehicle", "Save Current Vehicle"),
                Localization.Get("Vehicle", "SaveCurrentVehicleDesc", "Save the vehicle you are driving, including installed tuning and visual customization."));
            _saveCurrentVehicleItem.Activated += (sender, selected) => SaveCurrentVehicle();
            RefreshSavedVehicleMenu();
        }

        private void LoadFromDisk()
        {
            _saved.Clear();
            _nextVehicleId = 0;
            _storageRecoveryRequired = false;

            try
            {
                string directory = Path.GetDirectoryName(StoragePath);
                if (!Directory.Exists(directory)) Directory.CreateDirectory(directory);

                string backupPath = StoragePath + ".bak";
                bool primaryExists = File.Exists(StoragePath);
                bool backupExists = File.Exists(backupPath);
                if (!primaryExists && !backupExists)
                {
                    File.WriteAllText(StoragePath, "[]", Encoding.UTF8);
                    _hasLoadedFromDisk = true;
                    return;
                }

                string[] candidates = new string[] { StoragePath, backupPath };
                Exception lastLoadError = null;
                for (int candidateIndex = 0; candidateIndex < candidates.Length; candidateIndex++)
                {
                    string candidatePath = candidates[candidateIndex];
                    if (!File.Exists(candidatePath)) continue;

                    try
                    {
                        string json = File.ReadAllText(candidatePath, Encoding.UTF8);
                        List<SavedVehicleData> loaded = _serializer.Deserialize<List<SavedVehicleData>>(json);
                        if (loaded == null)
                            throw new InvalidDataException("Saved vehicle catalog contains an empty or invalid JSON document.");

                        // Legacy catalogs were alphabetically sorted. Their original creation order
                        // is recoverable from SavedAtUtcTicks, so use a stable insertion sort. Records
                        // without timestamps retain their original file order at the end of the catalog.
                        for (int i = 1; i < loaded.Count; i++)
                        {
                            SavedVehicleData current = loaded[i];
                            long currentTicks = current == null ? 0 : current.SavedAtUtcTicks;
                            int insertAt = i;
                            while (insertAt > 0)
                            {
                                SavedVehicleData previous = loaded[insertAt - 1];
                                long previousTicks = previous == null ? 0 : previous.SavedAtUtcTicks;
                                bool currentHasTime = currentTicks > 0;
                                bool previousHasTime = previousTicks > 0;
                                bool shouldMoveBefore = currentHasTime && (!previousHasTime || currentTicks < previousTicks);
                                if (!shouldMoveBefore) break;
                                loaded[insertAt] = previous;
                                insertAt--;
                            }
                            loaded[insertAt] = current;
                        }

                        bool normalized = false;
                        HashSet<long> usedIds = new HashSet<long>();
                        _saved.Clear();
                        _nextVehicleId = 0;
                        for (int i = 0; i < loaded.Count; i++)
                        {
                            SavedVehicleData item = loaded[i];
                            if (item == null || item.ModelHash == 0 || string.IsNullOrWhiteSpace(item.Name))
                            {
                                normalized = true;
                                continue;
                            }

                            string cleanName = item.Name.Trim();
                            if (!string.Equals(cleanName, item.Name, StringComparison.Ordinal))
                                normalized = true;
                            item.Name = MakeUniqueLoadedName(cleanName);
                            if (!string.Equals(item.Name, cleanName, StringComparison.Ordinal))
                                normalized = true;
                            if (item.Id <= 0 || !usedIds.Add(item.Id))
                            {
                                do { _nextVehicleId++; } while (usedIds.Contains(_nextVehicleId));
                                item.Id = _nextVehicleId;
                                usedIds.Add(item.Id);
                                normalized = true;
                            }
                            else if (item.Id > _nextVehicleId)
                            {
                                _nextVehicleId = item.Id;
                            }
                            _saved.Add(item);
                        }

                        if (candidateIndex == 1)
                        {
                            // Keep a valid backup usable in memory even if filesystem permissions
                            // prevent preserving/replacing the damaged primary file.
                            bool mayRestorePrimary = true;
                            if (primaryExists)
                            {
                                try
                                {
                                    string corruptPath = StoragePath + ".corrupt-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff");
                                    File.Copy(StoragePath, corruptPath, false);
                                }
                                catch (Exception preserveException)
                                {
                                    mayRestorePrimary = false;
                                    _storageRecoveryRequired = true;
                                    DiagnosticsManager.LogException("SavedVehicles.PreserveCorruptPrimary", preserveException);
                                }
                            }

                            if (mayRestorePrimary)
                            {
                                try
                                {
                                    File.Copy(backupPath, StoragePath, true);
                                }
                                catch (Exception restoreException)
                                {
                                    _storageRecoveryRequired = true;
                                    DiagnosticsManager.LogException("SavedVehicles.RestoreBackup", restoreException);
                                }
                            }
                            DiagnosticsManager.LogWarning("SavedVehicles",
                                "The primary catalog was invalid; the saved catalog was recovered from its backup.");
                        }

                        SortSavedVehicles();
                        _hasLoadedFromDisk = true;
                        if (normalized && !_storageRecoveryRequired) SaveToDisk();
                        return;
                    }
                    catch (Exception ex)
                    {
                        lastLoadError = ex;
                        _saved.Clear();
                        _nextVehicleId = 0;
                    }
                }

                // Never turn an unreadable catalog into an empty one and overwrite the user's data.
                _storageRecoveryRequired = true;
                _hasLoadedFromDisk = true;
                DiagnosticsManager.LogException("SavedVehicles.LoadRecovery", lastLoadError ??
                    new InvalidDataException("No valid saved vehicle catalog or backup was found."));
                ConfigManager.Notify("~r~Saved vehicle data is damaged. Saving is disabled to protect the original files.");
            }
            catch (Exception ex)
            {
                _saved.Clear();
                _storageRecoveryRequired = true;
                _hasLoadedFromDisk = true;
                DiagnosticsManager.LogException("SavedVehicles.Load", ex);
                ConfigManager.Notify("~r~Could not read saved vehicles. Original files have been preserved.");
            }
        }

        private bool SaveToDisk()
        {
            if (_storageRecoveryRequired) return false;

            string tempPath = StoragePath + ".tmp";
            string backupPath = StoragePath + ".bak";
            string previousBackupPath = StoragePath + ".bak.previous";
            bool previousBackupMoved = false;
            try
            {
                string directory = Path.GetDirectoryName(StoragePath);
                if (!Directory.Exists(directory)) Directory.CreateDirectory(directory);
                string json = _serializer.Serialize(_saved);
                File.WriteAllText(tempPath, json, Encoding.UTF8);
                if (File.Exists(StoragePath))
                {
                    // Keep the previous recovery point until the new atomic replacement succeeds.
                    if (File.Exists(backupPath))
                    {
                        if (File.Exists(previousBackupPath)) File.Delete(previousBackupPath);
                        File.Move(backupPath, previousBackupPath);
                        previousBackupMoved = true;
                    }

                    try
                    {
                        File.Replace(tempPath, StoragePath, backupPath);
                    }
                    catch
                    {
                        if (previousBackupMoved && !File.Exists(backupPath) && File.Exists(previousBackupPath))
                            File.Move(previousBackupPath, backupPath);
                        throw;
                    }
                }
                else
                {
                    File.Move(tempPath, StoragePath);
                }
                return true;
            }
            catch (Exception ex)
            {
                try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
                DiagnosticsManager.LogException("SavedVehicles.Save", ex);
                return false;
            }
        }

        private void SaveCurrentVehicle()
        {
            Ped player;
            if (!PlayerStateService.TryGetCharacter(out player) || !player.IsInVehicle())
            {
                ConfigManager.Notify("~r~Get inside the vehicle you want to save first.");
                return;
            }

            Vehicle originalVehicle = player.CurrentVehicle;
            if (originalVehicle == null || !originalVehicle.Exists())
            {
                ConfigManager.Notify("~r~Could not identify the current vehicle.");
                return;
            }
            int originalVehicleHandle = originalVehicle.Handle;

            string name = Game.GetUserInput(30);
            if (string.IsNullOrWhiteSpace(name))
            {
                ConfigManager.Notify(Localization.Get("Vehicle", "SavedVehicleNameEmpty", "Vehicle name cannot be empty."));
                return;
            }
            name = name.Trim();
            if (ContainsSavedName(name))
            {
                ConfigManager.Notify(Localization.Get("Vehicle", "SavedVehicleNameDuplicate", "A saved vehicle with this name already exists."));
                return;
            }

            // Game.GetUserInput yields control to the game. Reacquire the player and
            // verify that the original vehicle still exists and is still occupied.
            Ped currentPlayer;
            if (!PlayerStateService.TryGetCharacter(out currentPlayer) || !currentPlayer.IsInVehicle())
            {
                ConfigManager.Notify("~y~Vehicle save cancelled: you left the vehicle.");
                return;
            }

            Vehicle vehicle = currentPlayer.CurrentVehicle;
            if (vehicle == null || !vehicle.Exists() || vehicle.Handle != originalVehicleHandle ||
                !Function.Call<bool>(Hash.DOES_ENTITY_EXIST, originalVehicleHandle))
            {
                ConfigManager.Notify("~y~Vehicle save cancelled: your vehicle changed during name entry.");
                return;
            }

            SavedVehicleData data;
            try
            {
                data = CaptureVehicle(vehicle, name);
            }
            catch (Exception ex)
            {
                ConfigManager.Notify("~r~Could not read vehicle customization: " + ex.Message);
                return;
            }

            data.SavedAtUtcTicks = DateTime.UtcNow.Ticks;
            data.Id = ++_nextVehicleId;
            _saved.Add(data);
            if (!SaveToDisk())
            {
                _saved.RemoveAt(_saved.Count - 1);
                ConfigManager.Notify("~r~Could not save SavedVehicles.json.");
                return;
            }

            SortSavedVehicles();
            RequestSavedVehicleMenuRefresh();
            ConfigManager.Notify("~g~Saved vehicle: ~w~" + data.Name);
        }

        private SavedVehicleData CaptureVehicle(Vehicle vehicle, string name)
        {
            int handle = vehicle.Handle;
            SavedVehicleData data = new SavedVehicleData();
            data.Name = name;
            data.ModelHash = Function.Call<int>(Hash.GET_ENTITY_MODEL, handle);
            data.Mods = new int[50];
            data.ModVariations = new bool[50];
            data.ToggleMods = new bool[3];
            data.Extras = new bool[15];
            data.ExtraExists = new bool[15];

            Function.Call(Hash.SET_VEHICLE_MOD_KIT, handle, 0);
            for (int slot = 0; slot < data.Mods.Length; slot++)
            {
                data.Mods[slot] = Function.Call<int>(Hash.GET_VEHICLE_MOD, handle, slot);
                data.ModVariations[slot] = Function.Call<bool>(Hash.GET_VEHICLE_MOD_VARIATION, handle, slot);
            }

            int[] toggleSlots = new int[] { 18, 20, 22 };
            for (int i = 0; i < toggleSlots.Length; i++)
                data.ToggleMods[i] = Function.Call<bool>(Hash.IS_TOGGLE_MOD_ON, handle, toggleSlots[i]);

            using (OutputArgument primary = new OutputArgument())
            using (OutputArgument secondary = new OutputArgument())
            {
                Function.Call(Hash.GET_VEHICLE_COLOURS, handle, primary, secondary);
                data.PrimaryColor = primary.GetResult<int>();
                data.SecondaryColor = secondary.GetResult<int>();
            }

            using (OutputArgument pearlescent = new OutputArgument())
            using (OutputArgument wheel = new OutputArgument())
            {
                Function.Call(Hash.GET_VEHICLE_EXTRA_COLOURS, handle, pearlescent, wheel);
                data.PearlescentColor = pearlescent.GetResult<int>();
                data.WheelColor = wheel.GetResult<int>();
            }
            data.WheelType = Function.Call<int>(Hash.GET_VEHICLE_WHEEL_TYPE, handle);
            data.WindowTint = Function.Call<int>(Hash.GET_VEHICLE_WINDOW_TINT, handle);
            data.PlateStyle = Function.Call<int>(Hash.GET_VEHICLE_NUMBER_PLATE_TEXT_INDEX, handle);
            data.PlateText = vehicle.NumberPlate;
            data.Livery = Function.Call<int>(Hash.GET_VEHICLE_LIVERY, handle);
            data.CanTiresBurst = Function.Call<bool>(Hash.GET_VEHICLE_TYRES_CAN_BURST, handle);

            data.NeonEnabled = new bool[4];
            for (int i = 0; i < 4; i++)
                data.NeonEnabled[i] = Function.Call<bool>(Hash._IS_VEHICLE_NEON_LIGHT_ENABLED, handle, i);
            using (OutputArgument neonR = new OutputArgument())
            using (OutputArgument neonG = new OutputArgument())
            using (OutputArgument neonB = new OutputArgument())
            {
                Function.Call(Hash._GET_VEHICLE_NEON_LIGHTS_COLOUR, handle, neonR, neonG, neonB);
                data.NeonR = neonR.GetResult<int>();
                data.NeonG = neonG.GetResult<int>();
                data.NeonB = neonB.GetResult<int>();
            }

            using (OutputArgument smokeR = new OutputArgument())
            using (OutputArgument smokeG = new OutputArgument())
            using (OutputArgument smokeB = new OutputArgument())
            {
                Function.Call(Hash.GET_VEHICLE_TYRE_SMOKE_COLOR, handle, smokeR, smokeG, smokeB);
                data.SmokeR = smokeR.GetResult<int>();
                data.SmokeG = smokeG.GetResult<int>();
                data.SmokeB = smokeB.GetResult<int>();
            }

            data.Extras = new bool[15];
            data.ExtraExists = new bool[15];
            for (int i = 0; i < 15; i++)
            {
                data.ExtraExists[i] = Function.Call<bool>(Hash.DOES_EXTRA_EXIST, handle, i);
                if (data.ExtraExists[i])
                    data.Extras[i] = Function.Call<bool>(Hash.IS_VEHICLE_EXTRA_TURNED_ON, handle, i);
            }
            return data;
        }

        private bool ContainsSavedName(string name)
        {
            for (int i = 0; i < _saved.Count; i++)
            {
                if (string.Equals(_saved[i].Name, name, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private string MakeUniqueLoadedName(string name)
        {
            string candidate = name;
            int suffix = 2;
            while (ContainsSavedName(candidate))
            {
                string ending = " (" + suffix.ToString() + ")";
                int maxBaseLength = Math.Max(1, 30 - ending.Length);
                string baseName = name.Length > maxBaseLength ? name.Substring(0, maxBaseLength) : name;
                candidate = baseName + ending;
                suffix++;
            }
            return candidate;
        }

        private void SortSavedVehicles()
        {
            // Display order follows immutable IDs, never mutable names or list positions.
            _saved.Sort(delegate(SavedVehicleData left, SavedVehicleData right)
            {
                return left.Id.CompareTo(right.Id);
            });
        }

        private void RequestSavedVehicleMenuRefresh()
        {
            // NativeUI MenuPool.ProcessControl iterates its live menu list by index.
            // Defer all submenu removal/rebuild work until module OnTick, which runs
            // after ProcessControl and Draw have completed for the current frame.
            _menuRefreshPending = true;
        }

        private void RefreshSavedVehicleMenu()
        {
            if (_savedMenu == null || _menuPool == null) return;
            // Clear parent bindings too: UIMenu.Clear() removes visible items but does
            // not clear its Children dictionary. Never mutate the pool during input handling.
            for (int i = 0; i < _vehicleSubMenus.Count; i++)
            {
                UIMenu vehicleMenu = _vehicleSubMenus[i];
                if (vehicleMenu == null) continue;
                vehicleMenu.Visible = false;
                if (i < _vehicleSubMenuItems.Count)
                    _savedMenu.ReleaseMenuFromItem(_vehicleSubMenuItems[i]);
                _menuPool.ToList().Remove(vehicleMenu);
            }
            _vehicleSubMenus.Clear();
            _vehicleSubMenuItems.Clear();
            _savedMenu.Clear();
            _savedMenu.AddItem(_saveCurrentVehicleItem);

            SavedVehicleData latest = FindMostRecentlySavedVehicle();
            if (latest != null)
            {
                var quickSpawnItem = new UIMenuItem(
                    Localization.Get("Vehicle", "QuickSpawnLastSavedVehicle", "Quick Spawn Last Saved Vehicle"),
                    Localization.Get("Vehicle", "QuickSpawnLastSavedVehicleDesc", "Immediately spawn the most recently saved vehicle."));
                quickSpawnItem.Activated += (sender, selected) => SpawnMostRecentlySavedVehicle();
                _savedMenu.AddItem(quickSpawnItem);
            }

            var infoItem = new UIMenuItem(
                Localization.Get("Vehicle", "SavedCars", "Saved cars: ") + _saved.Count,
                Localization.Get("Vehicle", "SavedCarsDesc", "Saved vehicles are stored separately in SavedVehicles.json."));
            infoItem.Enabled = false;
            _savedMenu.AddItem(infoItem);

            if (_saved.Count > 0)
            {
                var deleteAllItem = new UIMenuItem(
                    Localization.Get("Vehicle", "DeleteAllSavedVehicles", "Delete All Saved Vehicles"),
                    Localization.Get("Vehicle", "DeleteAllSavedVehiclesDesc", "Permanently clear the entire saved vehicle catalog. Type DELETE ALL to confirm."));
                deleteAllItem.Activated += (sender, selected) => ConfirmDeleteAllSavedVehicles();
                _savedMenu.AddItem(deleteAllItem);
            }

            AddSavedVehicleItems();
            _menuPool.RefreshIndex();
        }

        private SavedVehicleData FindMostRecentlySavedVehicle()
        {
            SavedVehicleData latest = null;
            for (int i = 0; i < _saved.Count; i++)
            {
                SavedVehicleData candidate = _saved[i];
                if (candidate != null && candidate.SavedAtUtcTicks > 0 &&
                    (latest == null || candidate.SavedAtUtcTicks > latest.SavedAtUtcTicks))
                    latest = candidate;
            }
            return latest;
        }

        private void SpawnMostRecentlySavedVehicle()
        {
            SavedVehicleData latest = FindMostRecentlySavedVehicle();
            if (latest == null)
            {
                ConfigManager.Notify(Localization.Get("Vehicle", "NoSavedVehicleForQuickSpawn", "There is no saved vehicle to spawn."));
                return;
            }
            SpawnSavedVehicle(latest);
        }

        private void AddSavedVehicleItems()
        {
            for (int i = 0; i < _saved.Count; i++)
                AddSavedVehicleItem(_saved[i]);
        }

        private void AddSavedVehicleItem(SavedVehicleData data)
        {
            string label = data.Id.ToString() + ". " + data.Name;
            UIMenu vehicleMenu = _menuPool.AddSubMenu(_savedMenu, label);
            _vehicleSubMenus.Add(vehicleMenu);
            _vehicleSubMenuItems.Add(_savedMenu.MenuItems[_savedMenu.MenuItems.Count - 1]);

            var spawnItem = new UIMenuItem(
                Localization.Get("Vehicle", "SavedVehicleSpawnAction", "Spawn"),
                Localization.Get("Vehicle", "SpawnSavedVehicleDesc", "Spawn this saved vehicle with its stored tuning and appearance."));
            spawnItem.Activated += (sender, selected) => SpawnSavedVehicle(data);
            vehicleMenu.AddItem(spawnItem);

            var deleteItem = new UIMenuItem(
                Localization.Get("Vehicle", "SavedVehicleDeleteAction", "Delete"),
                Localization.Get("Vehicle", "DeleteSavedVehicleDesc", "Delete this saved vehicle. Type DELETE to confirm."));
            var renameItem = new UIMenuItem(
                Localization.Get("Vehicle", "SavedVehicleRenameAction", "Rename"),
                Localization.Get("Vehicle", "SavedVehicleRenameDesc", "Change this saved vehicle's display name."));
            renameItem.Activated += (sender, selected) => RenameSavedVehicle(data);
            vehicleMenu.AddItem(renameItem);

            deleteItem.Activated += (sender, selected) => ConfirmDeleteSavedVehicle(data);
            vehicleMenu.AddItem(deleteItem);
        }

        private void RenameSavedVehicle(SavedVehicleData data)
        {
            if (data == null || !_saved.Contains(data)) return;
            string name = Game.GetUserInput(30);
            if (string.IsNullOrWhiteSpace(name))
            {
                ConfigManager.Notify(Localization.Get("Vehicle", "SavedVehicleNameEmpty", "Vehicle name cannot be empty."));
                return;
            }
            name = name.Trim();
            for (int i = 0; i < _saved.Count; i++)
            {
                if (!ReferenceEquals(_saved[i], data) &&
                    string.Equals(_saved[i].Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    ConfigManager.Notify(Localization.Get("Vehicle", "SavedVehicleNameDuplicate", "A saved vehicle with this name already exists."));
                    return;
                }
            }

            string previousName = data.Name;
            data.Name = name;
            if (!SaveToDisk())
            {
                data.Name = previousName;
                ConfigManager.Notify("~r~Could not rename saved vehicle. The previous name was restored.");
                return;
            }
            RequestSavedVehicleMenuRefresh();
            _savedMenu.Visible = true;
            ConfigManager.Notify("~g~Saved vehicle renamed: ~w~" + name);
        }

        private void ConfirmDeleteSavedVehicle(SavedVehicleData data)
        {
            int index = _saved.IndexOf(data);
            if (index < 0) return;

            ConfigManager.Notify(Localization.Get("Vehicle", "DeleteSavedVehiclePrompt", "Type DELETE to confirm the deletion."));
            string confirmation = Game.GetUserInput(10);
            if (!string.Equals(confirmation == null ? string.Empty : confirmation.Trim(), "DELETE", StringComparison.OrdinalIgnoreCase))
            {
                ConfigManager.Notify(Localization.Get("Vehicle", "DeleteSavedVehicleCancelled", "Deletion cancelled."));
                return;
            }

            _saved.RemoveAt(index);
            SortSavedVehicles();
            if (!SaveToDisk())
            {
                _saved.Insert(index, data);
                SortSavedVehicles();
                ConfigManager.Notify(Localization.Get("Vehicle", "DeleteSavedVehicleFailed", "Could not update SavedVehicles.json. Vehicle was kept."));
                return;
            }

            RequestSavedVehicleMenuRefresh();
            // Return to the catalog now; rebuild its list after NativeUI finishes this frame.
            _savedMenu.Visible = true;
            ConfigManager.Notify(Localization.Get("Vehicle", "SavedVehicleDeleted", "Saved vehicle deleted."));
        }

        private void ConfirmDeleteAllSavedVehicles()
        {
            if (_saved.Count == 0) return;

            ConfigManager.Notify(Localization.Get("Vehicle", "DeleteAllSavedVehiclesPrompt", "Type DELETE ALL to permanently clear every saved vehicle."));
            string confirmation = Game.GetUserInput(10);
            if (!string.Equals(confirmation == null ? string.Empty : confirmation.Trim(), "DELETE ALL", StringComparison.OrdinalIgnoreCase))
            {
                ConfigManager.Notify(Localization.Get("Vehicle", "DeleteAllSavedVehiclesCancelled", "Bulk deletion cancelled."));
                return;
            }

            List<SavedVehicleData> previous = new List<SavedVehicleData>(_saved);
            _saved.Clear();
            if (!SaveToDisk())
            {
                _saved.AddRange(previous);
                ConfigManager.Notify(Localization.Get("Vehicle", "DeleteAllSavedVehiclesFailed", "Could not update SavedVehicles.json. All saved vehicles were restored."));
                return;
            }

            RequestSavedVehicleMenuRefresh();
            _savedMenu.Visible = true;
            ConfigManager.Notify(Localization.Get("Vehicle", "AllSavedVehiclesDeleted", "All saved vehicles have been deleted."));
        }

        private void SpawnSavedVehicle(SavedVehicleData data)
        {
            Ped player;
            if (!PlayerStateService.TryGetAliveCharacter(out player))
            {
                ConfigManager.Notify("~r~Player not found.");
                return;
            }
            if (data == null || data.ModelHash == 0)
            {
                ConfigManager.Notify("~r~Saved vehicle data is invalid.");
                return;
            }
            if (_pendingSpawnRequestId != 0)
            {
                ConfigManager.Notify(Localization.Get("Vehicle", "ModelLoading", "~y~A model is already loading."));
                return;
            }

            Model model = new Model(data.ModelHash);
            if (!model.IsInCdImage || !model.IsValid ||
                !Function.Call<bool>(Hash.IS_MODEL_A_VEHICLE, data.ModelHash))
            {
                ConfigManager.Notify("~r~Saved vehicle model is unavailable or invalid.");
                return;
            }

            int playerHandle = player.Handle;
            DiagnosticsManager.LogInfo("SavedVehicles", "Spawn requested: name=" + data.Name + ", modelHash=" + data.ModelHash + ".");
            // Preserve the request record before asynchronous streaming begins.
            DiagnosticsManager.Flush();
            int requestId = 0;
            requestId = ModelStreamingService.Enqueue(model, 10000, delegate(bool loaded)
            {
                if (_pendingSpawnRequestId != requestId) return;
                _pendingSpawnRequestId = 0;
                _pendingSpawnPlayerHandle = 0;

                if (!loaded)
                {
                    ConfigManager.Notify("~r~Saved vehicle model could not be streamed.");
                    DiagnosticsManager.LogWarning("SavedVehicles", "Model streaming timed out or failed for " + data.Name + ".");
                    return;
                }

                Ped activePlayer;
                if (!PlayerStateService.TryGetAliveCharacter(out activePlayer) || activePlayer.Handle != playerHandle)
                {
                    ConfigManager.Notify(Localization.Get("Vehicle", "SpawnCancelled", "~y~Saved vehicle spawn cancelled because the active character changed."));
                    return;
                }

                if (!_saved.Contains(data))
                {
                    ConfigManager.Notify(Localization.Get("Vehicle", "SpawnCancelled", "~y~Saved vehicle spawn cancelled because this entry is no longer available."));
                    return;
                }

                CreateSavedVehicleFromLoadedModel(model, data, activePlayer);
            });

            if (requestId == 0) return;

            _pendingSpawnRequestId = requestId;
            _pendingSpawnPlayerHandle = playerHandle;
            ConfigManager.Notify(Localization.Get("Vehicle", "ModelLoading", "~b~Loading saved vehicle model..."));
        }

        private void CreateSavedVehicleFromLoadedModel(Model model, SavedVehicleData data, Ped player)
        {
            Vehicle vehicle = null;
            bool playerEnteredVehicle = false;
            DiagnosticsManager.LogInfo("SavedVehicles", "Model loaded for " + data.Name + ".");
            try
            {
                if (player == null || !player.Exists() || !model.IsLoaded)
                    throw new InvalidOperationException("Player or streamed vehicle model is no longer available.");

                // Trailers and other seatless vehicles are valid saved vehicles.
                // Query the model before creation and never force the protagonist
                // into a driver seat that does not exist.
                int modelSeatCount = Function.Call<int>((Hash)0x2AD93716F184EDA4, model.Hash);
                if (modelSeatCount < 0) modelSeatCount = 0;

                Vector3 position;
                if (!TryFindSavedVehicleSpawnPosition(player, out position))
                {
                    ConfigManager.Notify("~y~No clear space nearby. Move to an open area and try again.");
                    return;
                }

                vehicle = World.CreateVehicle(model, position, player.Heading);
                if (vehicle == null || !vehicle.Exists())
                {
                    vehicle = null;
                    ConfigManager.Notify("~r~Could not create saved vehicle.");
                    return;
                }

                DiagnosticsManager.LogInfo("SavedVehicles", "Vehicle entity created: handle=" + vehicle.Handle + ".");
                DiagnosticsManager.Flush();
                Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, vehicle.Handle, true, true);
                vehicle.IsPersistent = true;
                vehicle.PlaceOnGround();

                DiagnosticsManager.LogInfo("SavedVehicles", "Customization started: " + data.Name + ".");
                ApplyCustomization(vehicle, data);
                DiagnosticsManager.LogInfo("SavedVehicles", "Customization completed: " + data.Name + ".");

                VehicleModule.TrackSpawnedVehicle(vehicle, true);
                if (modelSeatCount > 0)
                {
                    player.SetIntoVehicle(vehicle, VehicleSeat.Driver);
                    playerEnteredVehicle = player.IsInVehicle() && player.CurrentVehicle.Handle == vehicle.Handle;
                    VehicleModule.ActivateVehicleRadio(vehicle);
                }
                else
                {
                    ConfigManager.Notify("~y~This saved vehicle has no driver seat; it was spawned without entering it.");
                    DiagnosticsManager.LogInfo("SavedVehicles", "Spawned seatless saved vehicle without attempting driver entry: " + data.Name + ".");
                }
                ConfigManager.Notify("~g~Saved vehicle loaded: ~w~" + data.Name);
                DiagnosticsManager.LogInfo("SavedVehicles", "Spawn completed: " + data.Name + ", handle=" + vehicle.Handle + ".");
            }
            catch (Exception ex)
            {
                DiagnosticsManager.LogException("SavedVehicles.Spawn", ex);
                try
                {
                    bool playerIsInside = player != null && player.Exists() &&
                        player.IsInVehicle() && vehicle != null && vehicle.Exists() &&
                        player.CurrentVehicle.Handle == vehicle.Handle;
                    if (vehicle != null && vehicle.Exists() && !playerEnteredVehicle && !playerIsInside)
                    {
                        int handle = vehicle.Handle;
                        Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, handle, true, true);
                        using (OutputArgument vehicleHandle = new OutputArgument(handle))
                            Function.Call(Hash.DELETE_VEHICLE, vehicleHandle);
                    }
                }
                catch (Exception cleanupException)
                {
                    DiagnosticsManager.LogException("SavedVehicles.SpawnCleanup", cleanupException);
                }
                ConfigManager.Notify("~r~Could not load saved vehicle: " + ex.Message);
            }
        }

        private bool TryFindSavedVehicleSpawnPosition(Ped player, out Vector3 position)
        {
            position = Vector3.Zero;
            if (player == null || !player.Exists()) return false;
            float[] offsets = new float[] { 8.0f, 14.0f, 20.0f, 28.0f };
            for (int i = 0; i < offsets.Length; i++)
            {
                Vector3 candidate = player.Position + player.ForwardVector * offsets[i];
                Vehicle[] nearby = World.GetNearbyVehicles(candidate, 8.0f);
                bool blocked = false;
                if (nearby != null)
                {
                    for (int j = 0; j < nearby.Length; j++)
                    {
                        Vehicle other = nearby[j];
                        if (other == null || !other.Exists()) continue;
                        if (World.GetDistance(candidate, other.Position) < 8.0f)
                        {
                            blocked = true;
                            break;
                        }
                    }
                }
                if (!blocked)
                {
                    position = candidate;
                    return true;
                }
            }
            return false;
        }

        public void OnAborted()
        {
            if (_pendingSpawnRequestId != 0)
                ModelStreamingService.Cancel(_pendingSpawnRequestId);
            _pendingSpawnRequestId = 0;
            _pendingSpawnPlayerHandle = 0;
        }

        private void ApplyCustomization(Vehicle vehicle, SavedVehicleData data)
        {
            if (vehicle == null || !vehicle.Exists() || data == null)
                throw new InvalidOperationException("Vehicle or saved customization data is unavailable.");

            int handle = vehicle.Handle;
            Function.Call(Hash.SET_VEHICLE_MOD_KIT, handle, 0);

            // Mod indices are model-specific. Old or edited JSON can contain indices that
            // are not valid for this model, so query the live count before every write.
            if (data.Mods != null)
            {
                int length = Math.Min(data.Mods.Length, 50);
                for (int slot = 0; slot < length; slot++)
                {
                    int mod = data.Mods[slot];
                    if (mod < 0) continue;

                    int availableMods = Function.Call<int>(Hash.GET_NUM_VEHICLE_MODS, handle, slot);
                    if (availableMods > 0 && mod < availableMods)
                        Function.Call(Hash.SET_VEHICLE_MOD, handle, slot, mod,
                            data.ModVariations != null && slot < data.ModVariations.Length && data.ModVariations[slot]);
                }
            }

            if (data.WheelType >= 0 && data.WheelType <= 12)
                Function.Call(Hash.SET_VEHICLE_WHEEL_TYPE, handle, data.WheelType);

            Function.Call(Hash.SET_VEHICLE_COLOURS, handle,
                Clamp(data.PrimaryColor, 0, 159), Clamp(data.SecondaryColor, 0, 159));
            Function.Call(Hash.SET_VEHICLE_EXTRA_COLOURS, handle,
                Clamp(data.PearlescentColor, 0, 159), Clamp(data.WheelColor, 0, 159));

            if (data.WindowTint >= 0 && data.WindowTint <= 6)
                Function.Call(Hash.SET_VEHICLE_WINDOW_TINT, handle, data.WindowTint);
            if (data.PlateStyle >= 0 && data.PlateStyle <= 5)
                Function.Call(Hash.SET_VEHICLE_NUMBER_PLATE_TEXT_INDEX, handle, data.PlateStyle);
            if (!string.IsNullOrEmpty(data.PlateText))
            {
                // GTA V accepts at most eight plate characters. Older or manually
                // edited JSON must not pass an oversized string to the native.
                string plateText = data.PlateText.Trim();
                if (plateText.Length > 8) plateText = plateText.Substring(0, 8);
                Function.Call(Hash.SET_VEHICLE_NUMBER_PLATE_TEXT, handle, plateText);
            }
            if (data.Livery >= 0)
            {
                int liveryCount = Function.Call<int>(Hash.GET_VEHICLE_LIVERY_COUNT, handle);
                if (liveryCount > 0 && data.Livery < liveryCount)
                    Function.Call(Hash.SET_VEHICLE_LIVERY, handle, data.Livery);
            }
            Function.Call(Hash.SET_VEHICLE_TYRES_CAN_BURST, handle, data.CanTiresBurst);

            int[] toggleSlots = new int[] { 18, 20, 22 };
            for (int i = 0; i < toggleSlots.Length; i++)
                Function.Call(Hash.TOGGLE_VEHICLE_MOD, handle, toggleSlots[i],
                    data.ToggleMods != null && i < data.ToggleMods.Length && data.ToggleMods[i]);

            Function.Call(Hash._SET_VEHICLE_NEON_LIGHTS_COLOUR, handle,
                Clamp(data.NeonR, 0, 255), Clamp(data.NeonG, 0, 255), Clamp(data.NeonB, 0, 255));
            if (data.NeonEnabled != null)
            {
                for (int i = 0; i < Math.Min(4, data.NeonEnabled.Length); i++)
                    Function.Call(Hash._SET_VEHICLE_NEON_LIGHT_ENABLED, handle, i, data.NeonEnabled[i]);
            }
            Function.Call(Hash.SET_VEHICLE_TYRE_SMOKE_COLOR, handle,
                Clamp(data.SmokeR, 0, 255), Clamp(data.SmokeG, 0, 255), Clamp(data.SmokeB, 0, 255));

            if (data.ExtraExists != null && data.Extras != null)
            {
                int length = Math.Min(15, Math.Min(data.ExtraExists.Length, data.Extras.Length));
                for (int i = 0; i < length; i++)
                {
                    // Recheck against the newly created model instead of trusting the JSON snapshot.
                    if (data.ExtraExists[i] && Function.Call<bool>(Hash.DOES_EXTRA_EXIST, handle, i))
                        Function.Call(Hash.SET_VEHICLE_EXTRA, handle, i, !data.Extras[i]);
                }
            }
        }

        private static int Clamp(int value, int min, int max)
        {
            return value < min ? min : (value > max ? max : value);
        }

        public void ReloadSettings() { }

        public void OnTick()
        {
            if (!_menuRefreshPending) return;
            _menuRefreshPending = false;
            RefreshSavedVehicleMenu();
        }
    }

    public class SavedVehicleData
    {
        public long Id;
        public string Name;
        public long SavedAtUtcTicks;
        public int ModelHash;
        public int[] Mods;
        public bool[] ModVariations;
        public bool[] ToggleMods;
        public int PrimaryColor;
        public int SecondaryColor;
        public int PearlescentColor;
        public int WheelColor;
        public int WheelType;
        public int WindowTint;
        public int PlateStyle;
        public string PlateText;
        public int Livery;
        public bool CanTiresBurst;
        public bool[] NeonEnabled;
        public int NeonR;
        public int NeonG;
        public int NeonB;
        public int SmokeR;
        public int SmokeG;
        public int SmokeB;
        public bool[] Extras;
        public bool[] ExtraExists;
    }
}

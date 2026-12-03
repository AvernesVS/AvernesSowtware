using AvernesTreiner.Core;
using GTA;
using NativeUI;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace AvernesTreiner.Modules
{
    /// <summary>
    /// Persistent shortcuts to existing menu actions. Favorites navigate to the
    /// original menu item; they do not duplicate or reimplement the action.
    /// </summary>
    public class FavoritesModule : IAvernesModule
    {
        private const int MaximumFavorites = 100;
        private static string StoragePath
        {
            get { return Path.Combine(ConfigManager.UserDataDirectoryPath, "Favorites.json"); }
        }

        private readonly List<FavoriteEntry> _favorites = new List<FavoriteEntry>();
        private readonly Dictionary<UIMenuItem, FavoriteEntry> _favoriteMenuEntries =
            new Dictionary<UIMenuItem, FavoriteEntry>();
        private MenuPool _menuPool;
        private UIMenu _mainMenu;
        private UIMenu _favoritesMenu;
        private bool _loaded;
        private bool _storageRecoveryRequired;
        private readonly JavaScriptSerializer _serializer = new JavaScriptSerializer();

        private sealed class FavoriteEntry
        {
            public int MenuIndex { get; set; }
            public int ItemIndex { get; set; }
            public string MenuSubtitle { get; set; }
            public string ItemText { get; set; }
            public string ItemDescription { get; set; }
            public string Language { get; set; }
            public string Version { get; set; }
        }

        public string Name { get { return "Favorites"; } }

        public void Initialize(UIMenu mainMenu, MenuPool menuPool)
        {
            _menuPool = menuPool;
            _mainMenu = mainMenu;
            _favoritesMenu = menuPool.AddSubMenu(mainMenu,
                Localization.Get("General", "SubmenuFavorites", "Favorite Functions"));
            LoadIfNeeded();
            RebuildMenu();
        }

        public void ReloadSettings() { }
        public void OnTick() { }

        /// <summary>
        /// F9 toggles the selected action in/out of Favorites, or removes the
        /// selected shortcut while the Favorites menu itself is open.
        /// </summary>
        public bool HandleFavoriteHotkey()
        {
            if (_menuPool == null || _favoritesMenu == null) return false;

            if (_favoritesMenu.Visible)
            {
                int selected = _favoritesMenu.CurrentSelection;
                FavoriteEntry entry;
                if (selected >= 0 && selected < _favoritesMenu.MenuItems.Count &&
                    _favoriteMenuEntries.TryGetValue(_favoritesMenu.MenuItems[selected], out entry))
                {
                    _favorites.Remove(entry);
                    if (Save())
                    {
                        ConfigManager.Notify(Localization.Get("Favorites", "Removed", "~y~Favorite removed."));
                    }
                    else
                    {
                        _favorites.Add(entry);
                        ConfigManager.Notify(Localization.Get("Favorites", "SaveFailed", "~r~Could not save Favorites.json."));
                    }
                    RebuildMenu();
                    return true;
                }
                return false;
            }

            List<UIMenu> menus = _menuPool.ToList();
            for (int menuIndex = 0; menuIndex < menus.Count; menuIndex++)
            {
                UIMenu menu = menus[menuIndex];
                if (menu == null || !menu.Visible || menu == _mainMenu || menu == _favoritesMenu ||
                    menu.MenuItems == null || menu.MenuItems.Count == 0)
                    continue;

                int itemIndex = menu.CurrentSelection;
                if (itemIndex < 0 || itemIndex >= menu.MenuItems.Count) return false;

                UIMenuItem item = menu.MenuItems[itemIndex];
                if (item == null || !item.Enabled) return false;
                string menuSubtitle = menu.Subtitle == null ? string.Empty : menu.Subtitle.Caption;
                if (string.IsNullOrWhiteSpace(menuSubtitle)) return false;

                FavoriteEntry existing = FindFavorite(menuIndex, itemIndex, menuSubtitle, item.Text);
                if (existing != null)
                {
                    _favorites.Remove(existing);
                    if (Save())
                    {
                        ConfigManager.Notify(Localization.Get("Favorites", "Removed", "~y~Favorite removed."));
                        RebuildMenu();
                    }
                    else
                    {
                        _favorites.Add(existing);
                        ConfigManager.Notify(Localization.Get("Favorites", "SaveFailed", "~r~Could not save Favorites.json."));
                    }
                    return true;
                }

                if (_favorites.Count >= MaximumFavorites)
                {
                    ConfigManager.Notify(Localization.Get("Favorites", "LimitReached", "~y~Favorites limit reached."));
                    return true;
                }

                FavoriteEntry added = new FavoriteEntry
                {
                    MenuIndex = menuIndex,
                    ItemIndex = itemIndex,
                    MenuSubtitle = menuSubtitle,
                    ItemText = item.Text ?? string.Empty,
                    ItemDescription = item.Description ?? string.Empty,
                    Language = ConfigManager.Language,
                    Version = ConfigManager.Version
                };
                _favorites.Add(added);
                if (Save())
                {
                    ConfigManager.Notify(Localization.Get("Favorites", "Added", "~g~Added to Favorites."));
                    RebuildMenu();
                }
                else
                {
                    _favorites.Remove(added);
                    ConfigManager.Notify(Localization.Get("Favorites", "SaveFailed", "~r~Could not save Favorites.json."));
                }
                return true;
            }

            return false;
        }

        private FavoriteEntry FindFavorite(int menuIndex, int itemIndex, string subtitle, string itemText)
        {
            for (int i = 0; i < _favorites.Count; i++)
            {
                FavoriteEntry entry = _favorites[i];
                bool sameMenuAndItem = entry.MenuIndex == menuIndex && entry.ItemIndex == itemIndex &&
                    string.Equals(entry.MenuSubtitle, subtitle, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(entry.ItemText, itemText, StringComparison.OrdinalIgnoreCase);
                if (sameMenuAndItem) return entry;
                if (string.Equals(entry.MenuSubtitle, subtitle, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(entry.ItemText, itemText, StringComparison.OrdinalIgnoreCase))
                    return entry;
            }
            return null;
        }

        private void RebuildMenu()
        {
            if (_favoritesMenu == null) return;
            _favoriteMenuEntries.Clear();
            _favoritesMenu.Clear();

            if (_favorites.Count == 0)
            {
                UIMenuItem empty = new UIMenuItem(
                    Localization.Get("Favorites", "Empty", "No favorites yet"),
                    Localization.Get("Favorites", "EmptyDesc", "Open any menu item and press F9 to add it."));
                empty.Enabled = false;
                _favoritesMenu.AddItem(empty);
            }
            else
            {
                for (int i = 0; i < _favorites.Count; i++)
                {
                    FavoriteEntry entry = _favorites[i];
                    string label = string.IsNullOrWhiteSpace(entry.ItemText) ? "Favorite " + (i + 1) : entry.ItemText;
                    string description = entry.MenuSubtitle;
                    if (!string.IsNullOrWhiteSpace(entry.ItemDescription))
                        description += " — " + entry.ItemDescription;

                    UIMenuItem favoriteItem = new UIMenuItem(label, description);
                    favoriteItem.Activated += (sender, selected) => OpenFavorite(entry);
                    _favoriteMenuEntries[favoriteItem] = entry;
                    _favoritesMenu.AddItem(favoriteItem);
                }
            }

            UIMenuItem hint = new UIMenuItem(
                Localization.Get("Favorites", "Hotkey", "F9 — Add / Remove Favorite"),
                Localization.Get("Favorites", "HotkeyDesc", "Press F9 while an item is selected to add or remove it."));
            hint.Enabled = false;
            _favoritesMenu.AddItem(hint);
            _favoritesMenu.RefreshIndex();
        }

        private void OpenFavorite(FavoriteEntry favorite)
        {
            if (_menuPool == null || favorite == null) return;
            List<UIMenu> menus = _menuPool.ToList();
            UIMenu targetMenu = null;
            int targetItemIndex = -1;

            // Prefer a subtitle match, then verify the exact item label. A language
            // change can alter both labels, so the saved menu/item index is a fallback
            // only when it still identifies a populated menu.
            for (int i = 0; i < menus.Count; i++)
            {
                UIMenu candidate = menus[i];
                if (candidate == null || candidate == _favoritesMenu || candidate.MenuItems == null) continue;
                string subtitle = candidate.Subtitle == null ? string.Empty : candidate.Subtitle.Caption;
                if (!string.Equals(subtitle, favorite.MenuSubtitle, StringComparison.OrdinalIgnoreCase)) continue;
                targetMenu = candidate;
                targetItemIndex = FindItemIndex(candidate, favorite);
                if (targetItemIndex >= 0) break;
                targetMenu = null;
            }

            if (targetMenu == null && favorite.MenuIndex >= 0 && favorite.MenuIndex < menus.Count)
            {
                UIMenu candidate = menus[favorite.MenuIndex];
                int found = FindItemIndex(candidate, favorite);
                if (found >= 0)
                {
                    targetMenu = candidate;
                    targetItemIndex = found;
                }
                else if (string.Equals(favorite.Version, ConfigManager.Version, StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(favorite.Language, ConfigManager.Language, StringComparison.OrdinalIgnoreCase) &&
                    candidate != null && candidate != _favoritesMenu && candidate.MenuItems != null &&
                    favorite.ItemIndex >= 0 && favorite.ItemIndex < candidate.MenuItems.Count)
                {
                    // Localized text changed, but the menu structure is unchanged. Use the
                    // saved position once, then rewrite the favorite with the current labels.
                    targetMenu = candidate;
                    targetItemIndex = favorite.ItemIndex;
                    UIMenuItem refreshed = candidate.MenuItems[targetItemIndex];
                    favorite.MenuSubtitle = candidate.Subtitle == null ? string.Empty : candidate.Subtitle.Caption;
                    favorite.ItemText = refreshed.Text ?? string.Empty;
                    favorite.ItemDescription = refreshed.Description ?? string.Empty;
                    favorite.Language = ConfigManager.Language;
                    favorite.Version = ConfigManager.Version;
                    Save();
                }
            }

            if (targetMenu == null || targetItemIndex < 0)
            {
                ConfigManager.Notify(Localization.Get("Favorites", "Unavailable", "~y~This favorite is no longer available. Remove it with F9."));
                return;
            }

            _menuPool.CloseAllMenus();
            targetMenu.CurrentSelection = targetItemIndex;
            targetMenu.Visible = true;
        }

        private static int FindItemIndex(UIMenu menu, FavoriteEntry favorite)
        {
            if (menu == null || menu.MenuItems == null) return -1;

            if (favorite.ItemIndex >= 0 && favorite.ItemIndex < menu.MenuItems.Count)
            {
                UIMenuItem atIndex = menu.MenuItems[favorite.ItemIndex];
                if (MatchesItem(atIndex, favorite)) return favorite.ItemIndex;
            }

            for (int i = 0; i < menu.MenuItems.Count; i++)
                if (MatchesItem(menu.MenuItems[i], favorite)) return i;

            return -1;
        }

        private static bool MatchesItem(UIMenuItem item, FavoriteEntry favorite)
        {
            if (item == null || favorite == null) return false;
            return string.Equals(item.Text, favorite.ItemText, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(item.Description ?? string.Empty, favorite.ItemDescription ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        }

        private void LoadIfNeeded()
        {
            if (_loaded) return;
            _loaded = true;

            string[] candidates = new string[] { StoragePath, StoragePath + ".bak" };
            bool anyCandidateExists = File.Exists(candidates[0]) || File.Exists(candidates[1]);
            for (int i = 0; i < candidates.Length; i++)
            {
                string path = candidates[i];
                if (!File.Exists(path)) continue;
                try
                {
                    List<FavoriteEntry> entries = _serializer.Deserialize<List<FavoriteEntry>>(File.ReadAllText(path, Encoding.UTF8));
                    if (entries == null) throw new InvalidDataException("Favorites catalog contains an invalid JSON document.");

                    _favorites.Clear();
                    for (int j = 0; j < entries.Count && _favorites.Count < MaximumFavorites; j++)
                    {
                        FavoriteEntry entry = entries[j];
                        if (entry == null || string.IsNullOrWhiteSpace(entry.ItemText) || string.IsNullOrWhiteSpace(entry.MenuSubtitle))
                            continue;
                        _favorites.Add(entry);
                    }

                    if (i == 1)
                    {
                        // Preserve the damaged primary before restoring the known-good backup.
                        try
                        {
                            if (File.Exists(StoragePath))
                            {
                                string corrupt = StoragePath + ".corrupt-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
                                File.Copy(StoragePath, corrupt, false);
                            }
                            File.Copy(path, StoragePath, true);
                        }
                        catch (Exception restoreException)
                        {
                            _storageRecoveryRequired = true;
                            DiagnosticsManager.LogException("Favorites.BackupRestore", restoreException);
                        }
                    }
                    return;
                }
                catch (Exception ex)
                {
                    DiagnosticsManager.LogException("Favorites.Load", ex);
                    if (i == 0)
                    {
                        try
                        {
                            string corrupt = StoragePath + ".corrupt-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
                            File.Copy(StoragePath, corrupt, false);
                        }
                        catch (Exception copyException)
                        {
                            DiagnosticsManager.LogException("Favorites.BackupCorrupt", copyException);
                        }
                    }
                }
            }

            // Do not turn two unreadable existing files into an empty catalog that
            // can later overwrite the only remaining recovery material.
            if (anyCandidateExists)
            {
                _storageRecoveryRequired = true;
                DiagnosticsManager.LogWarning("Favorites",
                    "Favorites files are unreadable; automatic writes are disabled to preserve the originals.");
                ConfigManager.Notify("~r~Favorites data is damaged. Original files have been preserved; saving is disabled.");
            }
        }

        private bool IsValidFavoritesFile(string path)
        {
            try
            {
                if (!File.Exists(path)) return false;
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                List<FavoriteEntry> entries = serializer.Deserialize<List<FavoriteEntry>>(
                    File.ReadAllText(path, Encoding.UTF8));
                return entries != null;
            }
            catch { return false; }
        }

        private bool Save()
        {
            if (_storageRecoveryRequired) return false;

            string temporaryPath = StoragePath + ".tmp";
            string backupPath = StoragePath + ".bak";
            string previousBackupPath = StoragePath + ".bak.previous";
            bool previousBackupMoved = false;
            try
            {
                string directory = Path.GetDirectoryName(StoragePath);
                if (!Directory.Exists(directory)) Directory.CreateDirectory(directory);

                JavaScriptSerializer serializer = new JavaScriptSerializer();
                string json = serializer.Serialize(_favorites);
                File.WriteAllText(temporaryPath, json, new UTF8Encoding(false));

                if (File.Exists(StoragePath))
                {
                    if (!IsValidFavoritesFile(StoragePath))
                    {
                        string corruptPath = StoragePath + ".corrupt-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
                        File.Copy(StoragePath, corruptPath, false);
                        _storageRecoveryRequired = true;
                        throw new InvalidDataException("Favorites.json became unreadable; refusing to replace it.");
                    }

                    // Preserve the last backup until the next atomic replacement succeeds.
                    if (File.Exists(backupPath))
                    {
                        if (File.Exists(previousBackupPath)) File.Delete(previousBackupPath);
                        File.Move(backupPath, previousBackupPath);
                        previousBackupMoved = true;
                    }

                    try
                    {
                        File.Replace(temporaryPath, StoragePath, backupPath);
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
                    File.Move(temporaryPath, StoragePath);
                }
                return true;
            }
            catch (Exception ex)
            {
                DiagnosticsManager.LogException("Favorites.Save", ex);
                try { if (File.Exists(temporaryPath)) File.Delete(temporaryPath); } catch { }
                return false;
            }
        }
    }
}

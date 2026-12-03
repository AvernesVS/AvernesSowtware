using AvernesTreiner.Core;
using GTA;
using GTA.Native;
using NativeUI;
using System.Collections.Generic;
using System;

namespace AvernesTreiner.Modules
{
    /// <summary>
    /// Story Mode-safe appearance editor. It changes clothing components and props
    /// on the existing protagonist ped; it never replaces the ped model.
    /// </summary>
    public class SkinChangerModule : IAvernesModule
    {
        private UIMenuListItem _componentItem;
        private UIMenuListItem _drawableItem;
        private UIMenuListItem _textureItem;
        private UIMenuListItem _propItem;
        private UIMenuListItem _propDrawableItem;
        private UIMenuListItem _propTextureItem;
        private bool _isRefreshingSelection;
        private readonly List<int> _componentDrawableValues = new List<int>();
        private static int _franklinModelHash;
        private static bool _franklinModelHashInitialized;

        // These slots are independent of the selected top/undershirt. GTA may
        // silently reset them while applying a clothing drawable, so retain the
        // player's exact choices and restore them only when the game changed them.
        private static readonly int[] IndependentComponentIds = new int[] { 1, 5, 9, 10 };

        private sealed class ComponentSnapshot
        {
            public int ComponentId;
            public int Drawable;
            public int Texture;
        }

        private static readonly int[] PropIds = new int[] { 0, 1, 2, 6, 7 };
        private static readonly string[] ComponentNames = new string[]
        {
            "Face", "Mask", "Hair", "Torso", "Legs", "Bags", "Shoes",
            "Accessories", "Undershirt", "Armor", "Decals", "Tops"
        };
        private static readonly string[] PropNames = new string[]
        {
            "Hats", "Glasses", "Ears", "Watches", "Bracelets"
        };

        public string Name { get { return "SkinChanger"; } }

        public void Initialize(UIMenu mainMenu, MenuPool menuPool)
        {
            UIMenu appearanceMenu = menuPool.AddSubMenu(
                mainMenu,
                Localization.Get("General", "SubmenuSkin", "Character Appearance (Safe Mode)"));

            UIMenuItem info = new UIMenuItem(
                Localization.Get("Skins", "SafeModeTitle", "Story Mode-safe appearance editor"),
                Localization.Get("Skins", "SafeModeDesc",
                    "Edits clothing and accessories on the current protagonist without changing the character model."));
            appearanceMenu.AddItem(info);
            var resetAppearance = new UIMenuItem(
                Localization.Get("Skins", "ResetAppearance", "Reset appearance"),
                Localization.Get("Skins", "ResetAppearanceDesc", "Restore the character model's default outfit and remove all accessories."));
            resetAppearance.Activated += (sender, selected) => ResetAppearance();
            appearanceMenu.AddItem(resetAppearance);

            var componentNames = new List<object>();
            for (int i = 0; i < ComponentNames.Length; i++)
                componentNames.Add(Localization.Get("Skins", "Component" + i, ComponentNames[i]));

            _componentItem = new UIMenuListItem(
                Localization.Get("Skins", "Component", "Clothing component"),
                componentNames, 11,
                Localization.Get("Skins", "ComponentDesc", "Select a clothing component to edit."));
            appearanceMenu.AddItem(_componentItem);

            _drawableItem = new UIMenuListItem(
                Localization.Get("Skins", "Drawable", "Style"), BuildNumberList(256), 0,
                Localization.Get("Skins", "DrawableDesc", "Select the clothing style."));
            appearanceMenu.AddItem(_drawableItem);

            _textureItem = new UIMenuListItem(
                Localization.Get("Skins", "Texture", "Texture"), BuildNumberList(64), 0,
                Localization.Get("Skins", "TextureDesc", "Select the clothing texture."));
            appearanceMenu.AddItem(_textureItem);

            appearanceMenu.AddItem(new UIMenuItem(
                Localization.Get("Skins", "PropsHeader", "Accessories"),
                Localization.Get("Skins", "PropsDesc", "Edit hats, glasses, ears, watches and bracelets.")));

            var propNames = new List<object>();
            for (int i = 0; i < PropNames.Length; i++)
                propNames.Add(Localization.Get("Skins", "Prop" + i, PropNames[i]));

            _propItem = new UIMenuListItem(
                Localization.Get("Skins", "Prop", "Accessory"),
                propNames, 0,
                Localization.Get("Skins", "PropDesc", "Select an accessory slot."));
            appearanceMenu.AddItem(_propItem);

            var propDrawableNames = BuildNumberList(257);
            propDrawableNames[0] = Localization.Get("Skins", "None", "None");
            _propDrawableItem = new UIMenuListItem(
                Localization.Get("Skins", "PropStyle", "Accessory style"),
                propDrawableNames, 0,
                Localization.Get("Skins", "PropStyleDesc", "Select None to remove the accessory."));
            appearanceMenu.AddItem(_propDrawableItem);

            _propTextureItem = new UIMenuListItem(
                Localization.Get("Skins", "PropTexture", "Accessory texture"),
                BuildNumberList(64), 0,
                Localization.Get("Skins", "PropTextureDesc", "Select the accessory texture."));
            appearanceMenu.AddItem(_propTextureItem);

            _componentItem.OnListChanged += (sender, index) => { if (!_isRefreshingSelection) RefreshComponentSelection(); };
            _drawableItem.OnListChanged += (sender, index) =>
            {
                if (!_isRefreshingSelection && index >= 0 && index < _componentDrawableValues.Count)
                    ApplyComponentDrawable(_componentDrawableValues[index]);
            };
            _textureItem.OnListChanged += (sender, index) => { if (!_isRefreshingSelection) ApplyComponentTexture(index); };
            _propItem.OnListChanged += (sender, index) => { if (!_isRefreshingSelection) RefreshPropSelection(); };
            _propDrawableItem.OnListChanged += (sender, index) => { if (!_isRefreshingSelection) ApplyPropDrawable(index - 1); };
            _propTextureItem.OnListChanged += (sender, index) => { if (!_isRefreshingSelection) ApplyPropTexture(index); };

            appearanceMenu.OnMenuOpen += (sender) => RefreshAllSelections();
            DiagnosticsManager.LogInfo("SkinChanger", "Safe appearance editor initialized for the current protagonist model.");
        }

        private static List<object> BuildNumberList(int count)
        {
            var values = new List<object>(count);
            for (int i = 0; i < count; i++) values.Add(i);
            return values;
        }

        private bool TryGetPed(out Ped ped)
        {
            if (!PlayerStateService.TryGetAliveCharacter(out ped))
            {
                ConfigManager.Notify("~y~Appearance editor requires a living Story Mode protagonist.");
                return false;
            }
            return true;
        }

        private void RefreshAllSelections()
        {
            Ped ped;
            if (!TryGetPed(out ped)) return;

            RefreshComponentSelection();
            RefreshPropSelection();
        }

        private void RefreshComponentSelection()
        {
            Ped ped;
            if (!TryGetPed(out ped)) return;
            int component = Clamp(_componentItem.Index, 0, ComponentNames.Length - 1);
            int drawableCount = Math.Max(0, Function.Call<int>((Hash)0x27561561732A7842, ped.Handle, component));
            int drawable = Function.Call<int>((Hash)0x67F3780DD425D4FC, ped.Handle, component);
            _componentDrawableValues.Clear();
            bool isFranklin = IsFranklinPed(ped);
            for (int candidate = 0; candidate < drawableCount; candidate++)
            {
                if (!IsKnownBrokenFranklinVariation(isFranklin, component, candidate))
                    _componentDrawableValues.Add(candidate);
            }
            int selectedDrawableIndex = _componentDrawableValues.IndexOf(drawable);
            int textureDrawable = drawable;
            if (selectedDrawableIndex < 0)
            {
                selectedDrawableIndex = 0;
                if (_componentDrawableValues.Count > 0)
                    textureDrawable = _componentDrawableValues[0];
            }
            SetComponentDrawableItems(selectedDrawableIndex);
            int textureCount = drawableCount == 0 || _componentDrawableValues.Count == 0 ? 0 : Math.Max(0,
                Function.Call<int>((Hash)0x8F7156A3142A6BAD, ped.Handle, component, textureDrawable));
            int texture = textureDrawable == drawable
                ? Function.Call<int>((Hash)0x04A355E041E004E6, ped.Handle, component)
                : 0;
            SetNumericItems(_textureItem, textureCount, texture);
        }

        private void ApplyComponentDrawable(int drawable)
        {
            Ped ped;
            if (!TryGetPed(out ped)) return;
            int component = Clamp(_componentItem.Index, 0, ComponentNames.Length - 1);
            int count = Function.Call<int>((Hash)0x27561561732A7842, ped.Handle, component);
            if (drawable < 0 || drawable >= count ||
                IsKnownBrokenFranklinVariation(IsFranklinPed(ped), component, drawable) ||
                !Function.Call<bool>((Hash)0xE825F6B6CEA7671D, ped.Handle, component, drawable, 0))
            {
                RefreshComponentSelection();
                ConfigManager.Notify("~y~That clothing style is not available for this character.");
                return;
            }

            List<ComponentSnapshot> independentComponents =
                (component == 8 || component == 11) ? CaptureIndependentComponents(ped) : null;

            Function.Call((Hash)0x262B14F48D29DE80, ped.Handle, component, drawable, 0, 0);
            int applied = Function.Call<int>((Hash)0x67F3780DD425D4FC, ped.Handle, component);
            if (applied != drawable)
            {
                RefreshComponentSelection();
                ConfigManager.Notify("~r~The game rejected this clothing style.");
                DiagnosticsManager.LogWarning("SkinChanger", "Clothing drawable rejected: component=" + component + ", drawable=" + drawable + ".");
                return;
            }
            if (component == 8 || component == 11)
            {
                // Changing tops/undershirts must not reset independently selected
                // masks, bags, armor and decals. Repair the torso first, then restore
                // the exact independent selections after dependent adjustments.
                EnsureTorsoVariationValid(ped);
                RestoreIndependentComponents(ped, independentComponents);
            }
            RefreshComponentSelection();
            DiagnosticsManager.LogInfo("SkinChanger", "Clothing changed: component=" + component + ", drawable=" + drawable + ".");
            ConfigManager.Notify("~g~Appearance updated.");
        }

        private void ApplyComponentTexture(int texture)
        {
            Ped ped;
            if (!TryGetPed(out ped)) return;
            int component = Clamp(_componentItem.Index, 0, ComponentNames.Length - 1);
            int drawable = Function.Call<int>((Hash)0x67F3780DD425D4FC, ped.Handle, component);
            int count = Function.Call<int>((Hash)0x8F7156A3142A6BAD, ped.Handle, component, drawable);
            if (IsKnownBrokenFranklinVariation(IsFranklinPed(ped), component, drawable) ||
                count <= 0 || texture < 0 || texture >= count ||
                !Function.Call<bool>((Hash)0xE825F6B6CEA7671D, ped.Handle, component, drawable, texture))
            {
                RefreshComponentSelection();
                ConfigManager.Notify("~y~That texture is not available for this clothing style.");
                return;
            }

            Function.Call((Hash)0x262B14F48D29DE80, ped.Handle, component, drawable, texture, 0);
            int appliedTexture = Function.Call<int>((Hash)0x04A355E041E004E6, ped.Handle, component);
            if (appliedTexture != texture)
            {
                RefreshComponentSelection();
                ConfigManager.Notify("~r~The game rejected this clothing texture.");
                DiagnosticsManager.LogWarning("SkinChanger", "Clothing texture rejected: component=" + component + ", texture=" + texture + ".");
                return;
            }
            RefreshComponentSelection();
            DiagnosticsManager.LogInfo("SkinChanger", "Clothing texture changed: component=" + component + ", texture=" + texture + ".");
            ConfigManager.Notify("~g~Appearance texture updated.");
        }

        private void RefreshPropSelection()
        {
            Ped ped;
            if (!TryGetPed(out ped)) return;
            int slot = Clamp(_propItem.Index, 0, PropIds.Length - 1);
            int propId = PropIds[slot];
            int drawable = Function.Call<int>((Hash)0x898CC20EA75BACD8, ped.Handle, propId);
            int drawableCount = Math.Max(0, Function.Call<int>((Hash)0x5FAF9754E789FB47, ped.Handle, propId));
            SetPropDrawableItems(drawableCount, drawable);
            int textureCount = drawable < 0 ? 0 : Math.Max(0,
                Function.Call<int>((Hash)0xA6E7F1CEB523E171, ped.Handle, propId, drawable));
            int texture = drawable < 0 ? 0 : Function.Call<int>((Hash)0xE131A28626F81AB2, ped.Handle, propId);
            SetNumericItems(_propTextureItem, textureCount, texture);
        }

        private void ApplyPropDrawable(int drawable)
        {
            Ped ped;
            if (!TryGetPed(out ped)) return;
            int propId = PropIds[Clamp(_propItem.Index, 0, PropIds.Length - 1)];
            if (drawable < 0)
            {
                Function.Call((Hash)0x0943E5B8E078E76E, ped.Handle, propId);
                RefreshPropSelection();
                DiagnosticsManager.LogInfo("SkinChanger", "Accessory removed: prop=" + propId + ".");
                return;
            }

            int count = Function.Call<int>((Hash)0x5FAF9754E789FB47, ped.Handle, propId);
            if (drawable >= count)
            {
                RefreshPropSelection();
                ConfigManager.Notify("~y~That accessory is not available for this character.");
                return;
            }
            Function.Call((Hash)0x93376B65A266EB5F, ped.Handle, propId, drawable, 0, true);
            int applied = Function.Call<int>((Hash)0x898CC20EA75BACD8, ped.Handle, propId);
            if (applied != drawable)
            {
                RefreshPropSelection();
                ConfigManager.Notify("~r~The game rejected this accessory.");
                DiagnosticsManager.LogWarning("SkinChanger", "Accessory drawable rejected: prop=" + propId + ", drawable=" + drawable + ".");
                return;
            }
            RefreshPropSelection();
            DiagnosticsManager.LogInfo("SkinChanger", "Accessory changed: prop=" + propId + ", drawable=" + drawable + ".");
            ConfigManager.Notify("~g~Accessory updated.");
        }

        private void ApplyPropTexture(int texture)
        {
            Ped ped;
            if (!TryGetPed(out ped)) return;
            int propId = PropIds[Clamp(_propItem.Index, 0, PropIds.Length - 1)];
            int drawable = Function.Call<int>((Hash)0x898CC20EA75BACD8, ped.Handle, propId);
            if (drawable < 0) { RefreshPropSelection(); return; }
            int count = Function.Call<int>((Hash)0xA6E7F1CEB523E171, ped.Handle, propId, drawable);
            if (count <= 0 || texture < 0 || texture >= count)
            {
                RefreshPropSelection();
                ConfigManager.Notify("~y~That accessory texture is not available.");
                return;
            }
            Function.Call((Hash)0x93376B65A266EB5F, ped.Handle, propId, drawable, texture, true);
            int appliedTexture = Function.Call<int>((Hash)0xE131A28626F81AB2, ped.Handle, propId);
            if (appliedTexture != texture)
            {
                RefreshPropSelection();
                ConfigManager.Notify("~r~The game rejected this accessory texture.");
                DiagnosticsManager.LogWarning("SkinChanger", "Accessory texture rejected: prop=" + propId + ", texture=" + texture + ".");
                return;
            }
            RefreshPropSelection();
            DiagnosticsManager.LogInfo("SkinChanger", "Accessory texture changed: prop=" + propId + ", texture=" + texture + ".");
            ConfigManager.Notify("~g~Accessory texture updated.");
        }

        private bool IsFranklinPed(Ped ped)
        {
            if (ped == null || !ped.Exists()) return false;
            if (!_franklinModelHashInitialized)
            {
                _franklinModelHash = Function.Call<int>(Hash.GET_HASH_KEY, "player_one");
                _franklinModelHashInitialized = _franklinModelHash != 0;
            }
            return _franklinModelHashInitialized &&
                Function.Call<int>(Hash.GET_ENTITY_MODEL, ped.Handle) == _franklinModelHash;
        }

        private bool IsKnownBrokenFranklinVariation(bool isFranklin, int component, int drawable)
        {
            if (!isFranklin) return false;

            // User-confirmed broken component/drawable combinations on GTA V Legacy
            // build 1.0.2245.0. Keep them out of Franklin's selector instead of
            // allowing known mesh/slot corruption to be applied again.
            if (component == 11 && (drawable == 1 || drawable == 2 || drawable == 3 ||
                drawable == 4 || drawable == 5 || drawable == 9)) return true;
            if (component == 3 && (drawable == 2 || drawable == 6 || drawable == 10 ||
                drawable == 18 || drawable == 21 || drawable == 22 || drawable == 23)) return true;
            if (component == 4 && (drawable == 5 || drawable == 9)) return true;
            if (component == 8 && (drawable >= 1 && drawable <= 5 || drawable == 12)) return true;
            if (component == 9 && (drawable == 1 || drawable == 6)) return true;
            if (component == 2 && drawable == 5) return true;
            return false;
        }

        private List<ComponentSnapshot> CaptureIndependentComponents(Ped ped)
        {
            var snapshots = new List<ComponentSnapshot>(IndependentComponentIds.Length);
            if (ped == null || !ped.Exists()) return snapshots;

            for (int i = 0; i < IndependentComponentIds.Length; i++)
            {
                int component = IndependentComponentIds[i];
                snapshots.Add(new ComponentSnapshot
                {
                    ComponentId = component,
                    Drawable = Function.Call<int>((Hash)0x67F3780DD425D4FC, ped.Handle, component),
                    Texture = Function.Call<int>((Hash)0x04A355E041E004E6, ped.Handle, component)
                });
            }
            return snapshots;
        }

        private void RestoreIndependentComponents(Ped ped, List<ComponentSnapshot> snapshots)
        {
            if (ped == null || !ped.Exists() || snapshots == null) return;

            for (int i = 0; i < snapshots.Count; i++)
            {
                ComponentSnapshot snapshot = snapshots[i];
                int currentDrawable = Function.Call<int>((Hash)0x67F3780DD425D4FC, ped.Handle, snapshot.ComponentId);
                int currentTexture = Function.Call<int>((Hash)0x04A355E041E004E6, ped.Handle, snapshot.ComponentId);
                if (currentDrawable == snapshot.Drawable && currentTexture == snapshot.Texture)
                    continue;

                bool valid = snapshot.Drawable >= 0 &&
                    Function.Call<bool>((Hash)0xE825F6B6CEA7671D, ped.Handle,
                        snapshot.ComponentId, snapshot.Drawable, snapshot.Texture);
                if (!valid)
                {
                    DiagnosticsManager.LogWarning("SkinChanger",
                        "Could not preserve component " + snapshot.ComponentId +
                        ": the previous drawable/texture is no longer valid after the clothing change.");
                    continue;
                }

                Function.Call((Hash)0x262B14F48D29DE80, ped.Handle,
                    snapshot.ComponentId, snapshot.Drawable, snapshot.Texture, 0);

                int restoredDrawable = Function.Call<int>((Hash)0x67F3780DD425D4FC, ped.Handle, snapshot.ComponentId);
                int restoredTexture = Function.Call<int>((Hash)0x04A355E041E004E6, ped.Handle, snapshot.ComponentId);
                if (restoredDrawable != snapshot.Drawable || restoredTexture != snapshot.Texture)
                {
                    DiagnosticsManager.LogWarning("SkinChanger",
                        "GTA rejected restoration of component " + snapshot.ComponentId + ".");
                }
            }
        }

        private void EnsureTorsoVariationValid(Ped ped)
        {
            const int torsoComponent = 3;
            int drawable = Function.Call<int>((Hash)0x67F3780DD425D4FC, ped.Handle, torsoComponent);
            int texture = Function.Call<int>((Hash)0x04A355E041E004E6, ped.Handle, torsoComponent);
            bool isFranklin = IsFranklinPed(ped);
            if (!IsKnownBrokenFranklinVariation(isFranklin, torsoComponent, drawable) &&
                Function.Call<bool>((Hash)0xE825F6B6CEA7671D, ped.Handle, torsoComponent, drawable, texture))
                return;

            int drawableCount = Function.Call<int>((Hash)0x27561561732A7842, ped.Handle, torsoComponent);
            int probes = 0;
            const int maximumProbes = 128;
            for (int candidateDrawable = 0; candidateDrawable < drawableCount; candidateDrawable++)
            {
                if (IsKnownBrokenFranklinVariation(isFranklin, torsoComponent, candidateDrawable))
                    continue;
                int textureCount = Function.Call<int>((Hash)0x8F7156A3142A6BAD, ped.Handle, torsoComponent, candidateDrawable);
                for (int candidateTexture = 0; candidateTexture < textureCount; candidateTexture++)
                {
                    if (probes++ >= maximumProbes)
                    {
                        DiagnosticsManager.LogWarning("SkinChanger",
                            "Torso fallback scan reached its safety limit; current appearance was left unchanged.");
                        return;
                    }
                    if (!Function.Call<bool>((Hash)0xE825F6B6CEA7671D, ped.Handle, torsoComponent, candidateDrawable, candidateTexture)) continue;
                    Function.Call((Hash)0x262B14F48D29DE80, ped.Handle, torsoComponent, candidateDrawable, candidateTexture, 0);
                    DiagnosticsManager.LogInfo("SkinChanger", "Invalid torso variation was replaced with the first safe model variation.");
                    return;
                }
            }
            DiagnosticsManager.LogWarning("SkinChanger", "No safe torso variation was found within the bounded fallback scan.");
        }

        private void SetComponentDrawableItems(int selectedIndex)
        {
            if (_drawableItem == null) return;
            bool wasRefreshing = _isRefreshingSelection;
            _isRefreshingSelection = true;
            try
            {
                _drawableItem.Items.Clear();
                if (_componentDrawableValues.Count == 0)
                    _drawableItem.Items.Add(0);
                else
                {
                    for (int i = 0; i < _componentDrawableValues.Count; i++)
                        _drawableItem.Items.Add(_componentDrawableValues[i]);
                }
                _drawableItem.Index = _componentDrawableValues.Count == 0
                    ? 0 : Clamp(selectedIndex, 0, _componentDrawableValues.Count - 1);
            }
            finally
            {
                _isRefreshingSelection = wasRefreshing;
            }
        }

        private void SetNumericItems(UIMenuListItem item, int count, int selected)
        {
            if (item == null) return;
            bool wasRefreshing = _isRefreshingSelection;
            _isRefreshingSelection = true;
            try
            {
                int visibleCount = Math.Max(1, count);
                item.Items.Clear();
                for (int i = 0; i < visibleCount; i++) item.Items.Add(i);
                item.Index = count <= 0 ? 0 : Clamp(selected, 0, count - 1);
            }
            finally
            {
                _isRefreshingSelection = wasRefreshing;
            }
        }

        private void SetPropDrawableItems(int drawableCount, int currentDrawable)
        {
            if (_propDrawableItem == null) return;
            bool wasRefreshing = _isRefreshingSelection;
            _isRefreshingSelection = true;
            try
            {
                _propDrawableItem.Items.Clear();
                _propDrawableItem.Items.Add(Localization.Get("Skins", "None", "None"));
                for (int i = 0; i < drawableCount; i++) _propDrawableItem.Items.Add(i);
                _propDrawableItem.Index = currentDrawable < 0 ? 0 : Clamp(currentDrawable + 1, 0, drawableCount);
            }
            finally
            {
                _isRefreshingSelection = wasRefreshing;
            }
        }

        private void ResetAppearance()
        {
            Ped ped;
            if (!TryGetPed(out ped)) return;
            Function.Call((Hash)0x45EEE61580806D63, ped.Handle);
            for (int i = 0; i < PropIds.Length; i++) Function.Call((Hash)0x0943E5B8E078E76E, ped.Handle, PropIds[i]);
            RefreshAllSelections();
            DiagnosticsManager.LogInfo("SkinChanger", "Default protagonist appearance restored.");
            ConfigManager.Notify("~g~Default appearance restored.");
        }

        private static int Clamp(int value, int minimum, int maximum)
        {
            return value < minimum ? minimum : (value > maximum ? maximum : value);
        }

        public void ReloadSettings() { }
        public void OnTick() { }
    }
}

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

            _componentItem.OnListChanged += (sender, index) => RefreshComponentSelection();
            _drawableItem.OnListChanged += (sender, index) => ApplyComponentDrawable(index);
            _textureItem.OnListChanged += (sender, index) => ApplyComponentTexture(index);
            _propItem.OnListChanged += (sender, index) => RefreshPropSelection();
            _propDrawableItem.OnListChanged += (sender, index) => ApplyPropDrawable(index - 1);
            _propTextureItem.OnListChanged += (sender, index) => ApplyPropTexture(index);

            appearanceMenu.OnMenuOpen += (sender) => RefreshAllSelections();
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
            int drawable = Function.Call<int>((Hash)0x67F3780DD425D4FC, ped.Handle, component);
            int texture = Function.Call<int>((Hash)0x04A355E041E004E6, ped.Handle, component);
            _drawableItem.Index = Clamp(drawable, 0, 255);
            _textureItem.Index = Clamp(texture, 0, 63);
        }

        private void ApplyComponentDrawable(int drawable)
        {
            Ped ped;
            if (!TryGetPed(out ped)) return;
            int component = Clamp(_componentItem.Index, 0, ComponentNames.Length - 1);
            int count = Function.Call<int>((Hash)0x27561561732A7842, ped.Handle, component);
            if (drawable < 0 || drawable >= count)
            {
                ConfigManager.Notify("~y~That clothing style is not available for this character.");
                RefreshAllSelections();
                return;
            }

            Function.Call((Hash)0x262B14F48D29DE80, ped.Handle, component, drawable, 0, 0);
            _drawableItem.Index = drawable;
            _textureItem.Index = 0;
            ConfigManager.Notify("~g~Appearance updated.");
        }

        private void ApplyComponentTexture(int texture)
        {
            Ped ped;
            if (!TryGetPed(out ped)) return;
            int component = Clamp(_componentItem.Index, 0, ComponentNames.Length - 1);
            int drawable = Function.Call<int>((Hash)0x67F3780DD425D4FC, ped.Handle, component);
            int count = Function.Call<int>((Hash)0x8F7156A3142A6BAD, ped.Handle, component, drawable);
            if (texture < 0 || texture >= count)
            {
                ConfigManager.Notify("~y~That texture is not available for this clothing style.");
                RefreshAllSelections();
                return;
            }

            Function.Call((Hash)0x262B14F48D29DE80, ped.Handle, component, drawable, texture, 0);
            ConfigManager.Notify("~g~Appearance texture updated.");
        }

        private void RefreshPropSelection()
        {
            Ped ped;
            if (!TryGetPed(out ped)) return;
            int slot = Clamp(_propItem.Index, 0, PropIds.Length - 1);
            int propId = PropIds[slot];
            int drawable = Function.Call<int>((Hash)0x898CC20EA75BACD8, ped.Handle, propId);
            _propDrawableItem.Index = drawable < 0 ? 0 : Clamp(drawable + 1, 0, 256);
            int texture = drawable < 0 ? 0 :
                Function.Call<int>((Hash)0xE131A28626F81AB2, ped.Handle, propId);
            _propTextureItem.Index = Clamp(texture, 0, 63);
        }

        private void ApplyPropDrawable(int drawable)
        {
            Ped ped;
            if (!TryGetPed(out ped)) return;
            int propId = PropIds[Clamp(_propItem.Index, 0, PropIds.Length - 1)];
            if (drawable < 0)
            {
                Function.Call((Hash)0x0943E5B8E078E76E, ped.Handle, propId);
                _propDrawableItem.Index = 0;
                _propTextureItem.Index = 0;
                return;
            }

            int count = Function.Call<int>((Hash)0x5FAF9754E789FB47, ped.Handle, propId);
            if (drawable >= count)
            {
                ConfigManager.Notify("~y~That accessory is not available for this character.");
                RefreshPropSelection();
                return;
            }
            Function.Call((Hash)0x93376B65A266EB5F, ped.Handle, propId, drawable, 0, true);
            _propDrawableItem.Index = drawable + 1;
            _propTextureItem.Index = 0;
            ConfigManager.Notify("~g~Accessory updated.");
        }

        private void ApplyPropTexture(int texture)
        {
            Ped ped;
            if (!TryGetPed(out ped)) return;
            int propId = PropIds[Clamp(_propItem.Index, 0, PropIds.Length - 1)];
            int drawable = Function.Call<int>((Hash)0x898CC20EA75BACD8, ped.Handle, propId);
            if (drawable < 0) return;
            int count = Function.Call<int>((Hash)0xA6E7F1CEB523E171, ped.Handle, propId, drawable);
            if (texture < 0 || texture >= count)
            {
                ConfigManager.Notify("~y~That accessory texture is not available.");
                RefreshPropSelection();
                return;
            }
            Function.Call((Hash)0x93376B65A266EB5F, ped.Handle, propId, drawable, texture, true);
        }

        private static int Clamp(int value, int minimum, int maximum)
        {
            return value < minimum ? minimum : (value > maximum ? maximum : value);
        }

        public void ReloadSettings() { }
        public void OnTick() { }
    }
}

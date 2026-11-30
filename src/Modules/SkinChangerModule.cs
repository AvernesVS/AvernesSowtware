using AvernesTreiner.Core;
using GTA;
using NativeUI;

namespace AvernesTreiner.Modules
{
    /// <summary>
    /// Deliberately disables whole-ped model replacement in Story Mode.
    /// Whole-ped replacement replaces the protagonist ped and can detach Story Mode
    /// identity/UI state (properties, map markers and character-specific data).
    /// A safe appearance-only implementation must use clothing components on the
    /// existing protagonist ped; arbitrary NPC/animal models cannot meet that contract.
    /// </summary>
    public class SkinChangerModule : IAvernesModule
    {
        public string Name { get { return "SkinChanger"; } }

        public void Initialize(UIMenu mainMenu, MenuPool menuPool)
        {
            var appearanceMenu = menuPool.AddSubMenu(
                mainMenu,
                Localization.Get("General", "SubmenuSkin", "Character Appearance"));

            var safeModeItem = new UIMenuItem(
                Localization.Get("Skins", "SafeModeTitle", "Story Mode-safe appearance mode"),
                Localization.Get("Skins", "SafeModeDesc",
                    "Whole-character model replacement is temporarily disabled to protect Story Mode identity, properties and map state."));
            safeModeItem.Enabled = false;
            appearanceMenu.AddItem(safeModeItem);
        }

        public void ReloadSettings() { }

        public void OnTick() { }
    }
}

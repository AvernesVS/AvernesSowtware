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
    public class WorldModule : IAvernesModule, IAvernesAbortableModule
    {
        public string Name { get { return "World"; } }

        private bool _freezeTime = ConfigManager.GetBool("World", "FreezeTime", false);
        private bool _moonGravity = ConfigManager.GetBool("World", "MoonGravity", false);
        private int _lastWorldSettingsApplyTime = 0;
        private int _lastObservedGameTime;

        public void Initialize(UIMenu mainMenu, MenuPool menuPool)
        {
            var worldMenu = menuPool.AddSubMenu(mainMenu, Localization.Get("General", "SubmenuWorld", "World & Time"));

            // Bullet Time / Slow Motion
            var bulletMenu = menuPool.AddSubMenu(worldMenu, Localization.Get("World", "BulletTimeMenu", "Slow Motion / Bullet Time (Matrix Mode)"));
            AddBulletTimeOption(bulletMenu, "Normal Speed (1.0x)", 1.0f);
            AddBulletTimeOption(bulletMenu, "Light Slow Motion (0.7x)", 0.7f);
            AddBulletTimeOption(bulletMenu, "Medium Slow Motion (0.4x)", 0.4f);
            AddBulletTimeOption(bulletMenu, "Extreme Matrix Mode (0.15x)", 0.15f);

            // Weather
            var weatherMenu = menuPool.AddSubMenu(worldMenu, Localization.Get("World", "Weather", "Change Weather"));
            AddWeatherOption(weatherMenu, Localization.Get("World", "SetClear", "Clear"), Weather.Clear);
            AddWeatherOption(weatherMenu, Localization.Get("World", "SetExtraSunny", "Extra Sunny"), Weather.ExtraSunny);
            AddWeatherOption(weatherMenu, Localization.Get("World", "SetClouds", "Clouds"), Weather.Clouds);
            AddWeatherOption(weatherMenu, Localization.Get("World", "SetRain", "Rain"), Weather.Raining);
            AddWeatherOption(weatherMenu, Localization.Get("World", "SetThunder", "Thunderstorm"), Weather.ThunderStorm);
            AddWeatherOption(weatherMenu, Localization.Get("World", "SetSnow", "Snow"), Weather.Snowing);
            AddWeatherOption(weatherMenu, Localization.Get("World", "SetBlizzard", "Blizzard"), Weather.Blizzard);
            AddWeatherOption(weatherMenu, Localization.Get("World", "SetHalloween", "Halloween"), Weather.Halloween);

            // Visual Filters
            var filterMenu = menuPool.AddSubMenu(worldMenu, Localization.Get("World", "VisualFiltersMenu", "Camera Visual Filters (Timecycle)"));
            AddFilterItem(filterMenu, "Matrix Effect (Futuristic Green)", "spectator5");
            AddFilterItem(filterMenu, "Black & White (Film Noir)", "blackNwhite");
            AddFilterItem(filterMenu, "Cinematic Film Look", "cinema");
            AddFilterItem(filterMenu, "Dramatic Sunset (Vivid Colors)", "v_sundown");
            AddFilterItem(filterMenu, "Eerie Fog (Silent Hill)", "prologue_fog");
            AddFilterItem(filterMenu, "Sepia / Vintage", "CAMERA_BW");

            var resetFilterItem = new UIMenuItem(Localization.Get("World", "RestoreVisuals", "Restore Normal Visuals"), Localization.Get("World", "RestoreVisualsDesc", "Disables all camera filters"));
            resetFilterItem.Activated += (sender, selected) =>
            {
                Function.Call(Hash.CLEAR_TIMECYCLE_MODIFIER);
                ConfigManager.Notify("~g~Normal visuals restored.");
            };
            filterMenu.AddItem(resetFilterItem);

            // Time
            var timeMenu = menuPool.AddSubMenu(worldMenu, Localization.Get("World", "Time", "Change Time"));
            AddTimeOption(timeMenu, Localization.Get("World", "Morning", "Morning (06:00)"), 6, 0);
            AddTimeOption(timeMenu, Localization.Get("World", "Noon", "Noon (12:00)"), 12, 0);
            AddTimeOption(timeMenu, Localization.Get("World", "Evening", "Evening (18:00)"), 18, 0);
            AddTimeOption(timeMenu, Localization.Get("World", "Midnight", "Midnight (00:00)"), 0, 0);

            // Freeze Time
            var freezeItem = new UIMenuCheckboxItem(Localization.Get("World", "FreezeTime", "Freeze Time"), _freezeTime, Localization.Get("World", "FreezeTimeDesc", "Freezes the clock"));
            freezeItem.CheckboxEvent += (sender, state) =>
            {
                _freezeTime = state;

                ConfigManager.SetBool("World", "FreezeTime", _freezeTime);
                Function.Call(Hash.PAUSE_CLOCK, _freezeTime);
            };
            worldMenu.AddItem(freezeItem);

            // Clear Area
            var clearItem = new UIMenuItem(Localization.Get("World", "ClearArea", "Clear Traffic & Pedestrians"), Localization.Get("World", "ClearAreaDesc", "Removes NPCs and vehicles"));
            clearItem.Activated += (sender, selected) =>
            {
                Ped player;
                if (!PlayerStateService.TryGetCharacter(out player))
                {
                    ConfigManager.Notify("~y~Clear Area unavailable: player not found.");
                    return;
                }
                Function.Call(Hash.CLEAR_AREA_OF_PEDS, player.Position.X, player.Position.Y, player.Position.Z, 150.0f, 1);
                Function.Call(Hash.CLEAR_AREA_OF_VEHICLES, player.Position.X, player.Position.Y, player.Position.Z, 150.0f, false, false, false, false, false);
                ConfigManager.Notify("~g~Nearby area cleared!");
            };
            worldMenu.AddItem(clearItem);

            // Moon Gravity
            var moonItem = new UIMenuCheckboxItem(Localization.Get("World", "MoonGravity", "Moon Gravity"), _moonGravity, Localization.Get("World", "MoonGravityDesc", "Low gravity"));
            moonItem.CheckboxEvent += (sender, state) =>
            {
                _moonGravity = state;

                ConfigManager.SetBool("World", "MoonGravity", _moonGravity);
                World.GravityLevel = _moonGravity ? 1 : 0;
            };
            worldMenu.AddItem(moonItem);

            // Apply persisted world toggles on startup.
            if (_freezeTime) Function.Call(Hash.PAUSE_CLOCK, true);
            if (_moonGravity) World.GravityLevel = 1;
        }

        private void AddBulletTimeOption(UIMenu menu, string label, float scale)
        {
            var item = new UIMenuItem(label, "Sets game speed to " + scale + "x");
            item.Activated += (sender, selected) =>
            {
                Game.TimeScale = scale;
                Function.Call(Hash.SET_TIME_SCALE, scale);
                ConfigManager.Notify("~b~Slow Motion: ~w~" + label);
            };
            menu.AddItem(item);
        }

        private void AddFilterItem(UIMenu menu, string label, string modifierName)
        {
            var item = new UIMenuItem(label, "Applies camera filter " + label);
            item.Activated += (sender, selected) =>
            {
                Function.Call(Hash.SET_TIMECYCLE_MODIFIER, modifierName);
                ConfigManager.Notify("~b~Filter applied: ~w~" + label);
            };
            menu.AddItem(item);
        }

        private void AddWeatherOption(UIMenu menu, string label, Weather weather)
        {
            var item = new UIMenuItem(label, "Sets weather to " + label);
            item.Activated += (sender, selected) =>
            {
                World.Weather = weather;
                ConfigManager.Notify("~b~Weather changed to: ~w~" + label);
            };
            menu.AddItem(item);
        }

        private void AddTimeOption(UIMenu menu, string label, int hours, int minutes)
        {
            var item = new UIMenuItem(label, "Sets time to " + label);
            item.Activated += (sender, selected) =>
            {
                World.CurrentDayTime = new TimeSpan(hours, minutes, 0);
                ConfigManager.Notify("~b~Time set to: ~w~" + label);
            };
            menu.AddItem(item);
        }

        public void ReloadSettings()
        {
            bool wasFreezeTime = _freezeTime;
            bool wasMoonGravity = _moonGravity;
            _freezeTime = ConfigManager.GetBool("World", "FreezeTime", false);
            _moonGravity = ConfigManager.GetBool("World", "MoonGravity", false);
            if (wasFreezeTime && !_freezeTime) Function.Call(Hash.PAUSE_CLOCK, false);
            if (wasMoonGravity && !_moonGravity) World.GravityLevel = 0;
        }

        public void OnTick()
        {
            int now = Game.GameTime;
            if (_lastObservedGameTime != 0 && now < _lastObservedGameTime)
                _lastWorldSettingsApplyTime = 0;
            _lastObservedGameTime = now;
            if (now - _lastWorldSettingsApplyTime < 250) return;
            _lastWorldSettingsApplyTime = now;
            if (_freezeTime) Function.Call(Hash.PAUSE_CLOCK, true);
            if (_moonGravity) World.GravityLevel = 1;
        }

        public void OnAborted()
        {
            // Restore each global state independently so one failed native cannot
            // prevent the remaining game settings from being returned to defaults.
            try { Function.Call(Hash.PAUSE_CLOCK, false); }
            catch (Exception ex) { DiagnosticsManager.LogException("World.Abort.Clock", ex); }
            try { World.GravityLevel = 0; }
            catch (Exception ex) { DiagnosticsManager.LogException("World.Abort.Gravity", ex); }
            try { Game.TimeScale = 1.0f; }
            catch (Exception ex) { DiagnosticsManager.LogException("World.Abort.TimeScale", ex); }
            try { Function.Call(Hash.SET_TIME_SCALE, 1.0f); }
            catch (Exception ex) { DiagnosticsManager.LogException("World.Abort.TimeScaleNative", ex); }
            try { Function.Call(Hash.CLEAR_TIMECYCLE_MODIFIER); }
            catch (Exception ex) { DiagnosticsManager.LogException("World.Abort.Timecycle", ex); }
        }
    }
}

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
    public class VehicleCustomizationModule : IAvernesModule
    {
        public string Name { get { return "Customization"; } }

        public void Initialize(UIMenu mainMenu, MenuPool menuPool)
        {
            var customMenu = menuPool.AddSubMenu(mainMenu, Localization.Get("General", "SubmenuCustomization", "Workshop & Customization (LSC)"));

            // 1. Performance
            var perfMenu = menuPool.AddSubMenu(customMenu, Localization.Get("Customization", "PerformanceMenu", "Performance & Engine"));
            AddModLevelMenu(menuPool, perfMenu, Localization.Get("Customization", "Engine", "Engine Level"), VehicleMod.Engine);
            AddModLevelMenu(menuPool, perfMenu, Localization.Get("Customization", "Brakes", "Brakes"), VehicleMod.Brakes);
            AddModLevelMenu(menuPool, perfMenu, Localization.Get("Customization", "Transmission", "Transmission"), VehicleMod.Transmission);
            AddModLevelMenu(menuPool, perfMenu, Localization.Get("Customization", "Suspension", "Suspension"), VehicleMod.Suspension);
            AddModLevelMenu(menuPool, perfMenu, Localization.Get("Customization", "Armor", "Armor"), VehicleMod.Armor);
            AddToggleModItem(perfMenu, Localization.Get("Customization", "Turbo", "Turbo Tuning"), VehicleToggleMod.Turbo);
            AddToggleModItem(perfMenu, Localization.Get("Customization", "XenonHeadlights", "Xenon Headlights"), VehicleToggleMod.XenonHeadlights);

            // 2. Bodywork
            var bodyMenu = menuPool.AddSubMenu(customMenu, Localization.Get("Customization", "BodyworkMenu", "Bodywork & Visual Parts"));
            AddModLevelMenu(menuPool, bodyMenu, Localization.Get("Customization", "Spoilers", "Spoiler"), VehicleMod.Spoilers);
            AddModLevelMenu(menuPool, bodyMenu, Localization.Get("Customization", "FrontBumper", "Front Bumper"), VehicleMod.FrontBumper);
            AddModLevelMenu(menuPool, bodyMenu, Localization.Get("Customization", "RearBumper", "Rear Bumper"), VehicleMod.RearBumper);
            AddModLevelMenu(menuPool, bodyMenu, Localization.Get("Customization", "SideSkirt", "Side Skirts"), VehicleMod.SideSkirt);
            AddModLevelMenu(menuPool, bodyMenu, Localization.Get("Customization", "Exhaust", "Exhaust"), VehicleMod.Exhaust);
            AddModLevelMenu(menuPool, bodyMenu, Localization.Get("Customization", "Grille", "Front Grille"), VehicleMod.Grille);
            AddModLevelMenu(menuPool, bodyMenu, Localization.Get("Customization", "Hood", "Hood"), VehicleMod.Hood);
            AddModLevelMenu(menuPool, bodyMenu, Localization.Get("Customization", "Fender", "Fender"), VehicleMod.Fender);
            AddModLevelMenu(menuPool, bodyMenu, Localization.Get("Customization", "Roof", "Roof"), VehicleMod.Roof);
            AddModLevelMenu(menuPool, bodyMenu, Localization.Get("Customization", "Livery", "Custom Paint / Livery"), VehicleMod.Livery);

            // 3. Paint & Colors
            var paintMenu = menuPool.AddSubMenu(customMenu, Localization.Get("Customization", "PaintMenu", "Paint & Colors"));
            AddColorSelector(paintMenu, Localization.Get("Customization", "PrimaryColor", "Primary Color"), true);
            AddColorSelector(paintMenu, Localization.Get("Customization", "SecondaryColor", "Secondary Color"), false);

            // 4. Neons
            var neonMenu = menuPool.AddSubMenu(customMenu, Localization.Get("Customization", "NeonsMenu", "Neon Lights & Kits"));
            var toggleNeons = new UIMenuCheckboxItem(Localization.Get("Customization", "ToggleAllNeons", "Toggle Neons"), false, "Enables underbody lights");
            toggleNeons.CheckboxEvent += (sender, state) =>
            {
                Vehicle v = GetPlayerVehicle();
                if (v != null)
                {
                    v.SetNeonLightsOn(VehicleNeonLight.Left, state);
                    v.SetNeonLightsOn(VehicleNeonLight.Right, state);
                    v.SetNeonLightsOn(VehicleNeonLight.Front, state);
                    v.SetNeonLightsOn(VehicleNeonLight.Back, state);
                }
            };
            neonMenu.AddItem(toggleNeons);
            neonMenu.OnMenuOpen += (sender) =>
            {
                Vehicle currentVehicle = TryGetPlayerVehicle();
                if (currentVehicle == null) return;
                bool allEnabled = true;
                for (int neon = 0; neon < 4; neon++)
                {
                    if (!Function.Call<bool>((Hash)0x8C4B92553E4766A5, currentVehicle.Handle, neon))
                    {
                        allEnabled = false;
                        break;
                    }
                }
                toggleNeons.Checked = allEnabled;
            };

            var neonColorList = new List<object> { Localization.Get("Customization", "ColorBlue", "Blue"), Localization.Get("Customization", "ColorRed", "Red"), Localization.Get("Customization", "ColorGreen", "Green"), Localization.Get("Customization", "ColorYellow", "Yellow"), Localization.Get("Customization", "ColorPurple", "Purple"), Localization.Get("Customization", "ColorOrange", "Orange"), Localization.Get("Customization", "ColorWhite", "White"), Localization.Get("Customization", "ColorPink", "Pink"), Localization.Get("Customization", "ColorCyan", "Cyan") };
            var neonColors = new[] { Color.DeepSkyBlue, Color.Red, Color.LimeGreen, Color.Yellow, Color.Purple, Color.Orange, Color.White, Color.HotPink, Color.Cyan };
            var neonColorItem = new UIMenuListItem(Localization.Get("Customization", "NeonColor", "Neon Color"), neonColorList, 6, Localization.Get("Customization", "NeonColorDesc", "Changes the neon color"));
            neonColorItem.OnListChanged += (sender, index) =>
            {
                if (index < 0 || index >= neonColors.Length) return;
                Vehicle v = GetPlayerVehicle();
                if (v != null)
                {
                    v.NeonLightsColor = neonColors[index];
                }
            };
            neonMenu.AddItem(neonColorItem);
            neonMenu.OnMenuOpen += (sender) =>
            {
                Vehicle currentVehicle = TryGetPlayerVehicle();
                if (currentVehicle == null) return;

                int redValue;
                int greenValue;
                int blueValue;
                using (OutputArgument red = new OutputArgument())
                using (OutputArgument green = new OutputArgument())
                using (OutputArgument blue = new OutputArgument())
                {
                    Function.Call(Hash._GET_VEHICLE_NEON_LIGHTS_COLOUR,
                        currentVehicle.Handle, red, green, blue);
                    redValue = red.GetResult<int>();
                    greenValue = green.GetResult<int>();
                    blueValue = blue.GetResult<int>();
                }
                Color currentColor = Color.FromArgb(
                    Math.Max(0, Math.Min(255, redValue)),
                    Math.Max(0, Math.Min(255, greenValue)),
                    Math.Max(0, Math.Min(255, blueValue)));

                int nearestIndex = 0;
                long nearestDistance = long.MaxValue;
                for (int i = 0; i < neonColors.Length; i++)
                {
                    long dr = currentColor.R - neonColors[i].R;
                    long dg = currentColor.G - neonColors[i].G;
                    long db = currentColor.B - neonColors[i].B;
                    long distance = dr * dr + dg * dg + db * db;
                    if (distance < nearestDistance)
                    {
                        nearestDistance = distance;
                        nearestIndex = i;
                    }
                }
                neonColorItem.Index = nearestIndex;
            };

            // 5. Window Tint
            var tintMenu = menuPool.AddSubMenu(customMenu, Localization.Get("Customization", "WindowTintMenu", "Window Tint"));
            var tintList = new List<object> { Localization.Get("Customization", "TintNone", "None"), Localization.Get("Customization", "TintLightSmoke", "Light Smoke"), Localization.Get("Customization", "TintDarkSmoke", "Dark Smoke"), Localization.Get("Customization", "TintLimo", "Limo"), Localization.Get("Customization", "TintPureBlack", "Pure Black"), Localization.Get("Customization", "TintGreen", "Green") };
            var tintValues = new[] { VehicleWindowTint.None, VehicleWindowTint.LightSmoke, VehicleWindowTint.DarkSmoke, VehicleWindowTint.Limo, VehicleWindowTint.PureBlack, VehicleWindowTint.Green };
            var tintItem = new UIMenuListItem(Localization.Get("Customization", "WindowTint", "Tint Shade"), tintList, 0, Localization.Get("Customization", "WindowTintDesc", "Changes the window tint"));
            tintItem.OnListChanged += (sender, index) =>
            {
                if (index < 0 || index >= tintValues.Length) return;
                Vehicle v = GetPlayerVehicle();
                if (v != null)
                {
                    v.WindowTint = tintValues[index];
                }
            };
            tintMenu.OnMenuOpen += (sender) =>
            {
                Vehicle currentVehicle = TryGetPlayerVehicle();
                if (currentVehicle == null) return;
                VehicleWindowTint currentTint = (VehicleWindowTint)Function.Call<int>(Hash.GET_VEHICLE_WINDOW_TINT, currentVehicle.Handle);
                int selected = Array.IndexOf(tintValues, currentTint);
                if (selected >= 0) tintItem.Index = selected;
            };
            tintMenu.AddItem(tintItem);

            // 6. Wheels & Tires
            var wheelsMenu = menuPool.AddSubMenu(customMenu, Localization.Get("Customization", "WheelsMenu", "Wheels & Tires"));

            // Wheel types supported by the target Legacy build (2245).
            var wheelTypeNames = new List<object>
            {
                Localization.Get("Customization", "WheelSport", "Sport"),
                Localization.Get("Customization", "WheelMuscle", "Muscle"),
                Localization.Get("Customization", "WheelLowrider", "Lowrider"),
                Localization.Get("Customization", "WheelSuv", "SUV"),
                Localization.Get("Customization", "WheelOffroad", "Off-road"),
                Localization.Get("Customization", "WheelTuner", "Tuner"),
                Localization.Get("Customization", "WheelBike", "Bike"),
                Localization.Get("Customization", "WheelHighEnd", "High End")
            };
            var wheelTypeItem = new UIMenuListItem(
                Localization.Get("Customization", "WheelType", "Wheel category"),
                wheelTypeNames, 0,
                Localization.Get("Customization", "WheelTypeDesc", "Selects the wheel category"));
            wheelTypeItem.OnListChanged += (sender, index) =>
            {
                if (index < 0 || index >= wheelTypeNames.Count) return;
                Vehicle v = GetPlayerVehicle();
                if (v != null)
                {
                    Function.Call((Hash)0x487EB21CC7295BA1, v.Handle, index);
                    ConfigManager.Notify("~g~" + Localization.Get("Customization", "WheelTypeChanged", "Wheel category changed"));
                }
            };
            wheelsMenu.OnMenuOpen += (sender) =>
            {
                Vehicle v = GetPlayerVehicle();
                if (v == null) return;
                int currentWheelType = Function.Call<int>((Hash)0xB3ED1BFB4BE636DC, v.Handle);
                if (currentWheelType >= 0 && currentWheelType < wheelTypeNames.Count)
                    wheelTypeItem.Index = currentWheelType;
            };
            wheelsMenu.AddItem(wheelTypeItem);

            // Mod slot 23 is the main wheel/rim slot; slot 24 is used by some motorcycles.
            AddModLevelMenu(menuPool, wheelsMenu,
                Localization.Get("Customization", "WheelRims", "Rims / Front wheels"), (VehicleMod)23);
            AddModLevelMenu(menuPool, wheelsMenu,
                Localization.Get("Customization", "RearWheelRims", "Rear wheel (motorcycles)"), (VehicleMod)24);

            var tireStyleNames = new List<object>
            {
                Localization.Get("Customization", "TireStyleStandard", "Standard"),
                Localization.Get("Customization", "TireStyleCustom", "Custom")
            };
            var tireStyleItem = new UIMenuListItem(
                Localization.Get("Customization", "TireStyle", "Tire appearance"),
                tireStyleNames, 0,
                Localization.Get("Customization", "TireStyleDesc", "Selects the available custom tire variation"));
            tireStyleItem.OnListChanged += (sender, index) =>
            {
                if (index < 0 || index >= tireStyleNames.Count) return;
                Vehicle v = GetPlayerVehicle();
                if (v == null) return;
                int installedWheel = Function.Call<int>(Hash.GET_VEHICLE_MOD, v.Handle, 23);
                if (installedWheel < 0)
                {
                    ConfigManager.Notify("~y~" + Localization.Get("Customization", "InstallRimsFirst", "Install aftermarket rims first"));
                    tireStyleItem.Index = 0;
                    return;
                }
                v.SetMod((VehicleMod)23, installedWheel, index == 1);
            };
            wheelsMenu.AddItem(tireStyleItem);
            wheelsMenu.OnMenuOpen += (sender) =>
            {
                Vehicle v = GetPlayerVehicle();
                if (v == null) return;
                int installedWheel = Function.Call<int>(Hash.GET_VEHICLE_MOD, v.Handle, 23);
                bool customTires = installedWheel >= 0 &&
                    Function.Call<bool>((Hash)0xB3924ECD70E095DC, v.Handle, 23);
                tireStyleItem.Index = customTires ? 1 : 0;
            };

            var bpTires = new UIMenuCheckboxItem(Localization.Get("Customization", "BulletproofTires", "Bulletproof Tires"), false, Localization.Get("Customization", "BulletproofTiresDesc", "Never puncture"));
            bpTires.CheckboxEvent += (sender, state) =>
            {
                Vehicle v = GetPlayerVehicle();
                if (v != null)
                {
                    v.CanTiresBurst = !state;
                }
            };
            wheelsMenu.AddItem(bpTires);
            wheelsMenu.OnMenuOpen += (sender) =>
            {
                Vehicle currentVehicle = TryGetPlayerVehicle();
                if (currentVehicle != null)
                    bpTires.Checked = !Function.Call<bool>((Hash)0x678B9BB8C3F58FEB, currentVehicle.Handle);
            };

            // 7. License Plates
            var plateMenu = menuPool.AddSubMenu(customMenu, Localization.Get("Customization", "PlateMenu", "Vehicle License Plate"));
            var plateStyles = new List<object> { Localization.Get("Customization", "PlateBlueWhite", "Blue on White 1"), Localization.Get("Customization", "PlateYellowBlack", "Yellow on Black"), Localization.Get("Customization", "PlateYellowBlue", "Yellow on Blue"), Localization.Get("Customization", "PlateBlueWhite2", "Blue on White 2"), Localization.Get("Customization", "PlateBlueWhite3", "Blue on White 3 (SA Exempt)"), Localization.Get("Customization", "PlateNorthYankton", "North Yankton") };
            var plateItem = new UIMenuListItem(Localization.Get("Customization", "PlateStyle", "Plate Style"), plateStyles, 0, Localization.Get("Customization", "PlateStyleDesc", "Changes the license plate style"));
            plateItem.OnListChanged += (sender, index) =>
            {
                if (index < 0 || index >= plateStyles.Count) return;
                Vehicle v = GetPlayerVehicle();
                if (v != null)
                {
                    v.NumberPlateType = (NumberPlateType)index;
                }
            };
            plateMenu.OnMenuOpen += (sender) =>
            {
                Vehicle currentVehicle = TryGetPlayerVehicle();
                if (currentVehicle == null) return;
                int currentPlate = Function.Call<int>(Hash.GET_VEHICLE_NUMBER_PLATE_TEXT_INDEX, currentVehicle.Handle);
                if (currentPlate >= 0 && currentPlate < plateStyles.Count)
                    plateItem.Index = currentPlate;
            };
            plateMenu.AddItem(plateItem);

            var plateTextItem = new UIMenuItem(Localization.Get("Customization", "CustomPlateText", "Enter Plate Text"), Localization.Get("Customization", "CustomPlateTextDesc", "Changes the license plate text"));
            plateTextItem.Activated += (sender, selected) =>
            {
                Vehicle originalVehicle = GetPlayerVehicle();
                if (originalVehicle == null) return;
                int originalVehicleHandle = originalVehicle.Handle;

                string input = Game.GetUserInput(8);
                if (string.IsNullOrWhiteSpace(input)) return;
                input = input.Trim();
                if (input.Length > 8) input = input.Substring(0, 8);
                input = input.ToUpperInvariant();

                // Game.GetUserInput yields control to the game. Never apply the
                // entered plate to a vehicle the player switched to in the meantime.
                Ped currentPlayer;
                if (!PlayerStateService.TryGetCharacter(out currentPlayer) ||
                    !currentPlayer.IsInVehicle())
                {
                    ConfigManager.Notify("~y~Plate change cancelled: you left the vehicle.");
                    return;
                }

                Vehicle currentVehicle = currentPlayer.CurrentVehicle;
                if (currentVehicle == null || !currentVehicle.Exists() ||
                    currentVehicle.Handle != originalVehicleHandle ||
                    !Function.Call<bool>(Hash.DOES_ENTITY_EXIST, originalVehicleHandle))
                {
                    ConfigManager.Notify("~y~Plate change cancelled: your vehicle changed during text entry.");
                    return;
                }

                currentVehicle.NumberPlate = input;
                ConfigManager.Notify("~g~Plate changed to: ~w~" + input);
            };
            plateMenu.AddItem(plateTextItem);
        }

        private Vehicle TryGetPlayerVehicle()
        {
            Ped player = Game.Player.Character;
            if (player == null || !player.Exists() || !player.IsInVehicle()) return null;
            Vehicle vehicle = player.CurrentVehicle;
            if (vehicle == null || !vehicle.Exists()) return null;
            vehicle.InstallModKit();
            return vehicle;
        }

        private Vehicle GetPlayerVehicle()
        {
            Vehicle vehicle = TryGetPlayerVehicle();
            if (vehicle == null)
                ConfigManager.Notify("~r~" + Localization.Get("Customization", "NoVehicleMsg", "You must be inside a vehicle!"));
            return vehicle;
        }

        private void AddModLevelMenu(MenuPool menuPool, UIMenu parent, string label, VehicleMod mod)
        {
            var modMenu = menuPool.AddSubMenu(parent, label);
            modMenu.OnMenuOpen += (sender) =>
            {
                modMenu.MenuItems.Clear();

                Ped player = Game.Player.Character;
                if (player == null || !player.Exists() || !player.IsInVehicle())
                {
                    modMenu.AddItem(new UIMenuItem(Localization.Get("Customization", "NoVehicleMsg",
                        "You must be inside a vehicle to customize!")));
                    menuPool.RefreshIndex();
                    return;
                }

                Vehicle vehicle = player.CurrentVehicle;
                if (vehicle == null || !vehicle.Exists())
                {
                    modMenu.AddItem(new UIMenuItem(Localization.Get("Customization", "NoVehicleMsg",
                        "You must be inside a vehicle to customize!")));
                    menuPool.RefreshIndex();
                    return;
                }

                vehicle.InstallModKit();
                int availableLevels = Function.Call<int>(Hash.GET_NUM_VEHICLE_MODS,
                    vehicle.Handle, (int)mod);
                if (availableLevels < 0) availableLevels = 0;

                int installedLevel = Function.Call<int>(Hash.GET_VEHICLE_MOD,
                    vehicle.Handle, (int)mod);
                var options = new List<object>();
                options.Add(Localization.Get("Customization", "Stock", "Stock"));
                for (int level = 1; level <= availableLevels; level++)
                    options.Add(string.Format(Localization.Get("Customization", "UpgradeLevel", "Level {0}"), level));

                int selectedIndex = installedLevel + 1;
                if (selectedIndex < 0 || selectedIndex >= options.Count) selectedIndex = 0;
                var selector = new UIMenuListItem(
                    Localization.Get("Customization", "UpgradeLevelSelector", "Installed level"),
                    options, selectedIndex,
                    Localization.Get("Customization", "UpgradeLevelDesc",
                        "Only levels supported by the current vehicle are shown."));
                selector.OnListChanged += (listSender, index) =>
                {
                    Vehicle activeVehicle = GetPlayerVehicle();
                    if (activeVehicle == null) return;

                    int currentAvailableLevels = Function.Call<int>(Hash.GET_NUM_VEHICLE_MODS,
                        activeVehicle.Handle, (int)mod);
                    int modIndex = index - 1;
                    if (modIndex < -1 || modIndex >= currentAvailableLevels) return;

                    // Applying a rim level with customTires=false silently resets
                    // the player's selected tire style. Preserve it for wheel slot 23.
                    bool preserveCustomTires = mod == (VehicleMod)23 &&
                        Function.Call<bool>((Hash)0xB3924ECD70E095DC, activeVehicle.Handle, 23);
                    activeVehicle.SetMod(mod, modIndex, preserveCustomTires);
                    ConfigManager.Notify("~g~" + label + ": " +
                        (index == 0 ? Localization.Get("Customization", "Stock", "Stock") :
                        string.Format(Localization.Get("Customization", "UpgradeLevel", "Level {0}"), index)));
                };
                modMenu.AddItem(selector);

                if (availableLevels == 0)
                    modMenu.AddItem(new UIMenuItem(Localization.Get("Customization", "NoUpgrades",
                        "No upgrades available for this vehicle.")));
                menuPool.RefreshIndex();
            };
        }

        private void AddToggleModItem(UIMenu menu, string label, VehicleToggleMod toggleMod)
        {
            var item = new UIMenuCheckboxItem(label, false, "Enables or disables " + label);
            item.CheckboxEvent += (sender, state) =>
            {
                Vehicle v = GetPlayerVehicle();
                if (v != null) v.ToggleMod(toggleMod, state);
            };
            menu.OnMenuOpen += (sender) =>
            {
                Vehicle currentVehicle = TryGetPlayerVehicle();
                if (currentVehicle != null)
                    item.Checked = Function.Call<bool>((Hash)0x84B233A8C8FC8AE7,
                        currentVehicle.Handle, (int)toggleMod);
            };
            menu.AddItem(item);
        }

        private void AddColorSelector(UIMenu menu, string label, bool isPrimary)
        {
            var colorNames = new List<object> { Localization.Get("Customization", "PaintBlack", "Black"), Localization.Get("Customization", "PaintWhite", "White"), Localization.Get("Customization", "PaintRed", "Red"), Localization.Get("Customization", "PaintBlue", "Blue"), Localization.Get("Customization", "PaintYellow", "Yellow"), Localization.Get("Customization", "PaintLime", "Lime Green"), Localization.Get("Customization", "PaintOrange", "Orange"), Localization.Get("Customization", "PaintGold", "Pure Gold"), Localization.Get("Customization", "PaintSilver", "Silver"), Localization.Get("Customization", "PaintPurple", "Purple") };
            var colorValues = new[] { VehicleColor.MetallicBlack, VehicleColor.PureWhite, VehicleColor.MetallicFormulaRed, VehicleColor.MetallicBlue, VehicleColor.MetallicTaxiYellow, VehicleColor.MatteLimeGreen, VehicleColor.MetallicOrange, VehicleColor.PureGold, VehicleColor.MetallicSilver, VehicleColor.MetallicPurple };

            var item = new UIMenuListItem(label, colorNames, 0, Localization.Get("Customization", "PaintColorDesc", "Changes the selected paint color"));
            item.OnListChanged += (sender, index) =>
            {
                if (index < 0 || index >= colorValues.Length) return;
                Vehicle v = GetPlayerVehicle();
                if (v != null)
                {
                    if (isPrimary) v.PrimaryColor = colorValues[index];
                    else v.SecondaryColor = colorValues[index];
                }
            };
            menu.OnMenuOpen += (sender) =>
            {
                Vehicle v = TryGetPlayerVehicle();
                if (v == null) return;
                VehicleColor currentColor = isPrimary ? v.PrimaryColor : v.SecondaryColor;
                int currentIndex = Array.IndexOf(colorValues, currentColor);
                if (currentIndex >= 0) item.Index = currentIndex;
            };
            menu.AddItem(item);
        }

        public void ReloadSettings() { }

        public void OnTick() { }
    }
}

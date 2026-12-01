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

namespace AvernesTreiner
{
    public class AvernesTreinerScript : Script
    {
        private MenuPool _menuPool;
        private UIMenu _mainMenu;
        private List<IAvernesModule> _modules;
        private Keys _toggleKey = Keys.F10;
        private int _lastToggleTime = 0;
        private int _suppressPauseUntil = 0;
        private bool _rebuildMenuRequested = false;
        private bool _reloadModuleSettingsRequested = false;
        private bool _isAborted;
        private int _lastCoreTickErrorLogTime;
        private int _lastObservedGameTime;
        private int _lastCoreKeyErrorLogTime;
        private FavoritesModule _favoritesModule;
        private readonly HashSet<IAvernesModule> _disabledModules = new HashSet<IAvernesModule>();

        // Menu navigation inputs are read first, then suppressed from gameplay.
        private static readonly GTA.Control[] MenuNavigationControls = new GTA.Control[]
        {
            GTA.Control.PhoneUp, GTA.Control.PhoneDown, GTA.Control.PhoneLeft, GTA.Control.PhoneRight,
            GTA.Control.FrontendAccept, GTA.Control.PhoneCancel, GTA.Control.FrontendPause
        };

        // Mouse-wheel navigation is suppressed only while the GTA weapon wheel is closed.
        private static readonly GTA.Control[] MenuMouseWheelControls = new GTA.Control[]
        {
            GTA.Control.CursorScrollUp, GTA.Control.CursorScrollDown
        };

        // PC phone-open input is separate from the phone navigation axes.
        private static readonly int[] PhoneOpenControls = new int[] { 27 };

        public AvernesTreinerScript()
        {
            try
            {
                ConfigManager.Load();
                Localization.LoadLanguage(ConfigManager.Language);
                DiagnosticsManager.Initialize();

                try
                {
                    _toggleKey = (Keys)Enum.Parse(typeof(Keys), ConfigManager.MenuKey, true);
                }
                catch
                {
                    _toggleKey = Keys.F10;
                }

                BuildMenus();

                Tick += OnTick;
                KeyDown += OnKeyDown;
                Aborted += OnAborted;

                Interval = 0;

                ConfigManager.Notify("~b~AvernesTreiner " + ConfigManager.Version + " ~w~loaded!\nPress ~g~" + _toggleKey.ToString() + " ~w~to open.");
            }
            catch (Exception ex)
            {
                ModuleExecutionGuard.Report("Core.Initialize", ex);
                OnAborted(this, EventArgs.Empty);
                ConfigManager.Notify("~r~Error starting AvernesTreiner: " + ex.Message);
            }
        }

        private void BuildMenus()
        {
            if (_menuPool != null)
            {
                try { _menuPool.CloseAllMenus(); } catch { }
            }
            _menuPool = new MenuPool();
            _menuPool.MouseEdgeEnabled = false;
            _menuPool.ResetCursorOnOpen = false;
            _menuPool.ControlDisablingEnabled = false;

            string title = Localization.Get("General", "MenuTitle", "AvernesTreiner");
            string subtitle = Localization.Get("General", "MenuSubtitle", ConfigManager.Version);
            _mainMenu = new UIMenu(title, subtitle);
            _menuPool.Add(_mainMenu);

            if (_modules == null)
            {
                _modules = new List<IAvernesModule>
                {
                    new PlayerModule(),
                    new VehicleModule(),
                    new SavedVehiclesModule(),
                    new VehicleCustomizationModule(),
                    new SkinChangerModule(),
                    new BodyguardModule(),
                    new AnimationModule(),
                    new WeaponModule(),
                    new AimBotModule(),
                    new TeleportModule(),
                    new WorldModule(),
                    new DiagnosticsModule(),
                    new SettingsModule(delegate(bool reloadSettings)
                    {
                        _reloadModuleSettingsRequested = reloadSettings;
                        _rebuildMenuRequested = true;
                    }),
                    new FavoritesModule()
                };
            }

            _favoritesModule = null;
            _disabledModules.Clear();
            foreach (var module in _modules)
            {
                if (module is FavoritesModule) _favoritesModule = (FavoritesModule)module;
                if (!ModuleExecutionGuard.TryRun(module.Name + ".Initialize",
                    delegate { module.Initialize(_mainMenu, _menuPool); }))
                    _disabledModules.Add(module);
            }

            foreach (UIMenu menu in _menuPool.ToList())
            {
                menu.MouseControlsEnabled = false;
                menu.MouseEdgeEnabled = false;
                menu.ResetCursorOnOpen = false;
            }
            _menuPool.RefreshIndex();
        }

        private void OnTick(object sender, EventArgs e)
        {
            try { OnTickCore(); }
            catch (Exception ex)
            {
                try
                {
                    int now = Game.GameTime;
                    if (_lastCoreTickErrorLogTime == 0 || now < _lastCoreTickErrorLogTime ||
                        now - _lastCoreTickErrorLogTime >= 5000)
                    {
                        _lastCoreTickErrorLogTime = now == 0 ? 1 : now;
                        DiagnosticsManager.LogException("Core.OnTick", ex);
                    }
                }
                catch { }
            }
        }

        private void OnTickCore()
        {
            if (_isAborted) return;
            int now = Game.GameTime;
            if (_lastObservedGameTime != 0 && now < _lastObservedGameTime)
            {
                _lastToggleTime = 0;
                _suppressPauseUntil = 0;
                _lastCoreTickErrorLogTime = 0;
                _lastCoreKeyErrorLogTime = 0;
                ModuleExecutionGuard.Reset();
            }
            _lastObservedGameTime = now;
            ModelStreamingService.Update(now);
            DiagnosticsManager.OnTick(now);
            bool menuOpen = _menuPool != null && _menuPool.IsAnyMenuOpen();

            // Block the pause/map control before NativeUI processes the frame. Escape is
            // reserved for closing the trainer and must never leak through to GTA's map.
            if (menuOpen)
                DisableFrontendPauseControl();

            if (menuOpen && Game.IsKeyPressed(Keys.Escape))
            {
                _menuPool.CloseAllMenus();
                _suppressPauseUntil = now + 1000;
                menuOpen = false;
            }

            if (menuOpen && _menuPool != null)
            {
                // Do not process NativeUI navigation while GTA's weapon wheel is open:
                // its mouse-wheel input must remain exclusively available to the game.
                bool weaponWheelActive = Function.Call<bool>(Hash.IS_CONTROL_PRESSED, 0, 37);
                if (!weaponWheelActive) _menuPool.ProcessControl();
                _menuPool.Draw();
                EnableGameplayControls();
                DisableMenuNavigationControls(!weaponWheelActive);
            }

            if (_rebuildMenuRequested)
            {
                _rebuildMenuRequested = false;
                if (_reloadModuleSettingsRequested && _modules != null)
                {
                    _reloadModuleSettingsRequested = false;
                    for (int i = 0; i < _modules.Count; i++)
                    {
                        if (!_disabledModules.Contains(_modules[i]))
                            ModuleExecutionGuard.TryRun(_modules[i].Name + ".ReloadSettings",
                                delegate { _modules[i].ReloadSettings(); });
                    }
                }
                BuildMenus();
                _mainMenu.Visible = true;
                return;
            }

            if (_suppressPauseUntil != 0)
            {
                if (now <= _suppressPauseUntil)
                    DisableFrontendPauseControl();
                else
                    _suppressPauseUntil = 0;
            }

            if (_modules != null)
            {
                for (int i = 0; i < _modules.Count; i++)
                {
                    if (!_disabledModules.Contains(_modules[i]))
                        ModuleExecutionGuard.TryRun(_modules[i].Name + ".OnTick",
                            delegate { _modules[i].OnTick(); });
                }
            }
        }

        private void OnAborted(object sender, EventArgs e)
        {
            if (_isAborted) return;
            _isAborted = true;
            Tick -= OnTick;
            KeyDown -= OnKeyDown;
            Aborted -= OnAborted;
            if (_menuPool != null)
            {
                try { _menuPool.CloseAllMenus(); }
                catch (Exception ex) { DiagnosticsManager.LogException("Core.Abort.Menu", ex); }
            }
            if (_modules != null)
            {
                for (int i = _modules.Count - 1; i >= 0; i--)
                {
                    IAvernesAbortableModule abortable = _modules[i] as IAvernesAbortableModule;
                    if (abortable == null) continue;
                    ModuleExecutionGuard.TryRun(_modules[i].Name + ".Abort",
                        delegate { abortable.OnAborted(); });
                }
            }
            ModelStreamingService.CancelAll();
            DiagnosticsManager.OnScriptAborted();
            ModuleExecutionGuard.Reset();
        }

        private void DisableFrontendPauseControl()
        {
            for (int inputGroup = 0; inputGroup <= 2; inputGroup++)
                Function.Call(Hash.DISABLE_CONTROL_ACTION, inputGroup, (int)GTA.Control.FrontendPause);
        }

        private void DisableMenuNavigationControls(bool disableMouseWheel)
        {
            for (int i = 0; i < MenuNavigationControls.Length; i++)
            {
                int control = (int)MenuNavigationControls[i];
                Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, control);
                Function.Call(Hash.DISABLE_CONTROL_ACTION, 1, control);
                Function.Call(Hash.DISABLE_CONTROL_ACTION, 2, control);
            }
            if (disableMouseWheel)
            {
                for (int i = 0; i < MenuMouseWheelControls.Length; i++)
                {
                    int control = (int)MenuMouseWheelControls[i];
                    Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, control);
                    Function.Call(Hash.DISABLE_CONTROL_ACTION, 1, control);
                    Function.Call(Hash.DISABLE_CONTROL_ACTION, 2, control);
                }
            }
            for (int i = 0; i < PhoneOpenControls.Length; i++)
            {
                Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, PhoneOpenControls[i]);
                Function.Call(Hash.DISABLE_CONTROL_ACTION, 1, PhoneOpenControls[i]);
                Function.Call(Hash.DISABLE_CONTROL_ACTION, 2, PhoneOpenControls[i]);
            }
        }

        private void EnableGameplayControls()
        {
            // NativeUI has already consumed menu navigation for this frame.
            // Re-enable normal gameplay input, then suppress only controls reserved
            // for the trainer menu so keys are not processed by both systems.
            for (int inputGroup = 0; inputGroup <= 2; inputGroup++)
                Function.Call(Hash.ENABLE_ALL_CONTROL_ACTIONS, inputGroup);
        }

        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            try { OnKeyDownCore(e); }
            catch (Exception ex)
            {
                try
                {
                    int now = Game.GameTime;
                    if (_lastCoreKeyErrorLogTime == 0 || now < _lastCoreKeyErrorLogTime ||
                        now - _lastCoreKeyErrorLogTime >= 5000)
                    {
                        _lastCoreKeyErrorLogTime = now == 0 ? 1 : now;
                        DiagnosticsManager.LogException("Core.OnKeyDown", ex);
                    }
                }
                catch { }
            }
        }

        private void OnKeyDownCore(KeyEventArgs e)
        {
            if (_isAborted) return;
            if (e.KeyCode == Keys.F9 && _menuPool != null && _menuPool.IsAnyMenuOpen() &&
                _favoritesModule != null && _favoritesModule.HandleFavoriteHotkey())
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                return;
            }

            if (e.KeyCode == Keys.Escape && _menuPool != null && _menuPool.IsAnyMenuOpen())
            {
                _menuPool.CloseAllMenus();
                _suppressPauseUntil = Game.GameTime + 1000;
                e.Handled = true;
                e.SuppressKeyPress = true;
                return;
            }
            if (e.KeyCode == _toggleKey)
            {
                int currentTime = Game.GameTime;
                if (currentTime - _lastToggleTime < 300) return;
                _lastToggleTime = currentTime;

                if (_menuPool != null)
                {
                    if (_menuPool.IsAnyMenuOpen())
                    {
                        _menuPool.CloseAllMenus();
                        DiagnosticsManager.LogInfo("Menu", "Trainer menu closed.");
                    }
                    else
                    {
                        _mainMenu.Visible = true;
                        DiagnosticsManager.LogInfo("Menu", "Trainer menu opened.");
                    }
                }
            }
        }
    }
}

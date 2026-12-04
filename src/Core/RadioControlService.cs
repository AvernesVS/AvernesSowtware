using System;
using GTA;
using GTA.Native;

namespace AvernesTreiner.Core
{
    /// <summary>
    /// Coordinates radio controls shared by PlayerModule and VehicleModule.
    /// User radio controls are enabled in vehicles and on foot only when Mobile
    /// Radio is enabled. Native writes occur only when the effective state changes.
    /// </summary>
    public static class RadioControlService
    {
        private static bool _mobileRadioEnabled;
        private static bool _mobileRadioStateInitialized;
        private static bool _userControlStateInitialized;
        private static bool _userControlEnabled;

        public static void SetMobileRadioEnabled(bool enabled)
        {
            _mobileRadioEnabled = enabled;
            Ped player;
            Vehicle vehicle;
            SetPlayerVehicleState(PlayerStateService.TryGetCurrentVehicle(out player, out vehicle));
        }

        private static bool _lastMobileRadioEnabled;

        public static void SetPlayerVehicleState(bool inVehicle)
        {
            if (!_mobileRadioStateInitialized || _lastMobileRadioEnabled != _mobileRadioEnabled)
            {
                try
                {
                    Function.Call(Hash.SET_MOBILE_RADIO_ENABLED_DURING_GAMEPLAY, _mobileRadioEnabled);
                    _lastMobileRadioEnabled = _mobileRadioEnabled;
                    _mobileRadioStateInitialized = true;
                }
                catch (Exception ex) { DiagnosticsManager.LogException("RadioControl.MobileRadio", ex); }
            }

            bool enableUserControl = inVehicle || _mobileRadioEnabled;
            if (!_userControlStateInitialized || _userControlEnabled != enableUserControl)
            {
                try
                {
                    Function.Call(Hash.SET_USER_RADIO_CONTROL_ENABLED, enableUserControl);
                    _userControlEnabled = enableUserControl;
                    _userControlStateInitialized = true;
                }
                catch (Exception ex) { DiagnosticsManager.LogException("RadioControl.UserControl", ex); }
            }
        }

        public static void RestoreAfterUnload()
        {
            // Do not leave a global input restriction behind when the script is unloaded.
            bool mobileRadioRestored = false;
            bool userControlRestored = false;
            try
            {
                Function.Call(Hash.SET_MOBILE_RADIO_ENABLED_DURING_GAMEPLAY, false);
                mobileRadioRestored = true;
            }
            catch (Exception ex) { DiagnosticsManager.LogException("RadioControl.RestoreMobileRadio", ex); }
            try
            {
                Function.Call(Hash.SET_USER_RADIO_CONTROL_ENABLED, true);
                userControlRestored = true;
            }
            catch (Exception ex) { DiagnosticsManager.LogException("RadioControl.RestoreUserControl", ex); }
            _mobileRadioEnabled = false;
            _lastMobileRadioEnabled = false;
            _mobileRadioStateInitialized = mobileRadioRestored;
            _userControlEnabled = true;
            _userControlStateInitialized = userControlRestored;
        }

    }
}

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
        private static bool _playerInVehicle;
        private static bool _vehicleStateInitialized;
        private static bool _userControlStateInitialized;
        private static bool _userControlEnabled;

        public static void SetMobileRadioEnabled(bool enabled)
        {
            _mobileRadioEnabled = enabled;
            if (!_mobileRadioStateInitialized || _lastMobileRadioEnabled != enabled)
            {
                Function.Call(Hash.SET_MOBILE_RADIO_ENABLED_DURING_GAMEPLAY, enabled);
                _lastMobileRadioEnabled = enabled;
                _mobileRadioStateInitialized = true;
            }

            Ped player;
            bool inVehicle = PlayerStateService.TryGetCharacter(out player) && player.IsInVehicle();
            SetPlayerVehicleState(inVehicle);
        }

        private static bool _lastMobileRadioEnabled;

        public static void SetPlayerVehicleState(bool inVehicle)
        {
            _playerInVehicle = inVehicle;
            _vehicleStateInitialized = true;
            bool enableUserControl = inVehicle || _mobileRadioEnabled;
            if (!_userControlStateInitialized || _userControlEnabled != enableUserControl)
            {
                Function.Call(Hash.SET_USER_RADIO_CONTROL_ENABLED, enableUserControl);
                _userControlEnabled = enableUserControl;
                _userControlStateInitialized = true;
            }
        }

        public static void RestoreAfterUnload()
        {
            // Do not leave a global input restriction behind when the script is unloaded.
            Function.Call(Hash.SET_MOBILE_RADIO_ENABLED_DURING_GAMEPLAY, false);
            Function.Call(Hash.SET_USER_RADIO_CONTROL_ENABLED, true);
            _mobileRadioEnabled = false;
            _lastMobileRadioEnabled = false;
            _mobileRadioStateInitialized = true;
            _playerInVehicle = false;
            _vehicleStateInitialized = false;
            _userControlEnabled = true;
            _userControlStateInitialized = true;
        }

        public static bool MobileRadioEnabled { get { return _mobileRadioEnabled; } }
        public static bool PlayerInVehicle { get { return _vehicleStateInitialized && _playerInVehicle; } }
    }
}

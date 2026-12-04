using GTA;

namespace AvernesTreiner.Core
{
    /// <summary>
    /// Central null-safe access to the active Story Mode protagonist and vehicle.
    /// These helpers deliberately do not cache entity wrappers across ticks.
    /// </summary>
    public static class PlayerStateService
    {
        public static bool TryGetCharacter(out Ped character)
        {
            character = null;
            try
            {
                Ped current = Game.Player.Character;
                if (current == null || !current.Exists()) return false;
                character = current;
                return true;
            }
            catch
            {
                character = null;
                return false;
            }
        }

        public static bool TryGetAliveCharacter(out Ped character)
        {
            if (!TryGetCharacter(out character)) return false;
            try
            {
                if (character.IsDead)
                {
                    character = null;
                    return false;
                }
                return true;
            }
            catch
            {
                character = null;
                return false;
            }
        }

        public static bool TryGetCurrentVehicle(out Ped character, out Vehicle vehicle)
        {
            character = null;
            vehicle = null;
            if (!TryGetCharacter(out character)) return false;
            try
            {
                if (!character.IsInVehicle()) return false;
                Vehicle current = character.CurrentVehicle;
                if (current == null || !current.Exists()) return false;
                vehicle = current;
                return true;
            }
            catch
            {
                character = null;
                vehicle = null;
                return false;
            }
        }
    }
}

using AvernesTreiner.Core;
using GTA;
using GTA.Native;
using NativeUI;
using System.Collections.Generic;

namespace AvernesTreiner.Modules
{
    // Makes ambient pedestrians respond to a firearm being deliberately aimed at them.
    // Civilians flee; armed NPCs and police engage the player. The exact free-aim target
    // native is used so nearby pedestrians are never affected just because they are close.
    public class NpcReactionModule : IAvernesModule
    {
        public string Name { get { return "NPC Reactions"; } }

        private const int ScanIntervalMilliseconds = 150;
        private const int ReactionCooldownMilliseconds = 15000;
        private const float ScanRadius = 85.0f;
        private int _lastScanTime;
        private int _lastCleanupTime;
        private int _lastObservedGameTime;
        private int _lastErrorLogTime;
        private readonly Dictionary<int, ReactionRecord> _reactions =
            new Dictionary<int, ReactionRecord>();

        private sealed class ReactionRecord
        {
            public int ModelHash;
            public int Time;
        }

        public void Initialize(UIMenu mainMenu, MenuPool menuPool)
        {
            // Always-on ambient behavior; no menu item or persistent setting is required.
        }

        public void ReloadSettings()
        {
        }

        public void OnTick()
        {
            try
            {
                int now = Game.GameTime;
                if (_lastObservedGameTime != 0 && now < _lastObservedGameTime)
                {
                    _lastScanTime = 0;
                    _lastCleanupTime = 0;
                    _reactions.Clear();
                }
                _lastObservedGameTime = now;

                if (now - _lastScanTime < ScanIntervalMilliseconds) return;
                _lastScanTime = now;

                Ped player;
                if (!PlayerStateService.TryGetCharacter(out player) || player.IsDead || player.IsInVehicle())
                    return;

                if (!Function.Call<bool>((Hash)0x2E397FD2ECD37C87, Game.Player.Handle) ||
                    !Function.Call<bool>((Hash)0x475768A975D5AD17, player.Handle, 2))
                    return;

                int playerGroup = Function.Call<int>((Hash)0xF162E133B4E7A675, player.Handle);
                Ped[] nearby = World.GetNearbyPeds(player.Position, ScanRadius);
                for (int i = 0; i < nearby.Length; i++)
                {
                    Ped candidate = nearby[i];
                    if (candidate == null || !candidate.Exists() || candidate.Handle == player.Handle ||
                        candidate.IsDead || candidate.IsInVehicle() ||
                        !Function.Call<bool>((Hash)0xB980061DA992779D, candidate.Handle) ||
                        Function.Call<bool>((Hash)0x12534C348C6CB68B, candidate.Handle))
                        continue;

                    if (playerGroup != 0 &&
                        Function.Call<int>((Hash)0xF162E133B4E7A675, candidate.Handle) == playerGroup)
                        continue;

                    if (!Function.Call<bool>((Hash)0x3C06B5C839B38F7B,
                        Game.Player.Handle, candidate.Handle))
                        continue;

                    if (Function.Call<bool>((Hash)0x4859F1FC66A6278E, candidate.Handle, 0))
                        continue;

                    int modelHash = candidate.Model.Hash;
                    ReactionRecord previous;
                    if (_reactions.TryGetValue(candidate.Handle, out previous) &&
                        previous.ModelHash == modelHash &&
                        now >= previous.Time &&
                        now - previous.Time < ReactionCooldownMilliseconds)
                        continue;

                    _reactions[candidate.Handle] = new ReactionRecord
                    {
                        ModelHash = modelHash,
                        Time = now
                    };

                    int pedType = Function.Call<int>((Hash)0xFF059E1E4C01E63C, candidate.Handle);
                    bool armed = Function.Call<bool>((Hash)0x475768A975D5AD17, candidate.Handle, 2);
                    if (armed || pedType == 6 || pedType == 27)
                    {
                        candidate.Task.FightAgainst(player);
                        DiagnosticsManager.LogDetail("NPCReactions",
                            "Armed NPC reacted to being aimed at. Handle: " + candidate.Handle + ".");
                    }
                    else
                    {
                        Function.Call((Hash)0x22B0D0E37CCB840D,
                            candidate.Handle, player.Handle, 120.0f, -1, true, false);
                        DiagnosticsManager.LogDetail("NPCReactions",
                            "Civilian fled after being aimed at. Handle: " + candidate.Handle + ".");
                    }
                    break;
                }

                if (now - _lastCleanupTime >= 30000)
                {
                    _lastCleanupTime = now;
                    _reactions.Clear();
                }
            }
            catch (System.Exception ex)
            {
                int now = Game.GameTime;
                if (_lastErrorLogTime == 0 || now < _lastErrorLogTime ||
                    now - _lastErrorLogTime >= 5000)
                {
                    _lastErrorLogTime = now == 0 ? 1 : now;
                    DiagnosticsManager.LogException("NPCReactions", ex);
                }
            }
        }
    }
}

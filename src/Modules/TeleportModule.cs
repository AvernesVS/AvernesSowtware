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
    public class TeleportModule : IAvernesModule, IAvernesAbortableModule
    {
        public string Name { get { return "Teleport"; } }

        private bool _waypointTeleportPending;
        private bool _directTeleportPending;
        private bool _directTeleportLoadSceneStarted;
        private bool _directTeleportFocusActive;
        private int _directTeleportTargetHandle;
        private Vector3 _directTeleportDestination;
        private bool _directTeleportSettleLandVehicle;
        private int _directTeleportStartTime;
        private int _directTeleportLastCollisionRequestTime;
        private int _directTeleportLastProbeTime;
        private string _directTeleportLabel;
        private float _waypointX;
        private float _waypointY;
        private int _waypointTargetHandle;
        private int _waypointStartTime;
        private int _waypointAttempts;
        private bool _waypointLoadSceneStarted;
        private bool _waypointFocusActive;
        private int _waypointLastCollisionRequestTime;
        private int _waypointLastProbeTime;
        private int _lastObservedPlayerPedHandle;
        private bool _wasPlayerDead;
        private int _respawnCollisionUntil;
        private int _respawnLastCollisionRequestTime;
        private bool _respawnFocusActive;
        private bool TryGetTeleportTarget(Ped player, out int targetHandle)
        {
            targetHandle = 0;
            if (player == null || !player.Exists()) return false;
            if (player.IsInVehicle())
            {
                Vehicle vehicle = player.CurrentVehicle;
                if (vehicle == null || !vehicle.Exists()) return false;
                targetHandle = vehicle.Handle;
            }
            else
            {
                targetHandle = player.Handle;
            }
            return targetHandle != 0;
        }

        // Fixed anchors bypass the generic top-down ground probe, which can select
        // a roof or upper interior floor at multi-level destinations.
        // Humane Labs uses the lower tunnel/hall coordinate beyond the elevator.
        private static readonly Vector3 HumaneLabsLowerHall = new Vector3(3525.495f, 3705.301f, 20.992f);
        private static readonly Vector3 AirportMainEntrance = new Vector3(-1034.6f, -2733.6f, 13.8f);
        private static readonly float[] SafeCoordProbeHeights = new float[] { 1000.0f, 750.0f, 500.0f, 250.0f, 100.0f, 50.0f, 0.0f, -50.0f };
        private static readonly float[] WaypointProbeHeights = new float[] {
            1200.0f, 1000.0f, 900.0f, 800.0f, 700.0f, 600.0f, 500.0f,
            400.0f, 300.0f, 200.0f, 150.0f, 100.0f, 50.0f, 20.0f, 0.0f, -50.0f, -100.0f
        };

        public void Initialize(UIMenu mainMenu, MenuPool menuPool)
        {
            var teleMenu = menuPool.AddSubMenu(mainMenu, Localization.Get("General", "SubmenuTeleport", "Teleport"));

            // Waypoint
            var wpItem = new UIMenuItem(Localization.Get("Teleport", "TeleportWaypoint", "Teleport to Waypoint"), Localization.Get("Teleport", "TeleportWaypointDesc", "Teleports to the marked map location"));
            wpItem.Activated += (sender, selected) =>
            {
                Vector3 wp = World.GetWaypointPosition();
                if (Game.IsWaypointActive && wp != Vector3.Zero)
                {
                    if (_directTeleportPending) CancelDirectTeleport();
                    if (_waypointTeleportPending) CancelWaypointTeleport();
                    _waypointLastCollisionRequestTime = 0;
                    _waypointLastProbeTime = 0;
                    _waypointX = wp.X;
                    _waypointY = wp.Y;
                    Ped player;
                    if (!PlayerStateService.TryGetCharacter(out player)) return;
                    if (!TryGetTeleportTarget(player, out _waypointTargetHandle))
                    {
                        ConfigManager.Notify("~y~Waypoint teleport cancelled: the current vehicle is unavailable.");
                        return;
                    }
                    _waypointStartTime = Game.GameTime;
                    _waypointAttempts = 0;
                    _waypointTeleportPending = true;
                    if (_respawnFocusActive)
                    {
                        Function.Call(Hash.CLEAR_FOCUS);
                        _respawnFocusActive = false;
                    }
                    _waypointFocusActive = true;
                    DiagnosticsManager.LogInfo("Teleport", "Waypoint teleport requested: " + _waypointX + ", " + _waypointY + ".");
                    Function.Call(Hash._SET_FOCUS_AREA, _waypointX, _waypointY, 500.0f, 0.0f, 0.0f, 0.0f);
                    _waypointLoadSceneStarted = Function.Call<bool>(Hash.NEW_LOAD_SCENE_START,
                        _waypointX, _waypointY, 500.0f,
                        0.0f, 0.0f, 0.0f, 300.0f, 0);
                    RequestWaypointCollision();
                    ConfigManager.Notify("~b~Loading waypoint area and finding ground...");
                }
                else
                {
                    ConfigManager.Notify("~r~Set a waypoint on the map first!");
                }
            };
            teleMenu.AddItem(wpItem);

            // Forward Teleport
            var fwdItem = new UIMenuItem(Localization.Get("Teleport", "ForwardTeleport", "Teleport 3m Forward"), Localization.Get("Teleport", "ForwardTeleportDesc", "Moves forward through doors"));
            fwdItem.Activated += (sender, selected) =>
            {
                Ped player;
                if (PlayerStateService.TryGetCharacter(out player))
                    Teleport(player.Position + player.ForwardVector * 3.0f, "3m Forward");
            };
            teleMenu.AddItem(fwdItem);

            // Famous Locations
            AddLocation(teleMenu, Localization.Get("Teleport", "MazeBank", "Maze Bank Summit"), new Vector3(-75.015f, -818.215f, 327.376f));
            AddLocation(teleMenu, Localization.Get("Teleport", "VinewoodSign", "Vinewood Sign"), new Vector3(711.362f, 1198.134f, 349.726f));
            AddLocation(teleMenu, Localization.Get("Teleport", "MountChiliad", "Mount Chiliad Summit"), new Vector3(450.718f, 5566.614f, 806.183f));
            AddLocation(teleMenu, Localization.Get("Teleport", "Airport", "Los Santos International Airport"), new Vector3(-1037.7f, -2737.8f, 14.9f));
            AddLocation(teleMenu, Localization.Get("Teleport", "DelPerroPier", "Del Perro Pier"), new Vector3(-1850.127f, -1231.751f, 14.217f));
            AddLocation(teleMenu, Localization.Get("Teleport", "FortZancudo", "Fort Zancudo Military Base"), new Vector3(-2047.0f, 3132.0f, 33.0f));
            AddLocation(teleMenu, Localization.Get("Teleport", "Prison", "Bolingbroke Penitentiary"), new Vector3(1846.0f, 2585.0f, 46.0f));
            AddLocation(teleMenu, Localization.Get("Teleport", "SandyShoresAirfield", "Sandy Shores Airfield"), new Vector3(1710.2f, 3256.0f, 42.3f));
            AddLocation(teleMenu, Localization.Get("Teleport", "HumaneLabs", "Humane Labs"), HumaneLabsLowerHall);
            AddLocation(teleMenu, Localization.Get("Teleport", "GalileoObservatory", "Galileo Observatory"), new Vector3(-438.804f, 1076.097f, 353.611f));
        }

        private void AddLocation(UIMenu menu, string label, Vector3 coords)
        {
            var item = new UIMenuItem(label, "Teleport to " + label);
            item.Activated += (sender, selected) =>
            {
                Teleport(coords, label);
            };
            menu.AddItem(item);
        }

        private void Teleport(Vector3 pos, string label = null)
        {
            Ped player;
            if (!PlayerStateService.TryGetCharacter(out player)) return;
            int targetHandle;
            if (!TryGetTeleportTarget(player, out targetHandle)) return;
            BeginDirectTeleport(targetHandle, pos, true, label);
        }

        private void BeginDirectTeleport(int targetHandle, Vector3 destination, bool settleLandVehicle, string label)
        {
            if (targetHandle == 0 || !Function.Call<bool>(Hash.DOES_ENTITY_EXIST, targetHandle)) return;
            if (_waypointTeleportPending) CancelWaypointTeleport();
            if (_directTeleportPending) CancelDirectTeleport();

            Ped player;
            if (PlayerStateService.TryGetCharacter(out player) && !player.IsInVehicle())
            {
                Vector3 delta = destination - player.Position;
                float distanceSquared = delta.X * delta.X + delta.Y * delta.Y + delta.Z * delta.Z;
                if (distanceSquared <= 100.0f)
                {
                    Function.Call(Hash.REQUEST_COLLISION_AT_COORD, destination.X, destination.Y, destination.Z);
                    ApplyTeleportEntity(targetHandle, destination, settleLandVehicle);
                    DiagnosticsManager.LogInfo("Teleport", "Immediate local teleport completed: " + (label ?? "nearby destination") + ".");
                    ConfigManager.Notify("~g~Teleport completed.");
                    return;
                }
            }
            _directTeleportTargetHandle = targetHandle;
            _directTeleportDestination = destination;
            _directTeleportSettleLandVehicle = settleLandVehicle;
            _directTeleportStartTime = Game.GameTime;
            _directTeleportLastCollisionRequestTime = 0;
            _directTeleportLastProbeTime = 0;
            _directTeleportLabel = label;
            _directTeleportPending = true;
            if (_respawnFocusActive)
            {
                Function.Call(Hash.CLEAR_FOCUS);
                _respawnFocusActive = false;
            }
            _directTeleportFocusActive = true;
            Function.Call(Hash._SET_FOCUS_AREA, destination.X, destination.Y, destination.Z,
                0.0f, 0.0f, 0.0f);
            _directTeleportLoadSceneStarted = Function.Call<bool>(Hash.NEW_LOAD_SCENE_START,
                destination.X, destination.Y, destination.Z,
                0.0f, 0.0f, 0.0f, 300.0f, 0);
            RequestDirectTeleportCollision();
            DiagnosticsManager.LogInfo("Teleport", "Direct teleport requested: " + (label ?? "custom destination") + ", target=" + targetHandle + ".");
            ConfigManager.Notify("~b~Loading destination and collision...");
        }

        private void ApplyTeleportEntity(int targetHandle, Vector3 pos, bool settleLandVehicle)
        {
            if (targetHandle == 0 || !Function.Call<bool>(Hash.DOES_ENTITY_EXIST, targetHandle)) return;
            Function.Call(Hash.REQUEST_COLLISION_AT_COORD, pos.X, pos.Y, pos.Z);
            Function.Call(Hash.SET_ENTITY_COORDS_NO_OFFSET, targetHandle,
                pos.X, pos.Y, pos.Z, false, false, false);
            Function.Call(Hash.SET_ENTITY_VELOCITY, targetHandle, 0.0f, 0.0f, 0.0f);

            // Cars and motorcycles can otherwise remain slightly below/above the
            // streamed road surface after a distant teleport. Do not ground boats,
            // helicopters, planes, trains or other special vehicle classes.
            if (settleLandVehicle && Function.Call<bool>(Hash.IS_ENTITY_A_VEHICLE, targetHandle))
            {
                int vehicleClass = Function.Call<int>(Hash.GET_VEHICLE_CLASS, targetHandle);
                if (vehicleClass >= 0 && vehicleClass <= 13)
                    Function.Call<bool>(Hash.SET_VEHICLE_ON_GROUND_PROPERLY, targetHandle, 5.0f);
            }
        }

        private void RequestDirectTeleportCollision()
        {
            Function.Call(Hash.REQUEST_COLLISION_AT_COORD, _directTeleportDestination.X,
                _directTeleportDestination.Y, _directTeleportDestination.Z);
            Function.Call(Hash.REQUEST_COLLISION_AT_COORD, _directTeleportDestination.X,
                _directTeleportDestination.Y, _directTeleportDestination.Z + 100.0f);
            Function.Call(Hash.REQUEST_COLLISION_AT_COORD, _directTeleportDestination.X,
                _directTeleportDestination.Y, _directTeleportDestination.Z + 500.0f);
        }

        private void ProcessDirectTeleport()
        {
            int now = Game.GameTime;
            if (now < _directTeleportStartTime)
            {
                // GameTime can reset during a session transition; restart the bounded wait.
                _directTeleportStartTime = now;
                _directTeleportLastCollisionRequestTime = 0;
                _directTeleportLastProbeTime = 0;
            }
            if (_directTeleportTargetHandle == 0 ||
                !Function.Call<bool>(Hash.DOES_ENTITY_EXIST, _directTeleportTargetHandle))
            {
                CancelDirectTeleport();
                ConfigManager.Notify("~r~Teleport cancelled: target no longer exists.");
                return;
            }

            Ped player;
            if (!PlayerStateService.TryGetCharacter(out player))
            {
                CancelDirectTeleport();
                return;
            }
            int currentTargetHandle;
            if (!TryGetTeleportTarget(player, out currentTargetHandle))
            {
                CancelDirectTeleport();
                ConfigManager.Notify("~y~Teleport cancelled because the current vehicle is unavailable.");
                return;
            }
            if (currentTargetHandle != _directTeleportTargetHandle)
            {
                CancelDirectTeleport();
                ConfigManager.Notify("~y~Teleport cancelled because the active player or vehicle changed.");
                return;
            }

            if (now - _directTeleportLastCollisionRequestTime >= 250)
            {
                _directTeleportLastCollisionRequestTime = now;
                Function.Call(Hash._SET_FOCUS_AREA, _directTeleportDestination.X,
                    _directTeleportDestination.Y, _directTeleportDestination.Z,
                    0.0f, 0.0f, 0.0f);
                RequestDirectTeleportCollision();
            }

            int elapsed = now - _directTeleportStartTime;
            bool sceneLoaded = Function.Call<bool>(Hash.IS_NEW_LOAD_SCENE_LOADED);
            bool streamingReady = sceneLoaded || !_directTeleportLoadSceneStarted || elapsed >= 4000;
            bool humaneLabsInterior = _directTeleportDestination.DistanceTo(HumaneLabsLowerHall) < 0.1f;
            bool airportMainEntrance = _directTeleportDestination.DistanceTo(AirportMainEntrance) < 0.1f;
            bool mountChiliadSummit = Math.Abs(_directTeleportDestination.X - 450.718f) < 0.1f && Math.Abs(_directTeleportDestination.Y - 5566.614f) < 0.1f && Math.Abs(_directTeleportDestination.Z - 806.183f) < 0.1f;
            if ((humaneLabsInterior || airportMainEntrance || mountChiliadSummit) && elapsed >= 1000 && streamingReady)
            {
                int completedTarget = _directTeleportTargetHandle;
                ApplyTeleportEntity(completedTarget, _directTeleportDestination, false);
                _directTeleportPending = false;
                _directTeleportTargetHandle = 0;
                StopDirectTeleportStreaming();
                string destinationName = humaneLabsInterior ? "Humane Labs interior" :
                    (airportMainEntrance ? "LSIA main entrance" : "Mount Chiliad summit ground point");
                DiagnosticsManager.LogInfo("Teleport", destinationName + " teleport completed at its fixed coordinate.");
                ConfigManager.Notify("~g~Teleported: " + destinationName);
                return;
            }
            if (elapsed >= 1000 && streamingReady &&
                now - _directTeleportLastProbeTime >= 250)
            {
                _directTeleportLastProbeTime = now;
                float groundZ;
                bool groundFound = TryGetGroundHeight(_directTeleportDestination.X,
                    _directTeleportDestination.Y, out groundZ);

                float waterZ = 0.0f;
                bool waterFound = false;
                if (!groundFound)
                {
                    using (OutputArgument waterHeight = new OutputArgument())
                    {
                        waterFound = Function.Call<bool>(Hash.GET_WATER_HEIGHT,
                            _directTeleportDestination.X, _directTeleportDestination.Y,
                            _directTeleportDestination.Z + 1000.0f, waterHeight);
                        if (waterFound) waterZ = waterHeight.GetResult<float>();
                    }
                    waterFound = waterFound && !float.IsNaN(waterZ) &&
                        !float.IsInfinity(waterZ) && waterZ > -200.0f && waterZ < 1200.0f;
                }

                Vector3 safeNavmeshDestination = Vector3.Zero;
                bool safeNavmeshFound = false;
                if (!groundFound && !waterFound)
                {
                    // A loaded scene is not proof that the destination has a safe surface.
                    // Try nearby navmesh-safe coordinates before considering the teleport ready.
                    for (int i = 0; i < SafeCoordProbeHeights.Length; i++)
                    {
                        Vector3 safePosition = World.GetSafeCoordForPed(
                            new Vector3(_directTeleportDestination.X, _directTeleportDestination.Y,
                                SafeCoordProbeHeights[i]), false, 0);
                        if (safePosition == Vector3.Zero ||
                            Math.Abs(safePosition.X - _directTeleportDestination.X) > 15.0f ||
                            Math.Abs(safePosition.Y - _directTeleportDestination.Y) > 15.0f ||
                            safePosition.Z <= -200.0f || safePosition.Z >= 1200.0f)
                            continue;

                        safeNavmeshDestination = safePosition + new Vector3(0.0f, 0.0f, 1.0f);
                        safeNavmeshFound = true;
                        break;
                    }
                }

                if (groundFound || waterFound || safeNavmeshFound)
                {
                    Vector3 destination = safeNavmeshFound
                        ? safeNavmeshDestination
                        : _directTeleportDestination;
                    if (groundFound)
                        destination.Z = groundZ + 1.0f;
                    else if (waterFound)
                        destination.Z = waterZ + 1.0f;

                    int completedTarget = _directTeleportTargetHandle;
                    string completedLabel = _directTeleportLabel;
                    ApplyTeleportEntity(completedTarget, destination, _directTeleportSettleLandVehicle);
                    // Critical: clear the pending flag before returning. Without this,
                    // ProcessDirectTeleport reapplies the same coordinates every tick,
                    // snapping the player back and making movement appear frozen.
                    _directTeleportPending = false;
                    _directTeleportTargetHandle = 0;
                    string message = string.IsNullOrEmpty(completedLabel)
                        ? "~g~Teleport completed."
                        : "~g~Teleported: " + completedLabel;
                    StopDirectTeleportStreaming();
                    DiagnosticsManager.LogInfo("Teleport", "Direct teleport completed: " + (completedLabel ?? "custom destination") + ", target=" + completedTarget + ".");
                    ConfigManager.Notify(message);
                    return;
                }
            }

            if (elapsed > 20000)
            {
                CancelDirectTeleport();
                DiagnosticsManager.LogWarning("Teleport", "Direct teleport timed out because no safe collision surface was confirmed.");
                ConfigManager.Notify("~r~Destination collision did not load. No teleport was made.");
            }
        }

        private void CancelDirectTeleport()
        {
            if (_directTeleportPending) DiagnosticsManager.LogInfo("Teleport", "Direct teleport cancelled.");
            _directTeleportPending = false;
            _directTeleportTargetHandle = 0;
            StopDirectTeleportStreaming();
        }

        private void StopDirectTeleportStreaming()
        {
            if (_directTeleportLoadSceneStarted)
                Function.Call(Hash.NEW_LOAD_SCENE_STOP);
            if (_directTeleportFocusActive)
                Function.Call(Hash.CLEAR_FOCUS);
            _directTeleportLoadSceneStarted = false;
            _directTeleportFocusActive = false;
            _directTeleportLabel = null;
        }

        public void ReloadSettings() { }

        public void OnAborted()
        {
            bool directActive = _directTeleportPending || _directTeleportLoadSceneStarted || _directTeleportFocusActive;
            bool waypointActive = _waypointTeleportPending || _waypointLoadSceneStarted || _waypointFocusActive;
            try
            {
                if (directActive) CancelDirectTeleport();
            }
            catch (Exception ex)
            {
                DiagnosticsManager.LogException("Teleport.Abort.Direct", ex);
                if (_directTeleportLoadSceneStarted) { try { Function.Call(Hash.NEW_LOAD_SCENE_STOP); } catch { } }
                if (_directTeleportFocusActive) { try { Function.Call(Hash.CLEAR_FOCUS); } catch { } }
            }
            try
            {
                if (waypointActive) CancelWaypointTeleport();
            }
            catch (Exception ex)
            {
                DiagnosticsManager.LogException("Teleport.Abort.Waypoint", ex);
                if (_waypointLoadSceneStarted) { try { Function.Call(Hash.NEW_LOAD_SCENE_STOP); } catch { } }
                if (_waypointFocusActive) { try { Function.Call(Hash.CLEAR_FOCUS); } catch { } }
            }
            _directTeleportPending = false;
            _directTeleportLoadSceneStarted = false;
            _directTeleportFocusActive = false;
            _directTeleportTargetHandle = 0;
            _directTeleportLabel = null;
            _waypointTeleportPending = false;
            _waypointLoadSceneStarted = false;
            _waypointFocusActive = false;
            _waypointTargetHandle = 0;
            if (_respawnFocusActive) { try { Function.Call(Hash.CLEAR_FOCUS); } catch { } }
            _respawnFocusActive = false;
            _respawnCollisionUntil = 0;
        }

        public void OnTick()
        {
            try { OnTickCore(); }
            catch (Exception ex)
            {
                ModuleExecutionGuard.Report("Teleport.OnTick", ex);
                bool directActive = _directTeleportPending || _directTeleportLoadSceneStarted || _directTeleportFocusActive;
                if (_directTeleportLoadSceneStarted) { try { Function.Call(Hash.NEW_LOAD_SCENE_STOP); } catch { } }
                if (_waypointLoadSceneStarted && !directActive) { try { Function.Call(Hash.NEW_LOAD_SCENE_STOP); } catch { } }
                if ((_directTeleportFocusActive || _waypointFocusActive) && !_respawnFocusActive) { try { Function.Call(Hash.CLEAR_FOCUS); } catch { } }
                _directTeleportPending = false;
                _directTeleportLoadSceneStarted = false;
                _directTeleportFocusActive = false;
                _directTeleportTargetHandle = 0;
                _directTeleportLabel = null;
                _waypointTeleportPending = false;
                _waypointLoadSceneStarted = false;
                _waypointFocusActive = false;
                _waypointTargetHandle = 0;
                if (_respawnFocusActive && !_directTeleportFocusActive && !_waypointFocusActive) { try { Function.Call(Hash.CLEAR_FOCUS); } catch { } }
                _respawnFocusActive = false;
                _respawnCollisionUntil = 0;
            }
        }

        private void OnTickCore()
        {
            MaintainRespawnCollision();
            if (_directTeleportPending)
            {
                ProcessDirectTeleport();
                return;
            }
            if (!_waypointTeleportPending) return;

            int now = Game.GameTime;
            if (now < _waypointStartTime)
            {
                _waypointStartTime = now;
                _waypointLastCollisionRequestTime = 0;
                _waypointLastProbeTime = 0;
                _waypointAttempts = 0;
            }
            _waypointAttempts++;

            // A protagonist/vehicle switch during streaming invalidates the original
            // teleport target. Do not move an old ped or a recycled entity handle.
            Ped activePlayer;
            if (!PlayerStateService.TryGetCharacter(out activePlayer))
            {
                CancelWaypointTeleport();
                ConfigManager.Notify("~y~Teleport cancelled because the active character is unavailable.");
                return;
            }

            int activeTargetHandle;
            if (!TryGetTeleportTarget(activePlayer, out activeTargetHandle))
            {
                CancelWaypointTeleport();
                ConfigManager.Notify("~y~Teleport cancelled because the current vehicle is unavailable.");
                return;
            }
            if (activeTargetHandle != _waypointTargetHandle)
            {
                CancelWaypointTeleport();
                ConfigManager.Notify("~y~Teleport cancelled because the active player or vehicle changed.");
                return;
            }

            if (now - _waypointLastCollisionRequestTime >= 250)
            {
                _waypointLastCollisionRequestTime = now;
                Function.Call(Hash._SET_FOCUS_AREA, _waypointX, _waypointY, 500.0f, 0.0f, 0.0f, 0.0f);
                RequestWaypointCollision();
            }

            int elapsed = now - _waypointStartTime;
            bool sceneLoaded = Function.Call<bool>(Hash.IS_NEW_LOAD_SCENE_LOADED);

            // NEW_LOAD_SCENE_START can fail for some destinations even though collision
            // requests still work. Do not wait for a scene flag that will never become true.
            // If streaming is slow, begin probing after a short fallback window; the ground
            // native itself must still confirm a valid surface before any teleport occurs.
            bool streamingReady = sceneLoaded || !_waypointLoadSceneStarted || elapsed >= 4000;
            bool mayProbe = elapsed >= 1200 && streamingReady &&
                now - _waypointLastProbeTime >= 250;
            if (mayProbe)
            {
                _waypointLastProbeTime = now;
                float groundZ;
                if (TryGetGroundHeight(_waypointX, _waypointY, out groundZ))
                {
                    CompleteWaypointTeleport(new Vector3(_waypointX, _waypointY, groundZ + 1.0f),
                        "~g~Teleported to waypoint at ground level.");
                    return;
                }

                // A waypoint can be placed over water, where terrain ground does not exist.
                using (OutputArgument waterHeight = new OutputArgument())
                {
                    if (Function.Call<bool>(Hash.GET_WATER_HEIGHT, _waypointX, _waypointY, 1000.0f, waterHeight))
                    {
                        float waterZ = waterHeight.GetResult<float>();
                        if (!float.IsNaN(waterZ) && !float.IsInfinity(waterZ) &&
                            waterZ > -200.0f && waterZ < 1200.0f)
                        {
                            CompleteWaypointTeleport(new Vector3(_waypointX, _waypointY, waterZ + 1.0f),
                                "~g~Teleported to waypoint at water level.", false);
                            return;
                        }
                    }
                }

                // Ask the game for a nearby navmesh-safe position if the exact point
                // is on an unusable slope or surface. Never accept a distant fallback.
                for (int i = 0; i < SafeCoordProbeHeights.Length; i++)
                {
                    Vector3 safePosition = World.GetSafeCoordForPed(
                        new Vector3(_waypointX, _waypointY, SafeCoordProbeHeights[i]), false, 0);
                    if (safePosition == Vector3.Zero ||
                        Math.Abs(safePosition.X - _waypointX) > 25.0f ||
                        Math.Abs(safePosition.Y - _waypointY) > 25.0f ||
                        safePosition.Z <= -200.0f || safePosition.Z >= 1200.0f)
                        continue;

                    CompleteWaypointTeleport(safePosition + new Vector3(0.0f, 0.0f, 1.0f),
                        "~g~Teleported to the nearest safe ground near waypoint.");
                    return;
                }
            }

            if (elapsed > 20000 || _waypointAttempts > 1200)
            {
                CancelWaypointTeleport();
                DiagnosticsManager.LogWarning("Teleport", "Waypoint teleport timed out without a safe ground/water/navmesh result.");
                ConfigManager.Notify("~r~Could not resolve a safe surface at this waypoint. No teleport was made.");
            }
        }

        private void MaintainRespawnCollision()
        {
            Ped player;
            if (!PlayerStateService.TryGetCharacter(out player)) return;
            if (player.IsDead)
            {
                _wasPlayerDead = true;
                if (_directTeleportPending) CancelDirectTeleport();
                if (_waypointTeleportPending) CancelWaypointTeleport();
                return;
            }
            if (_lastObservedPlayerPedHandle == 0) _lastObservedPlayerPedHandle = player.Handle;
            if (_wasPlayerDead || (_lastObservedPlayerPedHandle != 0 && _lastObservedPlayerPedHandle != player.Handle))
            {
                _wasPlayerDead = false;
                _lastObservedPlayerPedHandle = player.Handle;
                _respawnCollisionUntil = Game.GameTime + 3000;
                _respawnLastCollisionRequestTime = 0;
                // Focus/scene streaming are process-global GTA state. Do not let
                // respawn maintenance take ownership while a teleport owns focus.
                _respawnFocusActive = !_directTeleportPending && !_waypointTeleportPending;
                if (_respawnFocusActive)
                    Function.Call(Hash._SET_FOCUS_AREA, player.Position.X, player.Position.Y, player.Position.Z, 0.0f, 0.0f, 0.0f);
                DiagnosticsManager.LogInfo("Teleport", "Respawn detected; refreshing nearby collision and scene streaming.");
            }
            if (_respawnCollisionUntil == 0) return;
            int now = Game.GameTime;
            if (now >= _respawnCollisionUntil)
            {
                _respawnCollisionUntil = 0;
                if (_respawnFocusActive && !_directTeleportPending && !_waypointTeleportPending)
                    Function.Call(Hash.CLEAR_FOCUS);
                _respawnFocusActive = false;
                return;
            }
            if (now - _respawnLastCollisionRequestTime >= 250)
            {
                _respawnLastCollisionRequestTime = now;
                Vector3 position = player.Position;
                Function.Call(Hash.REQUEST_COLLISION_AT_COORD, position.X, position.Y, position.Z);
                Function.Call(Hash.REQUEST_COLLISION_AT_COORD, position.X, position.Y, position.Z + 50.0f);
            }
        }

        private void RequestWaypointCollision()
{
            // Ask for collision at several elevations; one high-altitude request
            // is not enough for every terrain and interior streaming state.
            Function.Call(Hash.REQUEST_COLLISION_AT_COORD, _waypointX, _waypointY, 1000.0f);
            Function.Call(Hash.REQUEST_COLLISION_AT_COORD, _waypointX, _waypointY, 500.0f);
            Function.Call(Hash.REQUEST_COLLISION_AT_COORD, _waypointX, _waypointY, 100.0f);
            Function.Call(Hash.REQUEST_COLLISION_AT_COORD, _waypointX, _waypointY, 0.0f);
        }

        private void CompleteWaypointTeleport(Vector3 destination, string message, bool settleLandVehicle = true)
        {
            _waypointTeleportPending = false;
            bool targetExists = _waypointTargetHandle != 0 &&
                Function.Call<bool>(Hash.DOES_ENTITY_EXIST, _waypointTargetHandle);
            if (targetExists)
            {
                ApplyTeleportEntity(_waypointTargetHandle, destination, settleLandVehicle);
                StopWaypointStreaming();
                DiagnosticsManager.LogInfo("Teleport", "Waypoint teleport completed: target=" + _waypointTargetHandle + ".");
                ConfigManager.Notify(message);
            }
            else
            {
                StopWaypointStreaming();
                ConfigManager.Notify("~r~Teleport cancelled: the original player/vehicle no longer exists.");
            }
            _waypointTargetHandle = 0;
        }

        private void CancelWaypointTeleport()
        {
            if (_waypointTeleportPending) DiagnosticsManager.LogInfo("Teleport", "Waypoint teleport cancelled.");
            _waypointTeleportPending = false;
            _waypointTargetHandle = 0;
            StopWaypointStreaming();
        }

        private void StopWaypointStreaming()
        {
            if (_waypointLoadSceneStarted)
                Function.Call(Hash.NEW_LOAD_SCENE_STOP);
            if (_waypointFocusActive)
                Function.Call(Hash.CLEAR_FOCUS);

            _waypointLoadSceneStarted = false;
            _waypointFocusActive = false;
        }

        private bool TryGetGroundHeight(float x, float y, out float groundZ)
        {
            for (int i = 0; i < WaypointProbeHeights.Length; i++)
            {
                using (OutputArgument result = new OutputArgument())
                {
                    bool found = Function.Call<bool>(Hash.GET_GROUND_Z_FOR_3D_COORD,
                        x, y, WaypointProbeHeights[i], result, false, false);
                    if (!found)
                    {
                        // Some streamed surfaces are reported only when water is included
                        // in the ground query. Keep the explicit water-height fallback too.
                        found = Function.Call<bool>(Hash.GET_GROUND_Z_FOR_3D_COORD,
                            x, y, WaypointProbeHeights[i], result, true, false);
                    }
                    if (!found) continue;

                    float z = result.GetResult<float>();
                    if (float.IsNaN(z) || float.IsInfinity(z)) continue;
                    if (z > WaypointProbeHeights[i] + 1.0f || z < -200.0f) continue;
                    groundZ = z;
                    return true;
                }
            }
            groundZ = 0.0f;
            return false;
        }
    }
}

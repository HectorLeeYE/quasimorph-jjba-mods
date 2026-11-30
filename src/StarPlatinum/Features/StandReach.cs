using System;
using System.Reflection;
using HarmonyLib;
using MGSC;

namespace StarPlatinum.Features
{
    /// <summary>
    /// Star Platinum's reach: the player can melee (and so trigger the ORA barrage) an enemy up to
    /// <see cref="ModConfig.StandReach"/> tiles away instead of only adjacent ones.
    ///
    /// Vanilla flow: left-clicking a hostile creature with a melee weapon or bare hands queues
    /// MoveCommands along a path, and PlayerInteractionSystem.MovePlayer turns the final step into
    /// ProcessMeleeAttack when the target is adjacent. Two prefixes extend that:
    ///  1. EvaluatePrimaryCursorAction: a click on a hostile creature within reach (but not
    ///     adjacent) with a clear line queues one MoveCommand onto that creature's cell.
    ///  2. MovePlayer: a step onto a hostile creature within reach runs the game's own
    ///     ProcessMeleeAttack (weapon checks, ammo, animation, combat log, barrage) and stops there.
    /// Distances use the game's CellPosition.Distance (rounded Euclidean: (2,0) and (2,1) are 2,
    /// (2,2) is 3).
    /// </summary>
    internal static class StandReach
    {
        /// <summary>
        /// What may lie between the player and the target: hazards and mines are fine, but walls,
        /// objects, closed/blocked doors, fences, unexplored cells and other creatures block the punch.
        /// </summary>
        private const ObstacleType BetweenMask = ObstacleType.Mine | ObstacleType.Player | ObstacleType.Deep
            | ObstacleType.Toxic | ObstacleType.Fire | ObstacleType.Gas | ObstacleType.Roots | ObstacleType.OneWayCorridor;

        /// <summary>The target's own cell is occupied by the target.</summary>
        private const ObstacleType TargetMask = BetweenMask | ObstacleType.Monster;

        private static Func<Creatures, int, int, Creature, bool> _processMeleeAttack;

        internal static bool TryPatch(Harmony harmony)
        {
            if (Plugin.Config.StandReach <= 1)
            {
                return false;
            }

            try
            {
                MethodInfo melee = AccessTools.Method(typeof(PlayerInteractionSystem), "ProcessMeleeAttack",
                    new[] { typeof(Creatures), typeof(int), typeof(int), typeof(Creature) });
                MethodInfo click = AccessTools.Method(typeof(PlayerInteractionSystem), "EvaluatePrimaryCursorAction");
                MethodInfo move = FindMovePlayer();

                if (melee == null || click == null || move == null)
                {
                    Log.Warn("Stand reach disabled: PlayerInteractionSystem." +
                        (melee == null ? "ProcessMeleeAttack" : click == null ? "EvaluatePrimaryCursorAction" : "MovePlayer") +
                        " was not found. A game update probably changed it.");
                    return false;
                }

                _processMeleeAttack = (Func<Creatures, int, int, Creature, bool>)Delegate.CreateDelegate(
                    typeof(Func<Creatures, int, int, Creature, bool>), melee);

                harmony.Patch(move, prefix: new HarmonyMethod(typeof(StandReach), nameof(MovePlayerPrefix)));
                harmony.Patch(click, prefix: new HarmonyMethod(typeof(StandReach), nameof(ClickPrefix)));
                return true;
            }
            catch (Exception e)
            {
                Log.Error("Stand reach disabled: patching failed", e);
                return false;
            }
        }

        /// <summary>The MovePlayer overload that takes the pass mask (the other one forwards to it).</summary>
        private static MethodInfo FindMovePlayer()
        {
            foreach (MethodInfo method in AccessTools.GetDeclaredMethods(typeof(PlayerInteractionSystem)))
            {
                if (method.Name != "MovePlayer" || method.ReturnType != typeof(bool))
                {
                    continue;
                }

                foreach (ParameterInfo p in method.GetParameters())
                {
                    if (p.Name == "passMask" && p.ParameterType == typeof(ObstacleType))
                    {
                        return method;
                    }
                }
            }

            return null;
        }

        public static bool ClickPrefix(PlayerCommandQueue playerCommandQueue, GameCamera gameCam, MapRenderer mapRenderer,
            MapGrid mapGrid, Creatures creatures, ItemsOnFloor itemsOnFloor, MapObstacles mapObstacles, MapEntities mapEntities)
        {
            try
            {
                PathfindingSystem.RaycastDestinationCell(gameCam, mapRenderer, mapGrid, creatures, itemsOnFloor, mapObstacles,
                    mapEntities, out Creature target, out MapObstacle _, out CellPosition _, out bool _);

                if (!(target is Monster monster) || creatures?.Player == null)
                {
                    return true;
                }

                MapCell cell = mapGrid.GetCell(monster.CreatureData.Position);
                if (cell == null || !cell.isSeen || !InReach(mapGrid, creatures.Player, monster))
                {
                    return true;
                }

                playerCommandQueue.Clear();
                playerCommandQueue.Add(new MoveCommand(monster.CreatureData.Position.X, monster.CreatureData.Position.Y));
                return false;
            }
            catch (Exception e)
            {
                Log.ErrorOnce("Stand reach (click)", e);
                return true;
            }
        }

        public static bool MovePlayerPrefix(MapGrid mapGrid, Creatures creatures, TurnMetadata turnMetadata, int x, int y,
            bool ignoreMonsters, ref bool __result)
        {
            if (ignoreMonsters || creatures?.Player == null)
            {
                return true;
            }

            try
            {
                Monster monster = creatures.GetMonster(x, y);
                if (monster == null || !InReach(mapGrid, creatures.Player, monster))
                {
                    return true;
                }

                if (!_processMeleeAttack(creatures, x, y, monster))
                {
                    // Same feedback as the game gives for a failed adjacent attack (e.g. broken weapon).
                    SingletonMonoBehaviour<SoundController>.Instance.PlayUiSound(SingletonMonoBehaviour<SoundsStorage>.Instance.EmptyAttack);
                    turnMetadata.StartPause(0.125f);
                }

                __result = false; // the game returns false after a melee attack too
                return false;
            }
            catch (Exception e)
            {
                Log.ErrorOnce("Stand reach (attack)", e);
                return true;
            }
        }

        /// <summary>
        /// A hostile creature further than adjacent but within reach, with a clear line to it, while the
        /// player holds a melee weapon or nothing (and bare hands only, if configured).
        /// </summary>
        private static bool InReach(MapGrid mapGrid, Player player, Monster target)
        {
            ModConfig config = Plugin.Config;
            if (target.IsAlly(player) || !target.CreatureData.Health.Alive || !player.CreatureData.Health.Alive)
            {
                return false;
            }

            CellPosition from = player.CreatureData.Position;
            CellPosition to = target.CreatureData.Position;
            int distance = CellPosition.Distance(from, to);
            if (distance <= 1 || distance > config.StandReach)
            {
                return false;
            }

            BasePickupItem weapon = player.CreatureData.Inventory.CurrentWeapon;
            WeaponRecord record = weapon?.Record<WeaponRecord>();
            bool melee = weapon == null || record == null || record.IsMelee;
            bool unarmed = weapon == null || weapon.IsImplicit;
            if (!melee || (config.StandReachUnarmedOnly && !unarmed))
            {
                return false;
            }

            return HasClearLine(mapGrid, from, to, distance);
        }

        /// <summary>Is there a chain of adjacent, passable cells that closes in on the target every step?</summary>
        private static bool HasClearLine(MapGrid mapGrid, CellPosition current, CellPosition target, int stepsLeft)
        {
            int currentDistance = CellPosition.Distance(current, target);
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    if (dx == 0 && dy == 0)
                    {
                        continue;
                    }

                    var next = new CellPosition(current.X + dx, current.Y + dy);
                    if (next.X == target.X && next.Y == target.Y)
                    {
                        if (mapGrid.IsPassable(current, next, TargetMask))
                        {
                            return true;
                        }

                        continue;
                    }

                    if (stepsLeft <= 1
                        || CellPosition.Distance(next, target) >= currentDistance
                        || mapGrid.GetCell(next) == null
                        || !mapGrid.IsPassable(current, next, BetweenMask))
                    {
                        continue;
                    }

                    if (HasClearLine(mapGrid, next, target, stepsLeft - 1))
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }
}

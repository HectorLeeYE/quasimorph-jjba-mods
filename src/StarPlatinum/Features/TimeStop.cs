using System;
using System.Collections.Generic;
using MGSC;
using StarPlatinum.Fx;
using UnityEngine;

namespace StarPlatinum.Features
{
    /// <summary>
    /// "Star Platinum: The World". On the hotkey, every hostile creature on the level is frozen
    /// for a few rounds, then time resumes and the ability recharges.
    ///
    /// Freezing reuses the game's own StunEffect: Monster.ProcessActionPoint skips the action
    /// whenever WoundSystem.HasAnyStun is true (IgnoreStun is only consulted by attacks that try
    /// to stun, so this works on every monster). Unlike the game's MercuryTimeStopDebuff, stun
    /// does not make the target invulnerable, so frozen enemies can be punched.
    ///
    /// StunEffect ticks once per action point, so each frozen creature's stun is topped up every
    /// round to cover its action points, and removed by hand when time resumes. Rounds are
    /// counted from RaidMetadata.TurnNumber (incremented once per round by DungeonGameMode).
    /// </summary>
    internal static class TimeStop
    {
        private static readonly List<Creature> Frozen = new List<Creature>();

        private static int _turnsLeft;
        private static bool _resumePending;
        private static int _cooldownLeft;
        private static int _lastTurn = int.MinValue;
        private static bool _inDungeon;

        internal static bool Active => _turnsLeft > 0 || _resumePending;

        internal static int TurnsLeft => _turnsLeft;

        internal static int CooldownLeft => _cooldownLeft;

        internal static bool InDungeon => _inDungeon;

        /// <summary>
        /// Logs a warning if the hotkey is also one of the game's default in-raid bindings
        /// (records with an empty Layout; "UI" and "Hotkeys" layouts apply to menus and the ship).
        /// </summary>
        internal static void WarnIfKeyConflicts()
        {
            KeyCode key = Plugin.Config.TimeStopKey;
            if (!Plugin.Config.TimeStopEnabled || key == KeyCode.None)
            {
                return;
            }

            try
            {
                var clashes = new List<string>();
                foreach (GameKeyRecord record in Data.Keybinding.Records)
                {
                    if (string.IsNullOrEmpty(record.Layout) && (IsSingleKey(record.Bind1, key) || IsSingleKey(record.Bind2, key)))
                    {
                        clashes.Add(record.Id);
                    }
                }

                if (clashes.Count > 0)
                {
                    Log.Warn("TimeStopKey " + key + " is also bound by the game to: " + string.Join(", ", clashes) +
                        ". Pick a free key in " + ModConfig.ConfigPath + " (free by default: B, D, K, L, U, W).");
                }
            }
            catch (Exception e)
            {
                Log.ErrorOnce("Key conflict check", e);
            }
        }

        private static bool IsSingleKey(List<KeyCode> bind, KeyCode key)
        {
            return bind != null && bind.Count == 1 && bind[0] == key;
        }

        internal static void OnDungeonEntered(State state)
        {
            // A new level (or a loaded save) has new creature objects; any old freeze is moot.
            _turnsLeft = 0;
            _resumePending = false;
            Frozen.Clear();
            _inDungeon = true;
            _lastTurn = state?.Get<RaidMetadata>()?.TurnNumber ?? int.MinValue;

            CombatLogText.Bind(state);
            StandFx.Ensure().ResetTimeStopVisuals();
        }

        internal static void OnDungeonLeft()
        {
            _turnsLeft = 0;
            _resumePending = false;
            Frozen.Clear();
            _inDungeon = false;
            _lastTurn = int.MinValue;

            CombatLogText.Bind(null);
            if (StandFx.Instance != null)
            {
                StandFx.Instance.ResetTimeStopVisuals();
            }
        }

        /// <summary>Back on the ship or in the menu: the next raid starts with The World ready.</summary>
        internal static void OnRaidOver()
        {
            OnDungeonLeft();
            _cooldownLeft = 0;
        }

        /// <summary>Called every frame while in a raid.</summary>
        internal static void Update(State state)
        {
            if (state == null)
            {
                return;
            }

            RaidMetadata raid = state.Get<RaidMetadata>();
            Creatures creatures = state.Get<Creatures>();
            if (raid == null || creatures == null || creatures.Player == null)
            {
                return;
            }

            if (!_inDungeon)
            {
                // Hooks fired in an unexpected order; recover instead of doing nothing.
                OnDungeonEntered(state);
            }

            int turn = raid.TurnNumber;
            if (_lastTurn == int.MinValue)
            {
                _lastTurn = turn;
            }

            if (turn != _lastTurn)
            {
                int passed = turn > _lastTurn ? turn - _lastTurn : 1;
                _lastTurn = turn;
                OnTurnsPassed(passed, creatures);
            }

            // The round counter can tick while monsters are still taking (skipped) turns. Let
            // that round finish frozen and resume only once control is back with the player.
            if (_resumePending && IsPlayersTurn(state, creatures))
            {
                Resume();
            }

            ModConfig config = Plugin.Config;
            if (config.TimeStopEnabled && config.TimeStopKey != KeyCode.None && Input.GetKeyDown(config.TimeStopKey))
            {
                TryActivate(state, creatures);
            }
        }

        private static bool IsPlayersTurn(State state, Creatures creatures)
        {
            TurnController turnController = state.Get<TurnController>();
            TurnMetadata turnMetadata = state.Get<TurnMetadata>();
            return turnController != null && turnMetadata != null
                && TurnSystem.CanProcessPlayerTurn(turnController, turnMetadata, creatures);
        }

        private static void TryActivate(State state, Creatures creatures)
        {
            Player player = creatures.Player;
            if (!player.CreatureData.Health.Alive)
            {
                return;
            }

            // Inventory, map, dialogs, console... only react on the plain raid HUD.
            if (UI.IsAnyShowing(typeof(DungeonHudScreen)))
            {
                return;
            }

            StandFx fx = StandFx.Ensure();

            if (Active)
            {
                fx.Toast("Time is already stopped.");
                return;
            }

            if (_cooldownLeft > 0)
            {
                fx.Toast("The World is recharging: " + _cooldownLeft + " turn" + (_cooldownLeft == 1 ? "" : "s") + ".");
                StandSounds.PlayDenied();
                return;
            }

            if (!IsPlayersTurn(state, creatures))
            {
                // Mid-animation or enemies are still acting.
                fx.Toast("Wait for your turn.");
                return;
            }

            _turnsLeft = Plugin.Config.TimeStopTurns;
            _resumePending = false;
            Frozen.Clear();
            int frozen = FreezeEnemies(creatures);

            fx.OnTimeStop(player);
            StandSounds.PlayTimeStop();
            CombatLogText.Add("<color=#c9a0ff>Star Platinum: The World!</color> Time has stopped for " +
                "<color=#ffd84a>" + _turnsLeft + " turn" + (_turnsLeft == 1 ? "" : "s") + "</color>.");
            Log.Info("Time stopped for " + _turnsLeft + " turn(s); " + frozen + " enemies frozen.");
        }

        private static void OnTurnsPassed(int passed, Creatures creatures)
        {
            if (_turnsLeft > 0)
            {
                _turnsLeft = Math.Max(0, _turnsLeft - passed);
                if (_turnsLeft == 0)
                {
                    _resumePending = true;
                    return;
                }

                // Top up every frozen creature's stun for the coming round and catch reinforcements.
                FreezeEnemies(creatures);

                if (StandFx.Instance != null)
                {
                    StandFx.Instance.OnTimeStopTick();
                }

                StandSounds.PlayTick(_turnsLeft);
                return;
            }

            if (!_resumePending && _cooldownLeft > 0)
            {
                _cooldownLeft = Math.Max(0, _cooldownLeft - passed);
                if (_cooldownLeft == 0)
                {
                    StandFx.Ensure().Toast("Star Platinum: The World is ready.");
                    StandSounds.PlayReady();
                }
            }
        }

        private static void Resume()
        {
            foreach (Creature creature in Frozen)
            {
                try
                {
                    if (creature != null && creature.CreatureData.Health.Alive)
                    {
                        creature.CreatureData.EffectsController.RemoveAllEffects<StunEffect>();
                    }
                }
                catch (Exception e)
                {
                    Log.ErrorOnce("Unfreeze", e);
                }
            }

            Frozen.Clear();
            _turnsLeft = 0;
            _resumePending = false;
            _cooldownLeft = Plugin.Config.TimeStopCooldownTurns;

            if (StandFx.Instance != null)
            {
                StandFx.Instance.OnTimeResume();
            }

            StandSounds.PlayResume();
            CombatLogText.Add("<color=#c9a0ff>Star Platinum:</color> Time resumes moving.");
            Log.Info("Time resumed; The World recharges in " + _cooldownLeft + " turn(s).");
        }

        /// <summary>
        /// Makes sure every hostile creature has a stun covering its next round of action points
        /// (adding newcomers to the frozen list). Returns how many were newly frozen.
        /// </summary>
        private static int FreezeEnemies(Creatures creatures)
        {
            Player player = creatures.Player;
            int newlyFrozen = 0;

            foreach (Creature creature in creatures.Monsters)
            {
                if (!IsEnemy(creature, player))
                {
                    continue;
                }

                try
                {
                    if (!Frozen.Contains(creature))
                    {
                        Frozen.Add(creature);
                        newlyFrozen++;
                    }

                    // One spare action point in case something grants an extra action mid-round.
                    int cover = (creature is Monster monster ? Math.Max(1, monster.GetActualActionPoints()) : 1) + 1;
                    EffectsController effects = creature.CreatureData.EffectsController;
                    StunEffect stun = effects.First<StunEffect>();
                    if (stun != null)
                    {
                        // StunEffect(n) starts at Duration n + 1; match that, never shorten an existing stun.
                        stun.Duration = Math.Max(stun.Duration, cover + 1);
                    }
                    else
                    {
                        effects.Add(new StunEffect(cover, log: false), merge: false);
                    }
                }
                catch (Exception e)
                {
                    Log.ErrorOnce("Freeze", e);
                }
            }

            return newlyFrozen;
        }

        private static bool IsEnemy(Creature creature, Player player)
        {
            return creature != null
                && !ReferenceEquals(creature, player)
                && creature.CreatureData != null
                && creature.CreatureData.Health.Alive
                && !creature.IsAlly(player);
        }
    }
}

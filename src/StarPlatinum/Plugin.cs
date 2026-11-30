using System;
using HarmonyLib;
using MGSC;
using StarPlatinum.Features;
using StarPlatinum.Fx;
using UnityEngine;

namespace StarPlatinum
{
    /// <summary>
    /// Entry points. Quasimorph's loader reflects over public static methods tagged with
    /// [Hook] and calls them with an IModContext.
    ///
    /// UserModSystem.GrabMethods can register the same hook method twice, so every entry
    /// point here is safe to call more than once (and the per-frame hook de-duplicates by frame).
    /// </summary>
    public static class Plugin
    {
        public const string ModId = "StarPlatinum";
        public const string HarmonyId = "jojo.starplatinum";

        internal static ModConfig Config { get; private set; } = new ModConfig();

        /// <summary>The mod's own folder (Workshop or LocalUserPresets), used for custom sounds.</summary>
        internal static string ContentPath { get; private set; }

        private static bool _initialized;
        private static int _lastUpdateFrame = -1;

        [Hook(ModHookType.AfterConfigsLoaded)]
        public static void AfterConfigsLoaded(IModContext context)
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;

            try
            {
                ContentPath = context?.ModContentPath;
                Config = ModConfig.Load();

                // Each feature patches independently, so a game update that renames one target
                // disables only that feature (with a log line) instead of the whole mod.
                var harmony = new Harmony(HarmonyId);
                bool barrage = OraBarrage.TryPatch(harmony);
                bool reach = StandReach.TryPatch(harmony);
                bool combatLog = CombatLogText.TryPatch(harmony);

                StandSounds.Init(ContentPath);
                TimeStop.WarnIfKeyConflicts();

                Log.Info("Stand awakened. " +
                    "ORA barrage: " + (barrage ? "on" : "off") + ", " +
                    "melee reach: " + (reach ? Config.StandReach + " tiles" : "1 tile (vanilla)") + ", " +
                    "The World: " + (Config.TimeStopEnabled ? "key " + Config.TimeStopKey : "off") + ", " +
                    "combat log text: " + (combatLog ? "on" : "off") + ". " +
                    "Config: " + ModConfig.ConfigPath);
            }
            catch (Exception e)
            {
                Log.Error("Failed to initialise", e);
            }
        }

        [Hook(ModHookType.DungeonStarted)]
        public static void DungeonStarted(IModContext context)
        {
            Guard(nameof(DungeonStarted), () => TimeStop.OnDungeonEntered(context.State));
        }

        [Hook(ModHookType.AfterDungeonLoaded)]
        public static void AfterDungeonLoaded(IModContext context)
        {
            Guard(nameof(AfterDungeonLoaded), () => TimeStop.OnDungeonEntered(context.State));
        }

        [Hook(ModHookType.DungeonFinished)]
        public static void DungeonFinished(IModContext context)
        {
            Guard(nameof(DungeonFinished), TimeStop.OnDungeonLeft);
        }

        [Hook(ModHookType.SpaceStarted)]
        public static void SpaceStarted(IModContext context)
        {
            Guard(nameof(SpaceStarted), TimeStop.OnRaidOver);
        }

        [Hook(ModHookType.MainMenuStarted)]
        public static void MainMenuStarted(IModContext context)
        {
            Guard(nameof(MainMenuStarted), TimeStop.OnRaidOver);
        }

        [Hook(ModHookType.DungeonUpdateAfterGameLoop)]
        public static void DungeonUpdateAfterGameLoop(IModContext context)
        {
            // The hook can be registered twice; only run once per frame so a key press
            // is never handled twice.
            if (Time.frameCount == _lastUpdateFrame)
            {
                return;
            }

            _lastUpdateFrame = Time.frameCount;

            try
            {
                TimeStop.Update(context.State);
            }
            catch (Exception e)
            {
                Log.ErrorOnce("DungeonUpdate", e);
            }
        }

        private static void Guard(string what, Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                Log.Error(what + " failed", e);
            }
        }
    }
}

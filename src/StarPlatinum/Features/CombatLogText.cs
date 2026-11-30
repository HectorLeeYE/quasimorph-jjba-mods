using System;
using System.Reflection;
using HarmonyLib;
using MGSC;

namespace StarPlatinum.Features
{
    /// <summary>
    /// Adds free-text lines to the raid's combat log.
    ///
    /// Lines go in through CombatLogSystem.AddMessageEntry. MessageLogEntry.GetFormattedOutput
    /// returns Localization.Get(MessageTag).WrapInColor(Color), so a prefix patch returns our text
    /// verbatim for tags carrying the marker below (the same technique QM_MoreCombatInfo uses with
    /// its own marker, so the two don't collide).
    /// </summary>
    internal static class CombatLogText
    {
        private const string Marker = "[[SP]]";

        private static bool _patched;
        private static State _state;

        internal static bool TryPatch(Harmony harmony)
        {
            if (!Plugin.Config.CombatLogMessages)
            {
                return false;
            }

            try
            {
                MethodInfo target = null;
                foreach (MethodInfo method in AccessTools.GetDeclaredMethods(typeof(MessageLogEntry)))
                {
                    if (method.Name == "GetFormattedOutput" && method.ReturnType == typeof(string))
                    {
                        target = method;
                        break;
                    }
                }

                if (target == null)
                {
                    Log.Warn("Combat log text disabled: MGSC.MessageLogEntry.GetFormattedOutput was not found.");
                    return false;
                }

                harmony.Patch(target, prefix: new HarmonyMethod(typeof(CombatLogText), nameof(Prefix)));
                _patched = true;
                return true;
            }
            catch (Exception e)
            {
                Log.Error("Combat log text disabled: patching failed", e);
                return false;
            }
        }

        internal static void Bind(State state)
        {
            _state = state;
        }

        /// <summary>Adds a line (Unity rich text is allowed). Silently does nothing outside a raid.</summary>
        internal static void Add(string richText)
        {
            if (!_patched || _state == null || !Plugin.Config.CombatLogMessages)
            {
                return;
            }

            try
            {
                RaidMetadata raid = _state.Get<RaidMetadata>();
                CombatLog combatLog = _state.Get<CombatLog>();
                if (raid == null || combatLog == null)
                {
                    return;
                }

                CombatLogSystem.AddMessageEntry(raid, combatLog, Marker + richText, Colors.Yellow);
            }
            catch (Exception e)
            {
                Log.ErrorOnce("Combat log", e);
            }
        }

        public static bool Prefix(MessageLogEntry __instance, ref string __result)
        {
            string tag = __instance?.MessageTag;
            if (tag == null || !tag.StartsWith(Marker, StringComparison.Ordinal))
            {
                return true;
            }

            __result = tag.Substring(Marker.Length);
            return false;
        }
    }
}

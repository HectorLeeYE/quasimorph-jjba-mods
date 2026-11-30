using System;
using System.Collections.Generic;
using UnityEngine;

namespace StarPlatinum
{
    /// <summary>
    /// Unity logger with the mod's prefix, so lines are easy to find in Player.log
    /// (%USERPROFILE%\AppData\LocalLow\Magnum Scriptum Ltd\Quasimorph\Player.log).
    /// </summary>
    internal static class Log
    {
        private const string Prefix = "[" + Plugin.ModId + "] ";

        private static readonly HashSet<string> Reported = new HashSet<string>();

        internal static void Info(string message)
        {
            Debug.Log(Prefix + message);
        }

        internal static void Warn(string message)
        {
            Debug.LogWarning(Prefix + message);
        }

        internal static void Error(string message, Exception e = null)
        {
            Debug.LogError(Prefix + message + (e == null ? string.Empty : "\n" + e));
        }

        /// <summary>
        /// For code that runs every frame: report each distinct failure once instead of
        /// flooding the log.
        /// </summary>
        internal static void ErrorOnce(string where, Exception e)
        {
            if (Reported.Add(where + "|" + e.GetType().FullName + "|" + e.Message))
            {
                Error(where + " failed (further identical errors are suppressed)", e);
            }
        }
    }
}

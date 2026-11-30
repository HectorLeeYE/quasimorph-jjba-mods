using System;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using UnityEngine;

namespace StarPlatinum
{
    /// <summary>
    /// User settings, stored at
    /// %USERPROFILE%\AppData\LocalLow\Magnum Scriptum Ltd\Quasimorph_ModConfigs\StarPlatinum\config.json
    /// The file is created with defaults on first run; restart the game after editing it.
    /// </summary>
    public sealed class ModConfig
    {
        // ---------------- Star Platinum: The World (time stop) ----------------

        public bool TimeStopEnabled { get; set; } = true;

        /// <summary>
        /// Unity KeyCode name, e.g. "W", "B", "F5". "None" disables the hotkey. W is unbound in the
        /// game's default layout (T = Objectives, Z = slow walk); a clash is reported in Player.log.
        /// </summary>
        [JsonConverter(typeof(StringEnumConverter))]
        public KeyCode TimeStopKey { get; set; } = KeyCode.P;

        /// <summary>How many of your turns enemies stay frozen.</summary>
        public int TimeStopTurns { get; set; } = 4;

        /// <summary>Turns after time resumes before The World can be used again.</summary>
        public int TimeStopCooldownTurns { get; set; } = 60;

        // ---------------- ORA ORA barrage ----------------

        public bool BarrageEnabled { get; set; } = true;

        /// <summary>When true, only bare-handed attacks trigger the barrage.</summary>
        public bool BarrageUnarmedOnly { get; set; } = false;

        /// <summary>Extra hits after a successful bare-handed melee hit.</summary>
        public int BarrageExtraHitsUnarmed { get; set; } = 5;

        /// <summary>Extra hits after a successful melee hit with a weapon.</summary>
        public int BarrageExtraHitsWithWeapon { get; set; } = 2;

        /// <summary>Added to the extra hits while time is stopped.</summary>
        public int BarrageBonusHitsDuringTimeStop { get; set; } = 2;

        /// <summary>Each extra hit deals this percent of the triggering hit's raw damage (armor still applies).</summary>
        public float BarrageDamagePercent { get; set; } = 35f;

        /// <summary>Chance (0-100) that a successful melee hit triggers the barrage.</summary>
        public float BarrageChancePercent { get; set; } = 100f;

        // ---------------- Stand reach ----------------
        public int StandReach { get; set; } = 2;

        /// <summary>When true, the extra reach only applies bare-handed.</summary>
        public bool StandReachUnarmedOnly { get; set; } = false;

        // ---------------- Presentation ----------------

        /// <summary>Purple time-stop tint, expanding sphere, shouts and ORA pop-ups.</summary>
        public bool ScreenEffects { get; set; } = true;

        /// <summary>Small "THE WORLD: READY / recharging" line while in a raid.</summary>
        public bool ShowStandHud { get; set; } = true;

        /// <summary>Adds Star Platinum lines to the combat log.</summary>
        public bool CombatLogMessages { get; set; } = true;

        public bool Sounds { get; set; } = true;

        /// <summary>0-1.</summary>
        public float SoundVolume { get; set; } = 0.7f;

        /// <summary>0-1. Volume of your own clips from the sounds folder (applied on top of SoundVolume).</summary>
        public float CustomSoundVolume { get; set; } = 1f;

        /// <summary>0-0.9. Opacity of the purple screen tint while time is stopped.</summary>
        public float TimeStopTintStrength { get; set; } = 0.25f;

        /// <summary>HUD line position as a fraction of the screen (0,0 = top-left).</summary>
        public float HudX { get; set; } = 0.5f;

        public float HudY { get; set; } = 0.12f;

        public string TimeStopShout { get; set; } = "STAR PLATINUM: THE WORLD!";

        public string TimeStopSubtitle { get; set; } = "Time has stopped.";

        public string TimeResumeText { get; set; } = "Time resumes moving.";

        public string OraText { get; set; } = "ORA";

        public string FinalOraText { get; set; } = "ORAAA!";

        [JsonIgnore]
        internal static string ConfigPath
        {
            get
            {
                string modConfigs = Path.Combine(Application.persistentDataPath, "..", "Quasimorph_ModConfigs", Plugin.ModId);
                return Path.GetFullPath(Path.Combine(modConfigs, "config.json"));
            }
        }

        private static JsonSerializerSettings Settings => new JsonSerializerSettings
        {
            Formatting = Formatting.Indented,
            ObjectCreationHandling = ObjectCreationHandling.Replace,
        };

        internal static ModConfig Load()
        {
            string path = ConfigPath;
            ModConfig config;

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));

                if (!File.Exists(path))
                {
                    config = new ModConfig();
                    File.WriteAllText(path, JsonConvert.SerializeObject(config, Settings));
                    Log.Info("Created default config at " + path);
                    return config;
                }

                string json = File.ReadAllText(path);
                config = JsonConvert.DeserializeObject<ModConfig>(json, Settings) ?? new ModConfig();

                // Re-write so settings added in newer versions appear in the user's file.
                string upgraded = JsonConvert.SerializeObject(config, Settings);
                if (upgraded != json)
                {
                    File.WriteAllText(path, upgraded);
                }
            }
            catch (Exception e)
            {
                // Don't overwrite: the user may just have a typo in the file.
                Log.Error("Could not read " + path + "; using defaults for this session", e);
                config = new ModConfig();
            }

            config.Clamp();
            return config;
        }

        private void Clamp()
        {
            TimeStopTurns = Mathf.Clamp(TimeStopTurns, 1, 20);
            TimeStopCooldownTurns = Mathf.Clamp(TimeStopCooldownTurns, 0, 9999);
            BarrageExtraHitsUnarmed = Mathf.Clamp(BarrageExtraHitsUnarmed, 0, 20);
            BarrageExtraHitsWithWeapon = Mathf.Clamp(BarrageExtraHitsWithWeapon, 0, 20);
            BarrageBonusHitsDuringTimeStop = Mathf.Clamp(BarrageBonusHitsDuringTimeStop, 0, 20);
            BarrageDamagePercent = Mathf.Clamp(BarrageDamagePercent, 0f, 500f);
            BarrageChancePercent = Mathf.Clamp(BarrageChancePercent, 0f, 100f);
            StandReach = Mathf.Clamp(StandReach, 1, 3);
            SoundVolume = Mathf.Clamp01(SoundVolume);
            CustomSoundVolume = Mathf.Clamp01(CustomSoundVolume);
            TimeStopTintStrength = Mathf.Clamp(TimeStopTintStrength, 0f, 0.9f);
            HudX = Mathf.Clamp01(HudX);
            HudY = Mathf.Clamp01(HudY);
            TimeStopShout = TimeStopShout ?? string.Empty;
            TimeStopSubtitle = TimeStopSubtitle ?? string.Empty;
            TimeResumeText = TimeResumeText ?? string.Empty;
            OraText = string.IsNullOrEmpty(OraText) ? "ORA" : OraText;
            FinalOraText = string.IsNullOrEmpty(FinalOraText) ? OraText : FinalOraText;
        }
    }
}

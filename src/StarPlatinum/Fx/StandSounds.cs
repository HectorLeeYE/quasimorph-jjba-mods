using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace StarPlatinum.Fx
{
    /// <summary>
    /// The mod's sounds. Each one is synthesised by <see cref="SoundSynth"/> unless you supply your
    /// own clip (.wav, .ogg or .mp3) with the same name in either sounds folder:
    ///   1. %USERPROFILE%\AppData\LocalLow\Magnum Scriptum Ltd\Quasimorph_ModConfigs\StarPlatinum\sounds\
    ///      (no rebuild needed; checked first)
    ///   2. the mod's own folder: &lt;mod&gt;\sounds\
    /// Names: timestop, timeresume, tick, ready, denied, barrage (replaces the punch flurry),
    /// ora (a voice line played over each barrage, restarted rather than stacked).
    /// (Not called SoundBank: the game already has an MGSC.SoundBank.)
    /// </summary>
    internal static class StandSounds
    {
        private const string SoundsFolder = "sounds";

        private static readonly string[] Names = { "timestop", "timeresume", "tick", "ready", "denied", "barrage", "ora" };
        private static readonly string[] Extensions = { ".wav", ".ogg", ".mp3" };

        private static readonly Dictionary<int, AudioClip> Barrages = new Dictionary<int, AudioClip>();
        private static readonly Dictionary<string, AudioClip> Custom = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);

        private static bool _initialized;
        private static float[] _punch;
        private static AudioClip _timeStop;
        private static AudioClip _resume;
        private static AudioClip _tick;
        private static AudioClip _tock;
        private static AudioClip _ready;
        private static AudioClip _denied;

        /// <summary>The no-rebuild sounds folder next to config.json.</summary>
        internal static string UserSoundsFolder => Path.Combine(Path.GetDirectoryName(ModConfig.ConfigPath), SoundsFolder);

        internal static void Init(string contentPath)
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;

            try
            {
                _punch = SoundSynth.Punch();
                _timeStop = Clip("sp_timestop", SoundSynth.TimeStop());
                _resume = Clip("sp_timeresume", SoundSynth.TimeResume());
                _tick = Clip("sp_tick", SoundSynth.Tick(2900));
                _tock = Clip("sp_tock", SoundSynth.Tick(2100));
                _ready = Clip("sp_ready", SoundSynth.Ready());
                _denied = Clip("sp_denied", SoundSynth.Denied());
            }
            catch (Exception e)
            {
                Log.Error("Sound setup failed; continuing without built-in sounds", e);
            }

            try
            {
                WriteFolderReadme();
                // .ogg/.mp3 decode asynchronously through Unity, so load on the effects object.
                StandFx.Ensure().StartCoroutine(LoadCustomSounds(contentPath));
            }
            catch (Exception e)
            {
                Log.Error("Could not start loading custom sounds", e);
            }
        }

        internal static void PlayTimeStop() => Play("timestop", _timeStop, 1f);

        internal static void PlayResume() => Play("timeresume", _resume, 0.9f);

        internal static void PlayTick(int turnsLeft)
        {
            AudioClip custom = CustomClip("tick");
            Play(null, custom != null ? custom : (turnsLeft % 2 == 0 ? _tick : _tock), 0.55f);
        }

        internal static void PlayReady() => Play("ready", _ready, 0.6f);

        internal static void PlayDenied() => Play("denied", _denied, 0.6f);

        internal static void PlayBarrage(int hits)
        {
            AudioClip voice = CustomClip("ora");
            if (voice != null && Plugin.Config.Sounds)
            {
                AudioSource source = StandFx.Ensure().Voice;
                if (source != null)
                {
                    // One voice line at a time: restart it instead of stacking copies.
                    source.Stop();
                    source.clip = voice;
                    source.volume = Mathf.Clamp01(Plugin.Config.SoundVolume * Plugin.Config.CustomSoundVolume);
                    source.Play();
                }
            }

            Play("barrage", BarrageClip(hits), 0.9f);
        }

        private static AudioClip CustomClip(string name)
        {
            return Custom.TryGetValue(name, out AudioClip clip) && clip != null ? clip : null;
        }

        private static void Play(string customName, AudioClip builtIn, float scale)
        {
            if (!Plugin.Config.Sounds)
            {
                return;
            }

            AudioClip custom = customName == null ? null : CustomClip(customName);
            AudioClip clip = custom != null ? custom : builtIn;
            if (clip == null)
            {
                return;
            }

            float volume = Plugin.Config.SoundVolume * (custom != null ? Plugin.Config.CustomSoundVolume : scale);
            AudioSource source = StandFx.Ensure().Audio;
            if (source != null)
            {
                source.PlayOneShot(clip, Mathf.Clamp01(volume));
            }
        }

        private static AudioClip BarrageClip(int hits)
        {
            if (_punch == null)
            {
                return null;
            }

            hits = Mathf.Clamp(hits, 1, 16);
            if (!Barrages.TryGetValue(hits, out AudioClip clip) || clip == null)
            {
                clip = Clip("sp_barrage_" + hits, SoundSynth.Barrage(_punch, hits));
                Barrages[hits] = clip;
            }

            return clip;
        }

        private static AudioClip Clip(string name, float[] samples)
        {
            AudioClip clip = AudioClip.Create(name, samples.Length, 1, SoundSynth.SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        // ------------------------------------------------------------------ custom clips

        private static IEnumerator LoadCustomSounds(string contentPath)
        {
            foreach (string name in Names)
            {
                string path = FindCustomFile(name, contentPath);
                if (path == null)
                {
                    continue;
                }

                AudioClip clip = null;
                string extension = Path.GetExtension(path).ToLowerInvariant();

                if (extension == ".wav")
                {
                    clip = LoadWav(path, name);
                }
                else
                {
                    AudioType type = extension == ".mp3" ? AudioType.MPEG : AudioType.OGGVORBIS;
                    UnityWebRequest request = UnityWebRequestMultimedia.GetAudioClip(new Uri(path).AbsoluteUri, type);
                    try
                    {
                        if (request.downloadHandler is DownloadHandlerAudioClip handler)
                        {
                            handler.streamAudio = false;
                        }

                        yield return request.SendWebRequest();

                        if (request.result == UnityWebRequest.Result.Success)
                        {
                            clip = DownloadHandlerAudioClip.GetContent(request);
                        }
                        else
                        {
                            Log.Warn("Could not load " + path + ": " + request.error);
                        }
                    }
                    finally
                    {
                        request.Dispose();
                    }
                }

                if (clip != null && clip.length > 0f)
                {
                    clip.name = "sp_custom_" + name;
                    Custom[name] = clip;
                    Log.Info("Using custom sound '" + name + "': " + path + " (" + clip.length.ToString("0.0") + "s)");
                }
            }
        }

        private static string FindCustomFile(string name, string contentPath)
        {
            var folders = new List<string> { UserSoundsFolder };
            if (!string.IsNullOrEmpty(contentPath))
            {
                folders.Add(Path.Combine(contentPath, SoundsFolder));
            }

            foreach (string folder in folders)
            {
                foreach (string extension in Extensions)
                {
                    string path = Path.Combine(folder, name + extension);
                    if (File.Exists(path))
                    {
                        return path;
                    }
                }
            }

            return null;
        }

        private static AudioClip LoadWav(string path, string name)
        {
            try
            {
                if (!WavReader.TryRead(File.ReadAllBytes(path), out WavData wav, out string error))
                {
                    Log.Warn("Ignoring " + path + ": " + error);
                    return null;
                }

                AudioClip clip = AudioClip.Create("sp_custom_" + name, wav.Frames, wav.Channels, wav.SampleRate, false);
                clip.SetData(wav.Samples, 0);
                return clip;
            }
            catch (Exception e)
            {
                Log.Error("Could not load " + path, e);
                return null;
            }
        }

        private static void WriteFolderReadme()
        {
            string folder = UserSoundsFolder;
            Directory.CreateDirectory(folder);
            string readme = Path.Combine(folder, "README.txt");
            if (File.Exists(readme))
            {
                return;
            }

            File.WriteAllText(readme,
                "Star Platinum - custom sounds\r\n" +
                "=============================\r\n\r\n" +
                "Put your own clips in this folder to replace the mod's built-in sounds.\r\n" +
                "Formats: .wav, .ogg or .mp3. Restart the game after adding or changing files.\r\n\r\n" +
                "  timestop    plays when time stops (e.g. the Stand's shout + the time-stop effect)\r\n" +
                "  timeresume  plays when time starts moving again\r\n" +
                "  barrage     replaces the punch-flurry sound of the ORA barrage\r\n" +
                "  ora         a voice line played over each barrage (restarted, never stacked)\r\n" +
                "  tick        each round that passes while time is stopped\r\n" +
                "  ready       The World has recharged\r\n" +
                "  denied      the key was pressed while The World is recharging\r\n\r\n" +
                "Example: timestop.mp3, ora.ogg\r\n" +
                "CustomSoundVolume in config.json sets their volume.\r\n" +
                "Only use clips you have the right to use, and don't upload copyrighted clips to the Workshop.\r\n");
        }
    }
}

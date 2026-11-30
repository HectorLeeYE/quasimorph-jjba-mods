using System;
using System.Collections.Generic;
using MGSC;
using StarPlatinum.Features;
using UnityEngine;

namespace StarPlatinum.Fx
{
    /// <summary>
    /// Screen-space presentation drawn with Unity's immediate-mode GUI, on top of the game's UI:
    /// the time-stop flash, expanding sphere, purple tint, shouts, countdown, the ORA pop-ups
    /// and a small ability HUD line. Lives on its own DontDestroyOnLoad object and also hosts
    /// the AudioSource used by SoundBank.
    /// </summary>
    internal sealed class StandFx : MonoBehaviour
    {
        private struct Popup
        {
            public string Text;
            public Transform Anchor;
            public Vector2 Fallback;
            public Vector2 Offset;
            public float Start;
            public float Life;
            public float Angle;
            public int Size;
            public Color Color;
        }

        private const int MaxPopups = 80;

        private static readonly Color Gold = new Color(1f, 0.85f, 0.29f);
        private static readonly Color PaleGold = new Color(1f, 0.95f, 0.75f);
        private static readonly Color Lilac = new Color(0.79f, 0.63f, 1f);
        private static readonly Color DeepPurple = new Color(0.13f, 0.02f, 0.25f, 0.95f);
        private static readonly Color Tint = new Color(0.33f, 0.16f, 0.62f);
        private static readonly Color Cyan = new Color(0.65f, 0.95f, 1f);

        internal static StandFx Instance { get; private set; }

        private readonly List<Popup> _popups = new List<Popup>();

        private AudioSource _audio;
        private AudioSource _voice;
        private Texture2D _ring;
        private Texture2D _vignette;
        private GUIStyle _shoutStyle;
        private GUIStyle _textStyle;
        private GUIStyle _hudStyle;
        private GUIStyle _oraStyle;
        private int _stylesForHeight;

        private float _stopStart = -100f;
        private float _resumeStart = -100f;
        private float _tickStart = -100f;
        private float _toastStart = -100f;
        private Vector2 _stopOrigin;
        private string _toast;

        internal AudioSource Audio => _audio;

        /// <summary>Separate source for a custom voice line, so it can be restarted without cutting other sounds.</summary>
        internal AudioSource Voice => _voice;

        internal static StandFx Ensure()
        {
            if (Instance != null)
            {
                return Instance;
            }

            var go = new GameObject("StarPlatinum.StandFx");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<StandFx>();
            return Instance;
        }

        private void Awake()
        {
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.loop = false;
            _audio.spatialBlend = 0f;

            _voice = gameObject.AddComponent<AudioSource>();
            _voice.playOnAwake = false;
            _voice.loop = false;
            _voice.spatialBlend = 0f;

            _ring = FxTextures.Ring(256);
            _vignette = FxTextures.Vignette(256);
        }

        // ------------------------------------------------------------------ events

        internal void OnTimeStop(Creature origin)
        {
            _stopStart = Time.unscaledTime;
            _resumeStart = -100f;
            _stopOrigin = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

            Transform anchor = FindAnchor(origin);
            if (anchor != null && TryProject(anchor.position, out Vector2 screen))
            {
                _stopOrigin = screen;
            }
        }

        internal void OnTimeStopTick()
        {
            _tickStart = Time.unscaledTime;
        }

        internal void OnTimeResume()
        {
            _resumeStart = Time.unscaledTime;
        }

        internal void ResetTimeStopVisuals()
        {
            _stopStart = -100f;
            _resumeStart = -100f;
            _tickStart = -100f;
            _popups.Clear();
        }

        internal void Toast(string message)
        {
            _toast = message;
            _toastStart = Time.unscaledTime;
        }

        /// <summary>Spawns a burst of ORA pop-ups around the target, one per hit.</summary>
        internal void Ora(Creature target, int hits)
        {
            if (!Plugin.Config.ScreenEffects)
            {
                return;
            }

            int count = Mathf.Clamp(hits, 1, 14);
            float h = Screen.height;
            float now = Time.unscaledTime;
            float spread = h * 0.09f;

            Transform anchor = FindAnchor(target);
            Vector2 fallback = new Vector2(Screen.width * 0.5f, h * 0.45f);
            if (anchor != null && TryProject(anchor.position, out Vector2 screen))
            {
                fallback = screen;
            }

            for (int i = 0; i < count; i++)
            {
                bool last = i == count - 1;
                bool finale = last && count > 1;

                _popups.Add(new Popup
                {
                    Text = finale ? Plugin.Config.FinalOraText : Plugin.Config.OraText,
                    Anchor = anchor,
                    Fallback = fallback,
                    Offset = finale ? new Vector2(0f, -spread * 0.7f) : UnityEngine.Random.insideUnitCircle * spread,
                    Start = now + i * 0.055f,
                    Life = finale ? 1.15f : 0.7f,
                    Angle = UnityEngine.Random.Range(-24f, 24f),
                    Size = Mathf.RoundToInt(h * (finale ? 0.072f : (i % 3 == 0 ? 0.05f : 0.04f))),
                    Color = finale ? Gold : (i % 2 == 0 ? Color.white : PaleGold),
                });
            }

            if (_popups.Count > MaxPopups)
            {
                _popups.RemoveRange(0, _popups.Count - MaxPopups);
            }
        }

        // ------------------------------------------------------------------ drawing

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }

            try
            {
                EnsureStyles();

                int oldDepth = GUI.depth;
                Color oldColor = GUI.color;
                GUI.depth = -1000;

                float now = Time.unscaledTime;
                ModConfig config = Plugin.Config;

                if (config.ScreenEffects)
                {
                    DrawTimeStop(now, config);
                    DrawPopups(now);
                }

                if (TimeStop.InDungeon)
                {
                    DrawHud(now, config);
                }

                DrawToast(now);

                GUI.color = oldColor;
                GUI.depth = oldDepth;
            }
            catch (Exception e)
            {
                Log.ErrorOnce("OnGUI", e);
            }
        }

        private void DrawTimeStop(float now, ModConfig config)
        {
            float w = Screen.width;
            float h = Screen.height;
            var full = new Rect(0f, 0f, w, h);
            float diagonal = Mathf.Sqrt(w * w + h * h);
            float sinceStop = now - _stopStart;
            float sinceResume = now - _resumeStart;

            // Tint + vignette: fade in on stop, fade out on resume.
            float overlay = 0f;
            if (TimeStop.Active)
            {
                overlay = Mathf.Clamp01(sinceStop / 0.35f);
            }
            else if (sinceResume < 0.6f)
            {
                overlay = 1f - sinceResume / 0.6f;
            }

            if (overlay > 0f)
            {
                float strength = config.TimeStopTintStrength;
                GUI.color = new Color(Tint.r, Tint.g, Tint.b, strength * overlay);
                GUI.DrawTexture(full, Texture2D.whiteTexture);
                GUI.color = new Color(0.04f, 0f, 0.1f, Mathf.Clamp01(strength * 2.4f) * overlay);
                GUI.DrawTexture(full, _vignette);
            }

            // Activation: white flash, then a sphere of stopped time racing outwards.
            if (sinceStop < 0.16f)
            {
                GUI.color = new Color(1f, 1f, 1f, 0.85f * (1f - sinceStop / 0.16f));
                GUI.DrawTexture(full, Texture2D.whiteTexture);
            }

            if (sinceStop < 0.95f)
            {
                float k = sinceStop / 0.95f;
                float eased = 1f - (1f - k) * (1f - k) * (1f - k);
                float radius = eased * diagonal * 1.1f;
                DrawRing(_stopOrigin, radius, new Color(Cyan.r, Cyan.g, Cyan.b, 0.8f * (1f - k)));
                DrawRing(_stopOrigin, radius * 0.8f, new Color(Gold.r, Gold.g, Gold.b, 0.5f * (1f - k)));
            }

            // Resume: the sphere collapses back.
            if (sinceResume < 0.55f)
            {
                float k = sinceResume / 0.55f;
                float radius = (1f - k * k) * diagonal * 0.75f;
                DrawRing(new Vector2(w * 0.5f, h * 0.5f), radius, new Color(Cyan.r, Cyan.g, Cyan.b, 0.6f * (1f - k)));
            }

            // Shout.
            float shoutT = sinceStop - 0.12f;
            if (shoutT >= 0f && shoutT < 2.7f)
            {
                float alpha = Mathf.Clamp01(shoutT / 0.12f) * Mathf.Clamp01((2.7f - shoutT) / 0.5f);
                float shake = (1f - Mathf.Clamp01(shoutT / 0.6f)) * h * 0.008f;
                var offset = new Vector2(UnityEngine.Random.Range(-shake, shake), UnityEngine.Random.Range(-shake, shake));
                Outlined(new Rect(offset.x, h * 0.28f + offset.y, w, h * 0.11f), config.TimeStopShout, _shoutStyle, Gold, DeepPurple, alpha, 3);
                Outlined(new Rect(0f, h * 0.39f, w, h * 0.05f), config.TimeStopSubtitle, _textStyle, Lilac, DeepPurple, alpha, 2);
            }

            if (sinceResume >= 0f && sinceResume < 1.8f)
            {
                float alpha = Mathf.Clamp01(sinceResume / 0.15f) * Mathf.Clamp01((1.8f - sinceResume) / 0.5f);
                Outlined(new Rect(0f, h * 0.33f, w, h * 0.06f), config.TimeResumeText, _textStyle, Color.white, DeepPurple, alpha, 2);
            }

            // Countdown while stopped, with a pulse on every tick.
            if (TimeStop.Active)
            {
                float pulse = 1f - Mathf.Clamp01((now - _tickStart) / 0.35f);
                var center = new Vector2(w * config.HudX, h * config.HudY);
                Matrix4x4 matrix = GUI.matrix;
                GUIUtility.ScaleAroundPivot(Vector2.one * (1f + 0.25f * pulse), center);
                int left = TimeStop.TurnsLeft;
                string text = left > 0 ? "TIME STOP  " + left + " turn" + (left == 1 ? "" : "s") : "TIME STOP";
                Outlined(new Rect(center.x - 400f, center.y - _textStyle.fontSize, 800f, _textStyle.fontSize * 2f), text, _textStyle, Gold, DeepPurple, 1f, 2);
                GUI.matrix = matrix;
            }
        }

        private void DrawPopups(float now)
        {
            float h = Screen.height;

            for (int i = _popups.Count - 1; i >= 0; i--)
            {
                Popup p = _popups[i];
                float t = now - p.Start;
                if (t > p.Life)
                {
                    _popups.RemoveAt(i);
                    continue;
                }

                if (t < 0f)
                {
                    continue;
                }

                Vector2 basePos = p.Fallback;
                if (p.Anchor != null && TryProject(p.Anchor.position, out Vector2 screen))
                {
                    basePos = screen;
                }

                Vector2 pos = basePos + p.Offset + new Vector2(0f, -t * h * 0.05f);
                float pop = t < 0.09f ? Mathf.Lerp(1.9f, 1f, t / 0.09f) : 1f;
                float fadeFrom = p.Life * 0.55f;
                float alpha = t > fadeFrom ? 1f - (t - fadeFrom) / (p.Life - fadeFrom) : 1f;

                Matrix4x4 matrix = GUI.matrix;
                GUIUtility.RotateAroundPivot(p.Angle, pos);
                GUIUtility.ScaleAroundPivot(new Vector2(pop, pop), pos);
                _oraStyle.fontSize = p.Size;
                var rect = new Rect(pos.x - 300f, pos.y - p.Size, 600f, p.Size * 2f);
                Outlined(rect, p.Text, _oraStyle, p.Color, DeepPurple, alpha, Mathf.Max(1, p.Size / 16));
                GUI.matrix = matrix;
            }
        }

        private void DrawHud(float now, ModConfig config)
        {
            if (!config.ShowStandHud || !config.TimeStopEnabled || TimeStop.Active)
            {
                return;
            }

            float w = Screen.width;
            float h = Screen.height;
            var center = new Vector2(w * config.HudX, h * config.HudY);
            int cooldown = TimeStop.CooldownLeft;
            string key = config.TimeStopKey == KeyCode.None ? "" : " [" + config.TimeStopKey + "]";
            string text = cooldown > 0
                ? "THE WORLD" + key + "  recharging: " + cooldown + " turn" + (cooldown == 1 ? "" : "s")
                : "THE WORLD" + key + "  READY";
            Color color = cooldown > 0 ? new Color(0.75f, 0.72f, 0.8f) : Lilac;
            Outlined(new Rect(center.x - 400f, center.y - _hudStyle.fontSize, 800f, _hudStyle.fontSize * 2f), text, _hudStyle, color, DeepPurple, 0.9f, 1);
        }

        private void DrawToast(float now)
        {
            float t = now - _toastStart;
            if (string.IsNullOrEmpty(_toast) || t > 2.2f)
            {
                return;
            }

            float alpha = Mathf.Clamp01((2.2f - t) / 0.4f);
            float h = Screen.height;
            Outlined(new Rect(0f, h * 0.2f, Screen.width, h * 0.05f), _toast, _textStyle, Color.white, DeepPurple, alpha, 2);
        }

        private void DrawRing(Vector2 center, float radius, Color color)
        {
            if (radius < 1f || color.a <= 0f)
            {
                return;
            }

            GUI.color = color;
            GUI.DrawTexture(new Rect(center.x - radius, center.y - radius, radius * 2f, radius * 2f), _ring);
        }

        /// <summary>Text with a solid outline, readable over any background.</summary>
        private static void Outlined(Rect rect, string text, GUIStyle style, Color color, Color outline, float alpha, int thickness)
        {
            if (string.IsNullOrEmpty(text) || alpha <= 0f)
            {
                return;
            }

            GUI.color = Color.white;
            Color previous = style.normal.textColor;

            style.normal.textColor = new Color(outline.r, outline.g, outline.b, outline.a * alpha);
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    if (dx == 0 && dy == 0)
                    {
                        continue;
                    }

                    GUI.Label(new Rect(rect.x + dx * thickness, rect.y + dy * thickness, rect.width, rect.height), text, style);
                }
            }

            style.normal.textColor = new Color(color.r, color.g, color.b, color.a * alpha);
            GUI.Label(rect, text, style);
            style.normal.textColor = previous;
        }

        private void EnsureStyles()
        {
            int h = Screen.height;
            if (_shoutStyle != null && _stylesForHeight == h)
            {
                return;
            }

            _stylesForHeight = h;
            _shoutStyle = MakeStyle(Mathf.RoundToInt(h * 0.075f), FontStyle.BoldAndItalic);
            _textStyle = MakeStyle(Mathf.RoundToInt(h * 0.032f), FontStyle.Bold);
            _hudStyle = MakeStyle(Mathf.RoundToInt(h * 0.021f), FontStyle.Bold);
            _oraStyle = MakeStyle(Mathf.RoundToInt(h * 0.045f), FontStyle.BoldAndItalic);
        }

        private static GUIStyle MakeStyle(int size, FontStyle fontStyle)
        {
            return new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.Max(8, size),
                fontStyle = fontStyle,
                wordWrap = false,
                richText = false,
                clipping = TextClipping.Overflow,
            };
        }

        // ------------------------------------------------------------------ world -> screen

        private static Transform FindAnchor(Creature creature)
        {
            if (creature == null)
            {
                return null;
            }

            try
            {
                // The rendered body; fall back to the creature object itself.
                var view = (object)creature.Creature3dView as Component;
                if (view != null)
                {
                    return view.transform;
                }
            }
            catch (Exception)
            {
                // Ignore: positioning is cosmetic.
            }

            var self = (object)creature as Component;
            return self != null ? self.transform : null;
        }

        private static bool TryProject(Vector3 world, out Vector2 gui)
        {
            gui = default;
            Camera camera = Camera.main;
            if (camera == null && Camera.allCamerasCount > 0)
            {
                camera = Camera.allCameras[0];
            }

            if (camera == null)
            {
                return false;
            }

            Vector3 screen = camera.WorldToScreenPoint(world);
            if (screen.z < 0f)
            {
                return false;
            }

            gui = new Vector2(screen.x, Screen.height - screen.y);
            return true;
        }
    }
}

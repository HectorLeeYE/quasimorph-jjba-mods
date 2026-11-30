using System;

namespace StarPlatinum.Fx
{
    /// <summary>
    /// Original sound effects synthesised at startup, so the mod ships no audio files.
    /// Pure C# (no Unity types) so it can be unit-tested and previewed outside the game.
    /// Every generator returns mono samples in [-1, 1] at <see cref="SampleRate"/>.
    /// </summary>
    internal static class SoundSynth
    {
        internal const int SampleRate = 44100;

        private const double TwoPi = Math.PI * 2.0;

        /// <summary>One punch: a pitched-down body thump plus a short noisy smack.</summary>
        internal static float[] Punch()
        {
            var rng = new Rng(7);
            int n = Samples(0.12);
            var d = new float[n];
            double phase = 0;
            double lp = 0;

            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SampleRate;
                double freq = 52 + 125 * Math.Exp(-t * 34);
                phase += TwoPi * freq / SampleRate;
                double body = Math.Sin(phase) * Math.Exp(-t * 26);

                lp += (rng.Noise() - lp) * 0.28;
                double smack = lp * Math.Exp(-t * 85) * 0.75;

                double attack = 1 - Math.Exp(-t * 2500);
                d[i] = (float)((body * 0.9 + smack) * attack);
            }

            Normalize(d, 0.95f);
            return d;
        }

        /// <summary>A rapid flurry of punches; the last one lands harder and lower.</summary>
        internal static float[] Barrage(float[] punch, int hits)
        {
            hits = Math.Max(1, Math.Min(hits, 16));
            var rng = new Rng(1000 + hits);
            const double gap = 0.058;
            int n = Samples(gap * (hits - 1) + 0.25);
            var d = new float[n];

            for (int h = 0; h < hits; h++)
            {
                bool last = h == hits - 1 && hits > 1;
                double rate = last ? 0.8 : 0.92 + rng.Unit() * 0.24;
                double gain = last ? 1.15 : 0.65 + rng.Unit() * 0.3;
                int offset = Samples(gap * h + (last ? 0.02 : rng.Unit() * 0.008));
                MixResampled(d, punch, offset, rate, gain);
            }

            Normalize(d, 0.95f);
            return d;
        }

        /// <summary>
        /// Time stopping: a reversed swell of rushing air and a rising tone that slams into a
        /// deep boom, then a thin frozen shimmer hanging in the silence.
        /// </summary>
        internal static float[] TimeStop()
        {
            var rng = new Rng(42);
            const double swell = 0.95;
            int n = Samples(2.2);
            var d = new float[n];
            double lp = 0;
            double rise = 0;
            double boom = 0;

            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SampleRate;
                double s = 0;

                if (t < swell)
                {
                    double k = t / swell;
                    double cutoff = 0.01 + 0.4 * k * k;
                    lp += (rng.Noise() - lp) * cutoff;
                    s += lp * Math.Pow(k, 2.4) * 1.1;

                    rise += TwoPi * (170 + 650 * k * k) / SampleRate;
                    s += Math.Sin(rise) * k * k * 0.22;
                }
                else
                {
                    double dt = t - swell;
                    boom += TwoPi * (32 + 46 * Math.Exp(-dt * 9)) / SampleRate;
                    s += Math.Sin(boom) * Math.Exp(-dt * 3.2) * 0.95;
                    s += rng.Noise() * Math.Exp(-dt * 30) * 0.5;

                    double shimmer = Math.Sin(TwoPi * 1318.5 * dt) + Math.Sin(TwoPi * 1975.5 * dt) * 0.7 + Math.Sin(TwoPi * 2637 * dt) * 0.45;
                    s += shimmer * Math.Exp(-dt * 2.2) * 0.06 * Math.Min(1, dt * 20);
                }

                d[i] = (float)s;
            }

            Fade(d, 0.0, 0.25);
            Normalize(d, 0.95f);
            return d;
        }

        /// <summary>Time resuming: a glassy ping, then a falling whoosh and a soft landing thump.</summary>
        internal static float[] TimeResume()
        {
            var rng = new Rng(99);
            int n = Samples(1.1);
            var d = new float[n];
            double lp = 0;
            double fall = 0;

            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SampleRate;
                double s = 0;

                s += (Math.Sin(TwoPi * 2349 * t) + Math.Sin(TwoPi * 3136 * t) * 0.5) * Math.Exp(-t * 9) * 0.25;

                double k = Math.Min(1, t / 0.75);
                double cutoff = 0.35 * (1 - k) + 0.01;
                lp += (rng.Noise() - lp) * cutoff;
                s += lp * Math.Sin(Math.PI * k) * 0.9;

                fall += TwoPi * (720 - 600 * k) / SampleRate;
                s += Math.Sin(fall) * (1 - k) * 0.18;

                if (t > 0.62)
                {
                    double dt = t - 0.62;
                    s += Math.Sin(TwoPi * (48 + 40 * Math.Exp(-dt * 20)) * dt) * Math.Exp(-dt * 9) * 0.6;
                }

                d[i] = (float)s;
            }

            Fade(d, 0.0, 0.15);
            Normalize(d, 0.9f);
            return d;
        }

        /// <summary>A clock tick, played on each turn that passes while time is stopped.</summary>
        internal static float[] Tick(double freq)
        {
            var rng = new Rng((int)freq);
            int n = Samples(0.07);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SampleRate;
                d[i] = (float)(Math.Sin(TwoPi * freq * t) * Math.Exp(-t * 95) * 0.7 + rng.Noise() * Math.Exp(-t * 600) * 0.35);
            }

            Normalize(d, 0.8f);
            return d;
        }

        /// <summary>Two rising bell notes: The World has recharged.</summary>
        internal static float[] Ready()
        {
            int n = Samples(0.55);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SampleRate;
                double s = Bell(t, 880) * 0.6;
                if (t > 0.12)
                {
                    s += Bell(t - 0.12, 1318.5);
                }

                d[i] = (float)s;
            }

            Normalize(d, 0.7f);
            return d;
        }

        /// <summary>A short low double buzz: not ready yet.</summary>
        internal static float[] Denied()
        {
            int n = Samples(0.28);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SampleRate;
                double gate = (t < 0.1 || (t > 0.15 && t < 0.25)) ? 1 : 0;
                double square = Math.Sign(Math.Sin(TwoPi * 140 * t));
                d[i] = (float)(square * gate * 0.3);
            }

            Fade(d, 0.004, 0.02);
            Normalize(d, 0.55f);
            return d;
        }

        // ------------------------------------------------------------------ helpers

        private static double Bell(double t, double freq)
        {
            double partials = Math.Sin(TwoPi * freq * t) + Math.Sin(TwoPi * freq * 2.76 * t) * 0.3 + Math.Sin(TwoPi * freq * 5.4 * t) * 0.12;
            return partials * Math.Exp(-t * 7) * Math.Min(1, t * 400);
        }

        private static int Samples(double seconds)
        {
            return Math.Max(1, (int)(seconds * SampleRate));
        }

        private static void MixResampled(float[] dest, float[] src, int offset, double rate, double gain)
        {
            for (int i = 0; ; i++)
            {
                double pos = i * rate;
                int a = (int)pos;
                if (a + 1 >= src.Length || offset + i >= dest.Length)
                {
                    break;
                }

                double frac = pos - a;
                dest[offset + i] += (float)((src[a] * (1 - frac) + src[a + 1] * frac) * gain);
            }
        }

        private static void Fade(float[] d, double inSeconds, double outSeconds)
        {
            int fadeIn = (int)(inSeconds * SampleRate);
            int fadeOut = (int)(outSeconds * SampleRate);
            for (int i = 0; i < fadeIn && i < d.Length; i++)
            {
                d[i] *= (float)i / fadeIn;
            }

            for (int i = 0; i < fadeOut && i < d.Length; i++)
            {
                d[d.Length - 1 - i] *= (float)i / fadeOut;
            }
        }

        private static void Normalize(float[] d, float peak)
        {
            float max = 0f;
            foreach (float s in d)
            {
                max = Math.Max(max, Math.Abs(s));
            }

            if (max <= 1e-6f)
            {
                return;
            }

            float scale = peak / max;
            for (int i = 0; i < d.Length; i++)
            {
                d[i] *= scale;
            }
        }

        /// <summary>Small deterministic xorshift RNG so every launch sounds the same.</summary>
        private struct Rng
        {
            private uint _state;

            internal Rng(int seed)
            {
                _state = (uint)seed * 2654435761u + 1u;
            }

            internal double Unit()
            {
                _state ^= _state << 13;
                _state ^= _state >> 17;
                _state ^= _state << 5;
                return (_state & 0xFFFFFF) / (double)0x1000000;
            }

            internal double Noise()
            {
                return Unit() * 2 - 1;
            }
        }
    }
}

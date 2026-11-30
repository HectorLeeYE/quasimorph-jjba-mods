using UnityEngine;

namespace StarPlatinum.Fx
{
    /// <summary>Procedurally generated textures, so the mod ships no image assets.</summary>
    internal static class FxTextures
    {
        /// <summary>A bright soft-edged ring with a faint inner fill: the edge of the stopped-time sphere.</summary>
        internal static Texture2D Ring(int size)
        {
            return Make(size, d =>
            {
                float edge = Mathf.Exp(-Mathf.Pow((d - 0.86f) / 0.055f, 2f));
                float fill = d < 0.86f ? Mathf.Pow(d / 0.86f, 4f) * 0.3f : 0f;
                return Mathf.Clamp01(edge + fill) * (d <= 1f ? 1f : 0f);
            });
        }

        /// <summary>Transparent centre, opaque corners.</summary>
        internal static Texture2D Vignette(int size)
        {
            return Make(size, d => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.414f, d)));
        }

        private static Texture2D Make(int size, System.Func<float, float> alphaAtDistance)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };

            var pixels = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(alphaAtDistance(d)) * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }
    }
}

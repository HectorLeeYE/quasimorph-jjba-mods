using System;
using System.Text;

namespace StarPlatinum.Fx
{
    internal sealed class WavData
    {
        /// <summary>Interleaved samples in [-1, 1].</summary>
        public float[] Samples;
        public int Channels;
        public int SampleRate;

        public int Frames => Channels > 0 ? Samples.Length / Channels : 0;
    }

    /// <summary>
    /// Minimal RIFF/WAVE reader for user-supplied sound overrides: PCM 8/16/24/32-bit and
    /// 32-bit float, any channel count and sample rate. Pure C# (no Unity types).
    /// </summary>
    internal static class WavReader
    {
        private const ushort FormatPcm = 1;
        private const ushort FormatFloat = 3;
        private const ushort FormatExtensible = 0xFFFE;

        internal static bool TryRead(byte[] bytes, out WavData wav, out string error)
        {
            wav = null;
            error = null;

            if (bytes == null || bytes.Length < 12 || Tag(bytes, 0) != "RIFF" || Tag(bytes, 8) != "WAVE")
            {
                error = "not a RIFF/WAVE file";
                return false;
            }

            ushort format = 0;
            int channels = 0;
            int sampleRate = 0;
            int bits = 0;
            int dataStart = -1;
            int dataLength = 0;
            int pos = 12;

            while (pos + 8 <= bytes.Length)
            {
                string id = Tag(bytes, pos);
                int length = BitConverter.ToInt32(bytes, pos + 4);
                int body = pos + 8;
                if (length < 0)
                {
                    break;
                }

                if (id == "fmt " && body + 16 <= bytes.Length)
                {
                    format = BitConverter.ToUInt16(bytes, body);
                    channels = BitConverter.ToUInt16(bytes, body + 2);
                    sampleRate = BitConverter.ToInt32(bytes, body + 4);
                    bits = BitConverter.ToUInt16(bytes, body + 14);
                    if (format == FormatExtensible && length >= 26 && body + 26 <= bytes.Length)
                    {
                        format = BitConverter.ToUInt16(bytes, body + 24); // first two bytes of the SubFormat GUID
                    }
                }
                else if (id == "data")
                {
                    dataStart = body;
                    dataLength = Math.Min(length, bytes.Length - body);
                    break;
                }

                pos = body + length + (length & 1);
            }

            if (channels <= 0 || sampleRate <= 0 || bits <= 0)
            {
                error = "missing or invalid fmt chunk";
                return false;
            }

            if (dataStart < 0)
            {
                error = "missing data chunk";
                return false;
            }

            bool supported = (format == FormatPcm && (bits == 8 || bits == 16 || bits == 24 || bits == 32))
                || (format == FormatFloat && bits == 32);
            if (!supported)
            {
                error = "unsupported encoding (format " + format + ", " + bits + "-bit); use PCM or 32-bit float";
                return false;
            }

            int bytesPerSample = bits / 8;
            int count = dataLength / bytesPerSample;
            count -= count % channels;
            var samples = new float[count];

            for (int i = 0; i < count; i++)
            {
                int o = dataStart + i * bytesPerSample;
                switch (bits)
                {
                    case 8:
                        samples[i] = (bytes[o] - 128) / 128f;
                        break;
                    case 16:
                        samples[i] = BitConverter.ToInt16(bytes, o) / 32768f;
                        break;
                    case 24:
                        int v = bytes[o] | (bytes[o + 1] << 8) | (bytes[o + 2] << 16);
                        samples[i] = ((v << 8) >> 8) / 8388608f;
                        break;
                    default:
                        samples[i] = format == FormatFloat
                            ? BitConverter.ToSingle(bytes, o)
                            : BitConverter.ToInt32(bytes, o) / 2147483648f;
                        break;
                }
            }

            wav = new WavData { Samples = samples, Channels = channels, SampleRate = sampleRate };
            return true;
        }

        private static string Tag(byte[] bytes, int offset)
        {
            return offset + 4 <= bytes.Length ? Encoding.ASCII.GetString(bytes, offset, 4) : string.Empty;
        }
    }
}

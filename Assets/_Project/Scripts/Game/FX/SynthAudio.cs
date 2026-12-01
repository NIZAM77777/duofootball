using System;
using UnityEngine;

namespace MFR.Game
{
    /// <summary>All game sounds, synthesised at start-up. Original, no samples, no licences.</summary>
    public static class SynthAudio
    {
        public const int Rate = 22050;
        private static readonly System.Random Rng = new System.Random(1234);

        private static float Noise() => (float)(Rng.NextDouble() * 2.0 - 1.0);

        private static AudioClip Make(string name, float[] data, bool loop = false)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static float[] Buffer(float seconds) => new float[Mathf.CeilToInt(seconds * Rate)];

        public static AudioClip Kick(float pitch = 1f, float length = 0.16f, string name = "kick")
        {
            var d = Buffer(length);
            double phase = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float f = Mathf.Lerp(170f, 55f, t / length) * pitch;
                phase += 2 * Math.PI * f / Rate;
                float body = (float)Math.Sin(phase) * Mathf.Exp(-t * 22f);
                float click = Noise() * Mathf.Exp(-t * 300f) * 0.6f;
                d[i] = (body + click) * 0.9f;
            }
            return Make(name, d);
        }

        public static AudioClip Post()
        {
            var d = Buffer(0.7f);
            float[] freqs = { 523f, 1231f, 1779f, 2604f, 3310f };
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float s = 0f;
                for (int k = 0; k < freqs.Length; k++)
                    s += Mathf.Sin(2f * Mathf.PI * freqs[k] * t) * Mathf.Exp(-t * (5f + k * 3f)) / (k + 1);
                s += Noise() * Mathf.Exp(-t * 200f) * 0.4f;
                d[i] = s * 0.55f;
            }
            return Make("post", d);
        }

        public static AudioClip Net()
        {
            var d = Buffer(0.5f);
            float lp = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                lp += (Noise() - lp) * 0.25f;
                float env = Mathf.Sin(Mathf.Clamp01(t / 0.5f) * Mathf.PI) * Mathf.Exp(-t * 4f);
                d[i] = lp * env * 1.4f;
            }
            return Make("net", d);
        }

        public static AudioClip Whistle(int blasts = 1, float blastLength = 0.32f)
        {
            float gap = 0.12f;
            var d = Buffer(blasts * (blastLength + gap));
            double phase = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float local = t % (blastLength + gap);
                float env = local < blastLength ? Mathf.Clamp01(local / 0.015f) * Mathf.Clamp01((blastLength - local) / 0.04f) : 0f;
                if (blasts > 1 && t > (blasts - 1) * (blastLength + gap)) env *= 1f; // final blast same length
                float f = 2750f + Mathf.Sin(t * 2f * Mathf.PI * 32f) * 140f;
                phase += 2 * Math.PI * f / Rate;
                d[i] = ((float)Math.Sin(phase) * 0.7f + Noise() * 0.08f) * env * 0.45f;
            }
            return Make(blasts > 1 ? "whistle-long" : "whistle", d);
        }

        /// <summary>Crowd murmur, built to loop seamlessly.</summary>
        public static AudioClip CrowdLoop(float seconds = 4f)
        {
            var d = Buffer(seconds);
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                lp += (Noise() - lp) * 0.08f;
                lp2 += (lp - lp2) * 0.3f;
                float swell = 0.75f + 0.25f * Mathf.Sin(t * 2f * Mathf.PI / seconds * 2f) * Mathf.Sin(t * 2f * Mathf.PI / seconds * 3f);
                d[i] = lp2 * swell * 2.2f;
            }
            // Crossfade the ends so the loop has no click.
            int fade = Rate / 4;
            for (int i = 0; i < fade; i++)
            {
                float a = i / (float)fade;
                int j = d.Length - fade + i;
                float mixed = d[j] * (1f - a) + d[i] * a;
                d[i] = mixed;
            }
            Array.Resize(ref d, d.Length - fade);
            return Make("crowd", d, true);
        }

        public static AudioClip Roar()
        {
            var d = Buffer(2.8f);
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                lp += (Noise() - lp) * 0.22f;
                lp2 += (lp - lp2) * 0.5f;
                float env = Mathf.Clamp01(t / 0.25f) * Mathf.Exp(-Mathf.Max(0f, t - 0.6f) * 1.4f);
                float shout = Mathf.Sin(t * 2f * Mathf.PI * (300f + 40f * Mathf.Sin(t * 3f))) * 0.05f;
                d[i] = (lp2 * 2.6f + shout) * env;
            }
            return Make("roar", d);
        }

        public static AudioClip Click()
        {
            var d = Buffer(0.05f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                d[i] = Mathf.Sin(2f * Mathf.PI * 1400f * t) * Mathf.Exp(-t * 120f) * 0.5f;
            }
            return Make("click", d);
        }

        public static AudioClip Tackle()
        {
            var d = Buffer(0.18f);
            float lp = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                lp += (Noise() - lp) * 0.3f;
                d[i] = (Mathf.Sin(2f * Mathf.PI * 85f * t) * 0.8f + lp * 0.7f) * Mathf.Exp(-t * 18f);
            }
            return Make("tackle", d);
        }

        /// <summary>A bouncy 16-second menu loop: I–V–vi–IV with bass, arpeggio and light drums.</summary>
        public static AudioClip MenuMusic()
        {
            const float bpm = 120f;
            float beat = 60f / bpm;
            int bars = 8;
            var d = Buffer(bars * 4 * beat);
            // C, G, Am, F (two bars each) — frequencies of chord tones (root, third, fifth, octave).
            float[][] chords =
            {
                new[] { 130.81f, 164.81f, 196.00f, 261.63f },
                new[] { 98.00f, 123.47f, 146.83f, 196.00f },
                new[] { 110.00f, 130.81f, 164.81f, 220.00f },
                new[] { 87.31f, 110.00f, 130.81f, 174.61f },
            };
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                int beatIndex = (int)(t / beat);
                int bar = beatIndex / 4;
                var chord = chords[(bar / 2) % chords.Length];
                float inBeat = t - beatIndex * beat;

                // Bass: root on each beat, plucky.
                float bassF = chord[0] * 0.5f;
                float bass = Square(bassF, t) * 0.18f * Mathf.Exp(-inBeat * 5f);

                // Arpeggio: 16ths over the chord, two octaves up.
                float sixteenth = beat / 4f;
                int step = (int)(t / sixteenth);
                float inStep = t - step * sixteenth;
                float arpF = chord[step % 4] * 4f;
                float arp = Triangle(arpF, t) * 0.11f * Mathf.Exp(-inStep * 14f);

                // Drums: kick on 1 and 3, snare-ish on 2 and 4, hats on 8ths.
                int beatInBar = beatIndex % 4;
                float kick = (beatInBar % 2 == 0) ? Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(120f, 45f, Mathf.Clamp01(inBeat / 0.12f)) * inBeat) * Mathf.Exp(-inBeat * 18f) * 0.35f : 0f;
                float snare = (beatInBar % 2 == 1) ? Noise() * Mathf.Exp(-inBeat * 25f) * 0.12f : 0f;
                float eighth = beat / 2f;
                float inEighth = t % eighth;
                float hat = Noise() * Mathf.Exp(-inEighth * 90f) * 0.04f;

                d[i] = Mathf.Clamp(bass + arp + kick + snare + hat, -1f, 1f) * 0.8f;
            }
            return Make("menu-music", d, true);
        }

        /// <summary>DUO LINK charge: a bright two-note chime, higher for each level.</summary>
        public static AudioClip LinkChime(int level)
        {
            var d = Buffer(0.35f);
            float baseF = 660f * Mathf.Pow(1.26f, level - 1);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float f = t < 0.1f ? baseF : baseF * 1.5f;
                float env = Mathf.Exp(-(t < 0.1f ? t : t - 0.1f) * 9f) * Mathf.Clamp01(t / 0.004f);
                d[i] = (Mathf.Sin(2f * Mathf.PI * f * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * f * 2f * t) * 0.2f) * env * 0.5f;
            }
            return Make("link-" + level, d);
        }

        /// <summary>DUO LINK absorb: a soft electric whoomp.</summary>
        public static AudioClip LinkAbsorb()
        {
            var d = Buffer(0.3f);
            float lp = 0f;
            double phase = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                lp += (Noise() - lp) * 0.15f;
                phase += 2 * Math.PI * Mathf.Lerp(320f, 90f, t / 0.3f) / Rate;
                d[i] = ((float)Math.Sin(phase) * 0.6f + lp * 0.5f) * Mathf.Exp(-t * 9f);
            }
            return Make("link-absorb", d);
        }

        /// <summary>DUO STRIKE: a rising power chord.</summary>
        public static AudioClip DuoStrike()
        {
            var d = Buffer(1.4f);
            float[] chord = { 392f, 493.88f, 587.33f, 783.99f };
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float s = 0f;
                for (int k = 0; k < chord.Length; k++)
                {
                    float start = k * 0.07f;
                    if (t < start) continue;
                    float lt = t - start;
                    s += Square(chord[k] * (1f + 0.02f * Mathf.Sin(lt * 30f)), lt) * 0.12f * Mathf.Exp(-lt * 1.8f);
                }
                d[i] = s;
            }
            return Make("duo-strike", d);
        }

        private static float Square(float f, float t) => Mathf.Sin(2f * Mathf.PI * f * t) > 0f ? 1f : -1f;
        private static float Triangle(float f, float t) => 2f * Mathf.Abs(2f * ((t * f) % 1f) - 1f) - 1f;
    }
}

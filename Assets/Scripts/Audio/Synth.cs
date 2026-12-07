using System;
using System.Collections.Generic;

namespace WordsBlocks.Audio
{
    /// <summary>
    /// Процедурный синтез: спокойная зацикленная лоу-фай мелодия и короткие звуки.
    /// Чистый C# (без Unity API), поэтому музыку можно генерировать в фоновом потоке.
    /// </summary>
    public static class Synth
    {
        public const int SampleRate = 32000;
        private const float TwoPi = (float)(Math.PI * 2.0);

        public static float Midi(int note) => 440f * (float)Math.Pow(2.0, (note - 69) / 12.0);

        // Мягкий тембр: синус + немного обертонов.
        private static float Warm(float phase)
        {
            var s = MathF.Sin(phase);
            var c = MathF.Cos(phase);
            // sin2x = 2·sin·cos, sin3x = 3·sin − 4·sin³ — дешевле, чем три синуса.
            return s + 0.18f * 2f * s * c + 0.06f * (3f * s - 4f * s * s * s);
        }

        private static float Bell(float phase, float t) =>
            MathF.Sin(phase) + 0.35f * MathF.Sin(2f * phase) * MathF.Exp(-t * 18f) + 0.1f * MathF.Sin(3.01f * phase);

        private struct Chord
        {
            public int Bass;
            public int[] Pad;
        }

        // I – vi – IV – V с септаккордами (до мажор), по 2 такта на аккорд.
        private static readonly Chord[] Progression =
        {
            new Chord { Bass = 48, Pad = new[] { 52, 55, 59, 60 } }, // Cmaj7
            new Chord { Bass = 45, Pad = new[] { 52, 55, 57, 60 } }, // Am7
            new Chord { Bass = 41, Pad = new[] { 53, 57, 60, 64 } }, // Fmaj7
            new Chord { Bass = 43, Pad = new[] { 50, 55, 59, 62 } }, // G6
        };

        /// <summary>Генерирует бесшовную петлю (~27 с при 72 BPM).</summary>
        public static float[] Music(int seed = 7)
        {
            float[] result = null;
            foreach (var step in MusicSteps(seed))
                if (step != null) result = step;
            return result;
        }

        /// <summary>
        /// Та же генерация по шагам: null между аккордами, последним — готовый буфер.
        /// Нужна для WebGL, где нет потоков: можно растянуть работу на несколько кадров.
        /// </summary>
        public static IEnumerable<float[]> MusicSteps(int seed = 7)
        {
            const float bpm = 72f;
            const float beat = 60f / bpm;
            const int beatsPerChord = 8;
            var chordLen = beat * beatsPerChord;
            var total = (int)(chordLen * Progression.Length * SampleRate);
            var pad = new float[total];
            var arp = new float[total];
            var rnd = new Random(seed);

            for (var ci = 0; ci < Progression.Length; ci++)
            {
                var chord = Progression[ci];
                var start = (int)(ci * chordLen * SampleRate);

                // Пэд: медленная атака, хвост заходит на следующий аккорд (с заворотом в начало петли).
                const float attack = 1.4f;
                const float release = 2.2f;
                var padLen = (int)((chordLen + release) * SampleRate);
                foreach (var note in chord.Pad)
                {
                    var f = Midi(note);
                    for (var detune = -1; detune <= 1; detune += 2)
                    {
                        var fd = f * (1f + detune * 0.002f);
                        var phase = (float)rnd.NextDouble() * TwoPi;
                        for (var i = 0; i < padLen; i++)
                        {
                            var t = i / (float)SampleRate;
                            var env = t < attack ? t / attack
                                : t > chordLen ? Math.Max(0f, 1f - (t - chordLen) / release) : 1f;
                            env = env * env * (3f - 2f * env);
                            var trem = 1f + 0.12f * MathF.Sin(TwoPi * 0.25f * t + note);
                            pad[(start + i) % total] += 0.026f * env * trem * Warm(phase + TwoPi * fd * t);
                        }
                        yield return null; // мелкие порции — в WebGL генерация идёт по кадрам и не дёргает экран
                    }
                }

                // Бас: на первую и третью долю каждого такта.
                for (var b = 0; b < beatsPerChord; b += 2)
                    AddPluck(pad, total, start + (int)(b * beat * SampleRate), Midi(chord.Bass - 12), 0.16f, 1.1f, false);

                // Арпеджио восьмыми по звукам аккорда, октавой выше, с «человечными» пропусками.
                var tones = new[] { chord.Pad[0] + 12, chord.Pad[1] + 12, chord.Pad[2] + 12, chord.Pad[3] + 12, chord.Pad[1] + 24 };
                int[] pattern = { 0, 2, 1, 3, 4, 3, 2, 1 };
                for (var step = 0; step < beatsPerChord * 2; step++)
                {
                    if (step % 8 != 0 && rnd.NextDouble() < 0.22) continue;
                    var note = tones[pattern[step % pattern.Length]];
                    var swing = step % 2 == 1 ? 0.06f * beat : 0f;
                    var at = start + (int)((step * 0.5f * beat + swing) * SampleRate);
                    var vel = 0.055f + 0.02f * (float)rnd.NextDouble();
                    AddPluck(arp, total, at, Midi(note), vel, 0.45f, true);
                }

                yield return null;
            }

            // Эхо на арпеджио (3/4 доли), тоже с заворотом — петля остаётся бесшовной.
            var delay = (int)(beat * 0.75f * SampleRate);
            var echo = new float[total];
            for (var pass = 0; pass < 3; pass++)
            {
                for (var i = 0; i < total; i++)
                {
                    var j = (i - delay + total) % total;
                    echo[i] = (arp[j] + echo[j]) * 0.38f;
                }
                yield return null;
            }

            var mix = new float[total];
            var peak = 0f;
            var lp = 0f;
            for (var i = 0; i < total; i++)
            {
                var x = pad[i] + arp[i] + echo[i];
                lp += (x - lp) * 0.35f; // лёгкий фильтр НЧ — убирает «цифровую» резкость
                mix[i] = lp;
                peak = Math.Max(peak, Math.Abs(lp));
            }
            yield return null;

            var gain = peak > 0f ? 0.55f / peak : 1f;
            for (var i = 0; i < total; i++) mix[i] *= gain;
            yield return mix;
        }

        private static void AddPluck(float[] buf, int total, int at, float freq, float amp, float decay, bool bell)
        {
            var len = (int)(decay * 5f * SampleRate);
            for (var i = 0; i < len; i++)
            {
                var t = i / (float)SampleRate;
                var env = Math.Min(1f, t / 0.006f) * MathF.Exp(-t / decay);
                var phase = TwoPi * freq * t;
                buf[(at + i) % total] += amp * env * (bell ? Bell(phase, t) : Warm(phase));
            }
        }

        /// <summary>Несколько нот подряд (звуковые эффекты).</summary>
        public static float[] Notes(int[] notes, float step, float decay, float amp)
        {
            var len = (int)((step * notes.Length + decay * 4f) * SampleRate);
            var buf = new float[len];
            for (var n = 0; n < notes.Length; n++)
            {
                var at = (int)(n * step * SampleRate);
                for (var i = 0; at + i < len; i++)
                {
                    var t = i / (float)SampleRate;
                    var env = Math.Min(1f, t / 0.004f) * MathF.Exp(-t / decay);
                    buf[at + i] += amp * env * Bell(TwoPi * Midi(notes[n]) * t, t);
                }
            }
            return buf;
        }

        /// <summary>
        /// Шумовой звук с фильтром: удар (короткий, низкий), свист (высокий, нарастающий), выстрел (громкий, с низким «бум»).
        /// cutoffFrom/To — частота среза фильтра (0..1, доля), boomHz — частота низкого тона (0 — без него).
        /// </summary>
        public static float[] Noise(float duration, float amp, float cutoffFrom, float cutoffTo, float attack,
            float boomHz = 0f, int seed = 1)
        {
            var len = (int)(duration * SampleRate);
            var buf = new float[len];
            var rnd = new Random(seed);
            var lp = 0f;
            var phase = 0f;
            for (var i = 0; i < len; i++)
            {
                var k = i / (float)len;
                var env = Math.Min(1f, k / Math.Max(attack, 0.001f)) * (1f - k) * (1f - k);
                var cutoff = cutoffFrom + (cutoffTo - cutoffFrom) * k;
                lp += ((float)rnd.NextDouble() * 2f - 1f - lp) * cutoff;
                var x = lp;
                if (boomHz > 0f)
                {
                    phase += TwoPi * boomHz * (1f - 0.5f * k) / SampleRate;
                    x = x * 0.6f + MathF.Sin(phase) * 0.8f;
                }
                buf[i] = amp * env * x;
            }
            return buf;
        }

        /// <summary>Короткий «блип» с повышением тона — выстрел.</summary>
        public static float[] Blip(float fromHz, float toHz, float duration, float amp)
        {
            var len = (int)(duration * SampleRate);
            var buf = new float[len];
            var phase = 0f;
            for (var i = 0; i < len; i++)
            {
                var k = i / (float)len;
                phase += TwoPi * (fromHz + (toHz - fromHz) * k) / SampleRate;
                var env = Math.Min(1f, k * 20f) * (1f - k) * (1f - k);
                buf[i] = amp * env * MathF.Sin(phase);
            }
            return buf;
        }
    }
}

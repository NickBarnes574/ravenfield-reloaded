// The menu sounds as samples, without Unity (tests/UiSoundTests.cs). They are computed here, so there is no recording and no
// third-party license. Playing them: UiSounds.cs.
using System;

namespace RavenfieldController
{
    // In order of weight: when one press causes several, only the last one named here is heard.
    internal enum UiSound { None, Move, Adjust, Page, Back, Select, Primary, Refuse }

    internal static class UiSoundModel
    {
        public const int Rate = 44100;

        // One struck tone: frequency, start and length in seconds, loudness.
        struct Note
        {
            public float Hz, At, Decay, Gain, Glide;
            public Note(float hz, float at, float decay, float gain, float glide = 0f) { Hz = hz; At = at; Decay = decay; Gain = gain; Glide = glide; }
        }

        static Note[] Notes(UiSound s)
        {
            switch (s)
            {
                case UiSound.Move: return new[] { new Note(1250f, 0f, 0.012f, 0.30f) };
                case UiSound.Adjust: return new[] { new Note(1600f, 0f, 0.010f, 0.26f) };
                case UiSound.Page: return new[] { new Note(700f, 0f, 0.022f, 0.32f), new Note(1050f, 0.035f, 0.018f, 0.24f) };
                case UiSound.Back: return new[] { new Note(660f, 0f, 0.028f, 0.36f), new Note(440f, 0.045f, 0.040f, 0.34f) };
                case UiSound.Select: return new[] { new Note(560f, 0f, 0.026f, 0.38f), new Note(840f, 0.040f, 0.045f, 0.36f) };
                case UiSound.Primary: return new[] { new Note(140f, 0f, 0.070f, 0.45f, -0.3f), new Note(560f, 0f, 0.050f, 0.30f), new Note(840f, 0.060f, 0.110f, 0.32f) };
                case UiSound.Refuse: return new[] { new Note(190f, 0f, 0.035f, 0.55f, -0.15f), new Note(170f, 0.090f, 0.045f, 0.50f, -0.15f) };
                default: return new Note[0];
            }
        }

        // Mono, -1..1. Soft edges: 2 ms in, and the end reaches zero, so nothing clicks.
        public static float[] Samples(UiSound s)
        {
            var notes = Notes(s);
            float end = 0f;
            foreach (var n in notes) end = Math.Max(end, n.At + n.Decay * 6f);
            var data = new float[(int)(end * Rate)];
            foreach (var n in notes)
            {
                int from = (int)(n.At * Rate);
                double phase = 0;
                for (int i = from; i < data.Length; i++)
                {
                    float t = (i - from) / (float)Rate, env = Math.Min(1f, t / 0.002f) * (float)Math.Exp(-t / n.Decay);
                    phase += 2 * Math.PI * n.Hz * (1f + n.Glide * Math.Min(1f, t / (n.Decay * 2f))) / Rate;
                    // A little second and third harmonic: closer to a small wooden key than to a test tone.
                    data[i] += n.Gain * env * (float)(Math.Sin(phase) + 0.18 * Math.Sin(2 * phase) * env + 0.07 * Math.Sin(3 * phase) * env);
                }
            }
            int tail = Math.Min(data.Length, Rate / 200);
            for (int i = 0; i < tail; i++) data[data.Length - 1 - i] *= i / (float)tail;
            return data;
        }

        // The slider is 0..100 %, loudness is heard logarithmically.
        public static float Gain(int percent) { float v = Math.Max(0, Math.Min(100, percent)) / 100f; return v * v; }
    }
}

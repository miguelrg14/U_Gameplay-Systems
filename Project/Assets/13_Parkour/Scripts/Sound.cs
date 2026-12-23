// Miguel Rodríguez Gallego
using UnityEngine;
using Gameplay.Shared;

namespace Gameplay.Parkour
{
    /// <summary> Every sound of the climb, made from noise and waves at the start. Nothing is heard until the first click </summary>
    public sealed class Sound
    {
        readonly Synth synth; readonly System.Random random = new System.Random(3);
        public bool Started, Muted; public float Volume = 0.7f;
        float creak, gull = 6f, tolling = -1f; int tolls;

        public Sound(GameObject host)
        {
            synth = new Synth(host);
            const float Turn = 2f * Mathf.PI;
            synth.Make("step", 0.12f, (t, noise) => noise(1400f) * 0.5f * Synth.Fade(t, 0.018f) + Mathf.Sin(Turn * 95f * t) * 0.35f * Synth.Fade(t, 0.03f));
            synth.Make("cloth", 0.3f, (t, noise) => noise(2600f) * 0.14f * Mathf.Sin(Mathf.PI * t / 0.3f));
            synth.Make("slap", 0.16f, (t, noise) => noise(3200f) * 0.6f * Synth.Fade(t, 0.022f) + Mathf.Sin(Turn * 140f * t) * 0.3f * Synth.Fade(t, 0.04f));
            synth.Make("scrape", 0.7f, (t, noise) => noise(900f + 500f * Mathf.Sin(t * 37f)) * 0.3f * Mathf.Min(1f, t * 20f) * Synth.Fade(t, 0.3f));
            synth.Make("breath", 0.5f, (t, noise) => noise(700f) * 0.22f * Mathf.Sin(Mathf.PI * t / 0.5f) * Mathf.Sin(Mathf.PI * t / 0.5f));
            synth.Make("crack", 0.6f, (t, noise) => noise(4200f) * (0.7f * Synth.Fade(t, 0.02f) + 0.45f * Synth.Fade(Mathf.Abs(t - 0.19f), 0.012f) + 0.35f * Synth.Fade(Mathf.Abs(t - 0.34f), 0.015f)));
            synth.Make("rumble", 1.2f, (t, noise) => noise(160f) * 0.8f * Mathf.Min(1f, t * 15f) * Synth.Fade(t, 0.4f));
            synth.Make("creak", 0.55f, (t, noise) => (Mathf.Repeat(t * (38f + 22f * t), 1f) - 0.5f) * 0.22f * Mathf.Sin(Mathf.PI * t / 0.55f) + noise(1200f) * 0.03f);
            synth.Make("gull", 0.8f, (t, noise) =>
            {
                float cry = Mathf.Repeat(t, 0.27f); float f = 1500f - 1900f * cry + 120f * Mathf.Sin(t * 130f);
                return (Mathf.Sin(Turn * f * cry) + 0.4f * Mathf.Sin(Turn * 2f * f * cry)) * 0.2f * Mathf.Sin(Mathf.PI * cry / 0.27f) * Synth.Fade(t, 0.5f);
            });
            // A bell: its partials, the higher ones dying first
            float[] partial = { 1f, 2f, 2.4f, 3f, 4.2f }, loud = { 0.32f, 0.22f, 0.16f, 0.12f, 0.08f }, ring = { 2.2f, 1.6f, 1.1f, 0.7f, 0.4f };
            synth.Make("bell", 5f, (t, noise) =>
            {
                float v = noise(3000f) * 0.25f * Synth.Fade(t, 0.015f);
                for (int i = 0; i < 5; i++) v += Mathf.Sin(Turn * 196f * partial[i] * t) * loud[i] * Synth.Fade(t, ring[i]);
                return v;
            });
            // Wind and sea, round and round: the noise is rounded off while going twice about the loop, so that it has no seam
            const int Length = 8 * 22050; var sea = new float[Length]; var air = new float[Length]; float a = 0f, b = 0f;
            var white = new float[Length]; for (int i = 0; i < Length; i++) white[i] = (float)random.NextDouble() * 2f - 1f;
            for (int k = 0; k < 2 * Length; k++) { int i = k % Length; a += (white[i] - a) * 0.06f; b += (white[(i + 7777) % Length] - b) * 0.012f; sea[i] = a; air[i] = b; }
            synth.Loop(8f, t =>
            {
                int i = Mathf.Min(Length - 1, Mathf.RoundToInt(t * 22050f)); float swell = 0.5f - 0.5f * Mathf.Cos(Turn * t * 2f / 8f);
                return sea[i] * (0.1f + 0.5f * swell * swell) + air[i] * (0.7f + 0.3f * Mathf.Sin(Turn * t * 3f / 8f));
            });
        }

        void Play(string name, float volume, float spread = 0.1f) { if (Started && !Muted) synth.Play(name, volume, 0f, 1f + ((float)random.NextDouble() - 0.5f) * spread); }

        public void Hear(Cue cue)
        {
            switch (cue)
            {
                case Cue.Step: Play("step", 0.35f, 0.25f); break;
                case Cue.Jump: case Cue.Vault: case Cue.Release: case Cue.Drop: Play("cloth", 0.9f); break;
                case Cue.Mantle: case Cue.Climb: Play("cloth", 0.7f); Play("breath", 0.8f); break;
                case Cue.Catch: case Cue.Grab: Play("slap", 0.8f); break;
                case Cue.Slide: Play("scrape", 0.8f); break;
                case Cue.Land: case Cue.Roll: Play("step", 0.9f); Play("cloth", 0.6f); break;
                case Cue.Bell: tolling = 0f; tolls = 0; Play("gull", 0.8f); break;
            }
        }

        public void Crack(bool slab) => Play(slab ? "rumble" : "crack", slab ? 0.7f : 0.8f);

        public void Step(Climber c, float dt)
        {
            synth.Volume = Muted ? 0f : Volume;
            if (!Started) return;
            synth.Hum(0.5f, 1f);
            creak -= dt; if (c.State == State.Rope && creak <= 0f) { Play("creak", 0.6f, 0.3f); creak = 1.3f; }
            gull -= dt; if (gull <= 0f) { Play("gull", 0.25f, 0.3f); gull = 5f + (float)random.NextDouble() * 8f; }
            if (tolling >= 0f) { if (tolls < 3 && tolling >= tolls * 2.4f) { Play("bell", 1f, 0f); tolls++; } tolling += dt; if (tolls >= 3) tolling = -1f; }
        }

        public void Dispose() => synth.Dispose();
    }
}

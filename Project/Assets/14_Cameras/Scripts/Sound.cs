// Miguel Rodríguez Gallego
using UnityEngine;
using Gameplay.Shared;

namespace Gameplay.Cameras
{
    /// <summary> The sounds of the market, made from noise and waves at the start. Nothing is heard until the first click </summary>
    public sealed class Sound : System.IDisposable
    {
        readonly Synth synth; public bool Started, Muted; float walked;

        public Sound(GameObject host)
        {
            synth = new Synth(host); const float Turn = 2f * Mathf.PI;
            synth.Make("step", 0.12f, (t, noise) => noise(1100f) * 0.35f * Synth.Fade(t, 0.02f) + Mathf.Sin(Turn * 90f * t) * 0.3f * Synth.Fade(t, 0.03f));
            synth.Make("drum", 0.9f, (t, noise) => Mathf.Sin(Turn * (62f + 40f * Synth.Fade(t, 0.05f)) * t) * 0.7f * Synth.Fade(t, 0.22f) + noise(400f) * 0.2f * Synth.Fade(t, 0.04f));
            synth.Make("cracker", 0.7f, (t, noise) => noise(5000f) * (0.7f * Synth.Fade(t, 0.03f) + 0.5f * Synth.Fade(Mathf.Abs(t - 0.14f), 0.012f) + 0.4f * Synth.Fade(Mathf.Abs(t - 0.27f), 0.01f)));
            synth.Make("shutter", 0.09f, (t, noise) => noise(6000f) * 0.18f * Synth.Fade(t, 0.012f));
        }

        public void Hear(Cue cue)
        {
            if (!Started || Muted) return;
            if (cue == Cue.Landing) synth.Play("drum", 0.4f, 0f, 1.3f); else if (cue == Cue.Challenge || cue == Cue.Drum) synth.Play("drum", 0.8f); else if (cue == Cue.Cracker) synth.Play("cracker", 0.45f);
        }

        public void Cut() { if (Started && !Muted) synth.Play("shutter", 0.5f); }

        public void Walk(float speed, float dt)
        {
            walked += speed * dt; if (walked < 0.62f) return; walked = 0f;
            if (Started && !Muted) synth.Play("step", 0.35f, 0f, 0.9f + 0.2f * Mathf.Repeat(Time.time * 7f, 1f));
        }

        public void Dispose() => synth.Dispose();
    }
}

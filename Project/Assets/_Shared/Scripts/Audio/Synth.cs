// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Gameplay.Shared
{
    /// <summary> Sounds made from noise and waves when a scene starts, so that no file is needed </summary>
    public sealed class Synth
    {
        const int Rate = 22050;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly AudioSource[] voices = new AudioSource[10];
        readonly AudioSource drone;
        int next;
        public float Volume = 0.8f;

        public Synth(GameObject host)
        {
            for (int i = 0; i < voices.Length; i++) voices[i] = Voice(host);
            drone = Voice(host);
        }

        /// <summary> A sound that repeats. Every wave in it must fit a whole number of times in its length, or the seam is heard </summary>
        public void Loop(float seconds, Func<float, float> wave)
        {
            int length = Mathf.RoundToInt(seconds * Rate);
            var data = new float[length];
            for (int i = 0; i < length; i++) data[i] = wave(i / (float)Rate);
            var clip = AudioClip.Create("drone", length, 1, Rate, false);
            clip.SetData(data, 0);
            clips["drone"] = clip;
            drone.clip = clip;
            drone.loop = true;
            drone.volume = 0f;
            drone.Play();
        }

        static AudioSource Voice(GameObject host)
        {
            var s = host.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            return s;
        }

        public static float Fade(float t, float time) => Mathf.Exp(-t / time);

        /// <summary> <paramref name="wave"/> gets the time and a source of noise with the highs rounded off at a frequency </summary>
        public void Make(string name, float seconds, Func<float, Func<float, float>, float> wave)
        {
            int length = Mathf.CeilToInt(seconds * Rate);
            var data = new float[length];
            var r = new System.Random(name.Length * 77 + name[0]);
            float held = 0f, dt = 1f / Rate;
            float Noise(float cut)
            {
                float k = 1f - Mathf.Exp(-2f * Mathf.PI * cut * dt);
                held += ((float)r.NextDouble() * 2f - 1f - held) * k;
                return held * Mathf.Sqrt(1f / Mathf.Max(0.02f, k));
            }
            for (int i = 0; i < length; i++)
            {
                float end = Mathf.Min(1f, (length - i) * dt / 0.01f);
                data[i] = Mathf.Clamp(wave(i * dt, Noise) * end, -1f, 1f);
            }
            var clip = AudioClip.Create(name, length, 1, Rate, false);
            clip.SetData(data, 0);
            clips[name] = clip;
        }

        public void Play(string name, float volume, float side = 0f, float pitch = 1f)
        {
            if (volume < 0.01f || !clips.TryGetValue(name, out var clip)) return;
            var v = voices[next = (next + 1) % voices.Length];
            v.clip = clip;
            v.volume = Mathf.Clamp01(volume * Volume);
            v.panStereo = Mathf.Clamp(side, -0.9f, 0.9f);
            v.pitch = pitch;
            v.Play();
        }

        public void Hum(float volume, float pitch)
        {
            drone.volume = volume * Volume;
            drone.pitch = pitch;
        }

        public void Dispose()
        {
            foreach (var c in clips.Values) UnityEngine.Object.Destroy(c);
        }
    }
}

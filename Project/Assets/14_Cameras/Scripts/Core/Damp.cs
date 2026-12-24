// Miguel Rodríguez Gallego
using UnityEngine;

namespace Gameplay.Cameras
{
    /// <summary>
    ///     Damping that does not care how often it is called: the exact answer of "move towards the target at a rate"
    ///     for a target that goes in a straight line from where it was to where it is now
    /// </summary>
    public static class Damp
    {
        /// <summary> half: seconds to cover half of what is left; zero follows at once </summary>
        public static float Step(float value, float was, float now, float half, float dt)
        {
            if (half <= 0f || dt <= 0f) return now;
            float k = 0.693147f / half, lag = (now - was) / (dt * k);
            return now - lag + (value - was + lag) * Mathf.Exp(-k * dt);
        }

        public static Vector3 Step(Vector3 value, Vector3 was, Vector3 now, float half, float dt)
            => new Vector3(Step(value.x, was.x, now.x, half, dt), Step(value.y, was.y, now.y, half, dt), Step(value.z, was.z, now.z, half, dt));

        /// <summary> The same for degrees, the short way round </summary>
        public static float Angle(float value, float was, float now, float half, float dt)
        {
            float w = value + Mathf.DeltaAngle(value, was), n = w + Mathf.DeltaAngle(was, now);
            return Step(value, w, n, half, dt);
        }

        /// <summary> Towards a fixed goal </summary>
        public static float To(float value, float goal, float half, float dt) => Step(value, goal, goal, half, dt);
    }

    /// <summary> Shake by trauma: it fades in a straight line and is felt squared, on smooth noise </summary>
    public struct Shake
    {
        public float Trauma, Strength;
        float time;
        public const float Fade = 1.1f, Metres = 0.14f, Degrees = 2.6f, Roll = 3.5f, Speed = 17f;

        public void Add(float trauma) => Trauma = Mathf.Clamp01(Trauma + trauma);

        static float Noise(float t, int seed)
        {
            int i = Mathf.FloorToInt(t); float u = t - i; u = u * u * (3f - 2f * u);
            return Mathf.Lerp(Hash(i, seed), Hash(i + 1, seed), u) * 2f - 1f;
        }
        static float Hash(int i, int seed) { unchecked { uint h = (uint)i * 374761393u + (uint)seed * 668265263u; h = (h ^ (h >> 13)) * 1274126177u; return (h ^ (h >> 16)) % 4096u / 4095f; } }

        /// <summary> Adds what the shaking does now to a shot </summary>
        public void Step(ref Shot s, float dt)
        {
            Trauma = Mathf.Max(0f, Trauma - Fade * dt);
            if (Trauma <= 0f) { time = 0f; return; }
            time += dt * Speed; float a = Trauma * Trauma * Strength;
            var turn = s.Turn;
            s.At += turn * new Vector3(Noise(time, 1), Noise(time, 2), 0f) * (a * Metres);
            s.Yaw += Noise(time, 3) * a * Degrees; s.Pitch += Noise(time, 4) * a * Degrees; s.Roll += Noise(time, 5) * a * Roll;
        }
    }
}

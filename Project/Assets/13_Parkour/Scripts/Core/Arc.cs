// Miguel Rodríguez Gallego
using UnityEngine;

namespace Gameplay.Parkour
{
    /// <summary> Most that a take-off can give: speed along the ground and upwards </summary>
    public struct Limits
    {
        public float Flat, Up; public Limits(float flat, float up) { Flat = flat; Up = up; }
        public static readonly Limits Run = new Limits(7.4f, 6.2f), Stand = new Limits(3.6f, 6f), LeapUp = new Limits(2.4f, 6.9f), LeapSide = new Limits(5f, 5.2f), LeapBack = new Limits(5.4f, 5f);
    }

    /// <summary> A flight: a parabola, bowed out from the wall when it goes from wall to wall </summary>
    public struct Arc
    {
        public Vector3 From, Speed, Wall; public float Time; public bool Good;
        public const float Bow = 0.22f;
        public Vector3 Out(float t) => Wall * (Bow * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / Time)));
        public Vector3 At(float t) => From + Speed * t + Vector3.down * (0.5f * Jump.Gravity * t * t) + Out(t);
    }

    public static class Jump
    {
        public const float Gravity = 16f;

        /// <summary> The lowest arc that reaches the target within the limits and goes through no stone </summary>
        public static Arc Solve(World w, Vector3 from, Vector3 to, Limits l, Vector3? wall)
        {
            var d = to - from; float dy = d.y, flat = new Vector2(d.x, d.z).magnitude; var arc = new Arc { From = from, Wall = wall ?? Vector3.zero };
            for (int k = 0; k < 7; k++)
            {
                float apex = Mathf.Max(dy, 0f) + 0.12f + 0.05f * flat + 0.16f * k, vy = Mathf.Sqrt(2f * Gravity * apex), t = vy / Gravity + Mathf.Sqrt(2f * (apex - dy) / Gravity);
                if (vy > l.Up && arc.Time > 0f) break;
                arc.Time = t; arc.Speed = new Vector3(d.x / t, vy, d.z / t);
                if (vy > l.Up) break;
                if (flat / t > l.Flat) continue;
                if (Clear(w, arc)) { arc.Good = true; break; }
            }
            return arc;
        }

        /// <summary> A let-go that falls to a hold below </summary>
        public static Arc Drop(World w, Vector3 from, Vector3 to, Vector3 wall)
        {
            var d = to - from; float t = Mathf.Sqrt(2f * Mathf.Max(0.05f, 0.12f - d.y) / Gravity), vy = (d.y + 0.5f * Gravity * t * t) / t;
            var arc = new Arc { From = from, Time = t, Speed = new Vector3(d.x / t, vy, d.z / t), Wall = wall }; arc.Good = Clear(w, arc); return arc;
        }

        public static bool Clear(World w, Arc a)
        {
            float length = new Vector2(a.Speed.x, a.Speed.z).magnitude * a.Time + Mathf.Abs(a.Speed.y) * a.Time * 0.5f + 0.5f * Gravity * a.Time * a.Time * 0.25f;
            int n = Mathf.Max(6, Mathf.CeilToInt(length / 0.08f)); bool wall = a.Wall != Vector3.zero;
            // Every fourth first: a blocked arc is found out soon
            for (int pass = 0; pass < 4; pass++)
                for (int i = 1 + pass; i < n; i += 4)
                {
                    var p = a.At(a.Time * i / n);
                    if (wall ? w.HangHits(p, a.Wall) : w.BodyHits(p)) return false;
                }
            return true;
        }

        /// <summary> Speed that reaches the target in the time left </summary>
        public static Vector3 Steer(Vector3 at, Vector3 to, float left) => (to - at) / left + Vector3.up * (0.5f * Gravity * left);

        /// <summary> One step of a flight whose target may move: aim again while more than 0.1 s is left </summary>
        public static void Fly(ref Vector3 p, ref Vector3 v, ref float left, Vector3 to, float dt)
        {
            float h = Mathf.Min(dt, left); if (left > 0.1f) v = Steer(p, to, left);
            p += v * h + Vector3.down * (0.5f * Gravity * h * h); v.y -= Gravity * h; left -= h; if (left < 1e-5f) left = 0f;
        }
    }
}

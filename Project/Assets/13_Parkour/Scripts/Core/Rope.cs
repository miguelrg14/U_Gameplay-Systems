// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;

namespace Gameplay.Parkour
{
    /// <summary> A rope with a rider: one mass on a rigid length, and a drawn chain that follows </summary>
    public sealed class Rope
    {
        public Vector3 Pivot, Hands, Speed; public float Length; public bool Held; public readonly Vector3[] Points = new Vector3[17]; readonly Vector3[] old = new Vector3[17];
        public const float Reach = 2f, Drag = 0.06f, Pump = 1.6f, Widest = 62f, Help = 2.5f, Tail = 1.2f;
        public float Damping = Drag;
        public Rope(Vector3 pivot, float length) { Pivot = pivot; Length = length; Still(); }
        public Vector3 Rest => Pivot + Vector3.down * Length;
        /// <summary> Where the feet must be for the hands to meet the rope, coming from somewhere: a little short of where it hangs </summary>
        public Vector3 Meet(Vector3 from) { var back = from - Rest; back.y = 0f; return Rest + back.normalized * 0.15f + Vector3.down * Reach; }
        public float Angle => Vector3.Angle(Vector3.down, Hands - Pivot);

        public void Still() { Held = false; Hands = Rest; Speed = Vector3.zero; float down = 0f; for (int i = 0; i < Points.Length; i++) { Points[i] = old[i] = Pivot + Vector3.down * down; down += Part(i); } }

        // Thirteen links down to where the hands go, so that the chain passes through them, one to the lower hand and two for the free end
        const int Held13 = 13;
        const float Lower = 0.24f;
        float Part(int i) => i < Held13 ? Length / Held13 : i == Held13 ? Lower : (Tail - Lower) / (Points.Length - 2 - Held13);

        /// <summary> Only the speed along the swing survives the grab: the visible jerk </summary>
        public void Grab(Vector3 hands, Vector3 speed)
        {
            var out_ = (hands - Pivot).normalized; Hands = Pivot + out_ * Length; Speed = speed - out_ * Vector3.Dot(speed, out_); Held = true;
        }

        public void Step(float dt, bool pump)
        {
            var down = Vector3.down * Jump.Gravity;
            if (Held)
            {
                // Position and speed both held to the sphere (RATTLE), so no energy drifts away
                var r = Hands - Pivot;
                var free = r + Speed * dt + down * (0.5f * dt * dt);
                float b = Vector3.Dot(free, r), c = free.sqrMagnitude - Length * Length, a = r.sqrMagnitude, disc = Mathf.Max(0f, b * b - a * c);
                var next = free - r * (c / (b + Mathf.Sqrt(disc)));
                var half = (next - r) / dt; var v = half + down * (0.5f * dt); v -= next * (Vector3.Dot(v, next) / next.sqrMagnitude);
                v *= 1f - Damping * dt;
                float s = v.magnitude, height = next.y + Length, most = Length * (1f - Mathf.Cos(Widest * Mathf.Deg2Rad));
                if (pump && s > 0.05f && -next.y > Length * 0.75f) v *= (s + Pump * dt) / s;
                float room = Mathf.Max(0f, 2f * Jump.Gravity * (most - height)); if (v.sqrMagnitude > room) v *= Mathf.Sqrt(room / v.sqrMagnitude);
                Hands = Pivot + next; Speed = v;
            }
            Chain(dt);
        }

        void Chain(float dt)
        {
            int n = Points.Length, held = Held13;
            // The free end is heavily damped: it must not whip about
            for (int i = 1; i < n; i++) { var p = Points[i]; Points[i] += (p - old[i]) * (i > held ? 0.9f : 0.99f) + Vector3.down * (Jump.Gravity * dt * dt); old[i] = p; }
            for (int pass = 0; pass < 8; pass++)
            {
                Points[0] = Pivot; if (Held) { Points[held] = Hands; Points[held + 1] = Hands + (Hands - Pivot).normalized * Lower; }
                for (int i = 0; i < n - 1; i++)
                {
                    var d = Points[i + 1] - Points[i]; float l = d.magnitude, part = Part(i); if (l < 1e-5f) continue; var fix = d * ((l - part) / l);
                    bool a = i == 0 || Held && (i == held || i == held + 1), b = Held && (i + 1 == held || i + 1 == held + 1); if (a && b) continue;
                    if (a) Points[i + 1] -= fix; else if (b) Points[i] += fix; else { Points[i] += fix * 0.5f; Points[i + 1] -= fix * 0.5f; }
                }
            }
        }

        readonly List<Node> near = new List<Node>(); readonly List<(float, Node, float)> tries = new List<(float, Node, float)>();

        /// <summary> The landing that needs least help from here, ahead of the swing (or where the stick points) </summary>
        public bool LetGo(World w, Graph g, Vector3 wish, out Node goal, out Arc arc, out float help)
        {
            goal = null; arc = default; help = 99f; var feet = Hands + Vector3.down * Reach; var flat = new Vector3(Speed.x, 0f, Speed.z); if (flat.magnitude < 0.5f) return false;
            tries.Clear(); g.Around(feet, 10f, near);
            foreach (var n in near)
            {
                if (n.Rope != null || n.Gone || !(n.Floor || n.Hang)) continue;
                var d = n.Feet - feet; var across = new Vector3(d.x, 0f, d.z); if (across.magnitude < 2f || Vector3.Dot(across, flat) <= 0f || wish != Vector3.zero && Vector3.Dot(across.normalized, wish) < 0.5f) continue;
                float root = Speed.y * Speed.y - 2f * Jump.Gravity * d.y; if (root < 0f) continue;
                float t = (Speed.y + Mathf.Sqrt(root)) / Jump.Gravity; if (t < 0.2f) continue;
                float need = (across / t - flat).magnitude; if (need > Help * 2f) continue;
                tries.Add((need + (n.Floor ? 0f : 0.3f), n, t));
            }
            tries.Sort((a, b) => a.Item1.CompareTo(b.Item1));
            for (int i = 0; i < tries.Count && i < 6; i++)
            {
                var (_, n, t) = tries[i]; var d = n.Feet - feet; var a = new Arc { From = feet, Time = t, Speed = new Vector3(d.x / t, Speed.y, d.z / t) };
                if (!Jump.Clear(w, a)) continue;
                a.Good = true; goal = n; arc = a; help = (new Vector3(d.x, 0f, d.z) / t - flat).magnitude; return true;
            }
            return false;
        }
    }
}

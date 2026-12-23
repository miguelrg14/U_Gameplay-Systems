// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Gameplay.Parkour
{
    public enum Role { Rock, Trim, Slab, Prop }

    /// <summary> An oriented box of stone </summary>
    public sealed class Stone
    {
        public string Name; public Vector3 At, Half; public Quaternion Rot = Quaternion.identity; public Role Role;
        public bool NoFloor, Crumbles, Gone; public float Touched = -1f; public int Version;
        public Vector3 Home, Min, Max; internal bool Turned; internal Quaternion Inv = Quaternion.identity; internal List<long> Cells = new List<long>(); internal int Seen;

        public Vector3 Local(Vector3 p) => Turned ? Inv * (p - At) : p - At;
        public Vector3 Out(Vector3 local) => Turned ? Rot * local : local;

        /// <summary> Distance from a point to the box, zero inside </summary>
        public float Distance(Vector3 p)
        {
            var q = Local(p); float x = Mathf.Max(Mathf.Abs(q.x) - Half.x, 0f), y = Mathf.Max(Mathf.Abs(q.y) - Half.y, 0f), z = Mathf.Max(Mathf.Abs(q.z) - Half.z, 0f);
            return Mathf.Sqrt(x * x + y * y + z * z);
        }

        internal void Bound()
        {
            Turned = Mathf.Abs(Rot.w) < 0.99999f; Inv = new Quaternion(-Rot.x, -Rot.y, -Rot.z, Rot.w); var r = Vector3.zero;
            for (int i = 0; i < 3; i++) { var a = Vector3.zero; a[i] = Half[i]; a = Rot * a; r += new Vector3(Mathf.Abs(a.x), Mathf.Abs(a.y), Mathf.Abs(a.z)); }
            Min = At - r; Max = At + r;
        }
    }

    public struct Hit { public float Distance; public Vector3 Point, Normal; public Stone Stone; }

    /// <summary> The stones of a level, found by a hash of 2 m cells on the ground plane </summary>
    public sealed class World
    {
        public const float Cell = 2f;
        public readonly List<Stone> Stones = new List<Stone>();
        readonly Dictionary<long, List<Stone>> cells = new Dictionary<long, List<Stone>>();
        public float Time; int stamp;

        static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;
        static int In(float v) => Mathf.FloorToInt(v / Cell);

        public Stone Box(string name, Vector3 min, Vector3 max, Role role) => Add(new Stone { Name = name, At = (min + max) * 0.5f, Half = (max - min) * 0.5f, Role = role });

        public Stone Add(Stone s) { s.Home = s.At; s.Bound(); Stones.Add(s); Insert(s); return s; }
        public void Take(Stone s) { Remove(s); Stones.Remove(s); }

        void Insert(Stone s)
        {
            for (int x = In(s.Min.x); x <= In(s.Max.x); x++) for (int z = In(s.Min.z); z <= In(s.Max.z); z++)
            { long k = Key(x, z); if (!cells.TryGetValue(k, out var l)) cells[k] = l = new List<Stone>(); l.Add(s); s.Cells.Add(k); }
        }

        void Remove(Stone s) { foreach (var k in s.Cells) cells[k].Remove(s); s.Cells.Clear(); }

        /// <summary> Solid stones whose cells touch a rectangle of the ground, each once </summary>
        List<Stone> Near(float x0, float x1, float z0, float z1, List<Stone> into)
        {
            into.Clear(); stamp++;
            for (int x = In(x0); x <= In(x1); x++) for (int z = In(z0); z <= In(z1); z++)
                if (cells.TryGetValue(Key(x, z), out var l)) for (int i = 0; i < l.Count; i++) if (l[i].Seen != stamp) { l[i].Seen = stamp; into.Add(l[i]); }
            return into;
        }

        public float Distance(Vector3 p, out Stone s, Stone but = null)
        {
            float best = float.MaxValue; s = null;
            foreach (var t in Stones) { if (t == but || t.Gone) continue; float d = t.Distance(p); if (d < best) { best = d; s = t; } }
            return best;
        }

        /// <summary> True when a sphere enters any stone </summary>
        public bool Touches(Vector3 p, float r, Stone but = null)
        {
            for (int x = In(p.x - r), x1 = In(p.x + r); x <= x1; x++)
                for (int z = In(p.z - r), z1 = In(p.z + r); z <= z1; z++)
                {
                    if (!cells.TryGetValue(Key(x, z), out var l)) continue;
                    for (int i = 0; i < l.Count; i++)
                    {
                        var s = l[i]; if (s == but || p.y - r >= s.Max.y || p.y + r <= s.Min.y || p.x - r >= s.Max.x || p.x + r <= s.Min.x || p.z - r >= s.Max.z || p.z + r <= s.Min.z) continue;
                        if (s.Distance(p) < r - 1e-4f) return true;
                    }
                }
            return false;
        }

        readonly List<Stone> found = new List<Stone>();

        public bool Ray(Vector3 from, Vector3 dir, float far, out Hit hit, Stone but = null)
        {
            dir.Normalize(); hit = new Hit { Distance = far }; var to = from + dir * far;
            foreach (var s in Near(Mathf.Min(from.x, to.x), Mathf.Max(from.x, to.x), Mathf.Min(from.z, to.z), Mathf.Max(from.z, to.z), found))
            {
                if (s == but) continue;
                var o = s.Local(from); var d = s.Turned ? s.Inv * dir : dir; float near = 0f, end = hit.Distance; int axis = -1; float side = 0f; bool miss = false;
                for (int i = 0; i < 3 && !miss; i++)
                {
                    if (Mathf.Abs(d[i]) < 1e-8f) { miss = Mathf.Abs(o[i]) > s.Half[i]; continue; }
                    float a = (-s.Half[i] - o[i]) / d[i], b = (s.Half[i] - o[i]) / d[i]; if (a > b) { var t = a; a = b; b = t; }
                    if (a > near) { near = a; axis = i; side = d[i] > 0f ? -1f : 1f; }
                    end = Mathf.Min(end, b); miss = near > end;
                }
                if (miss || axis < 0 || near >= hit.Distance) continue;
                var n = Vector3.zero; n[axis] = side; hit = new Hit { Distance = near, Point = from + dir * near, Normal = s.Out(n), Stone = s };
            }
            return hit.Stone != null;
        }

        /// <summary> True when no stone's bounds enter the box </summary>
        public bool Empty(Vector3 min, Vector3 max)
        {
            foreach (var s in Near(min.x, max.x, min.z, max.z, found))
                if (s.Min.x < max.x && s.Max.x > min.x && s.Min.y < max.y && s.Max.y > min.y && s.Min.z < max.z && s.Max.z > min.z) return false;
            return true;
        }

        /// <summary> Highest top under the feet (within r of them), between feet - down and feet + up </summary>
        public bool Floor(Vector3 feet, float r, float up, float down, out float y, out Stone ground)
        {
            y = float.MinValue; ground = null;
            foreach (var s in Near(feet.x - r, feet.x + r, feet.z - r, feet.z + r, found))
            {
                float top = s.Turned ? s.At.y + s.Half.y : s.Max.y; if (top < feet.y - down || top > feet.y + up || top <= y) continue;
                var q = s.Local(new Vector3(feet.x, s.At.y, feet.z)); float dx = Mathf.Max(Mathf.Abs(q.x) - s.Half.x, 0f), dz = Mathf.Max(Mathf.Abs(q.z) - s.Half.z, 0f);
                if (dx * dx + dz * dz <= r * r) { y = top; ground = s; }
            }
            return ground != null;
        }

        /// <summary> Pushes a standing body (a cylinder above the step height) out of the walls; returns the new feet </summary>
        public Vector3 Push(Vector3 feet, float r, out Vector3 normal, float low = 0.36f, float high = 1.75f)
        {
            normal = Vector3.zero;
            for (int pass = 0; pass < 4; pass++)
            {
                bool moved = false;
                foreach (var s in Near(feet.x - r, feet.x + r, feet.z - r, feet.z + r, found))
                {
                    if (s.Max.y <= feet.y + low + 1e-3f || s.Min.y >= feet.y + high) continue;
                    var q = s.Local(new Vector3(feet.x, Mathf.Clamp(feet.y + low, s.Min.y, s.Max.y), feet.z));
                    var c = new Vector3(Mathf.Clamp(q.x, -s.Half.x, s.Half.x), q.y, Mathf.Clamp(q.z, -s.Half.z, s.Half.z)); var away = q - c; away.y = 0f; float d = away.magnitude;
                    if (d >= r - 1e-4f) continue;
                    if (d > 1e-5f) away *= (r - d) / d;
                    else { float x = s.Half.x - Mathf.Abs(q.x), z = s.Half.z - Mathf.Abs(q.z); away = x < z ? new Vector3((q.x < 0f ? -1f : 1f) * (x + r), 0f, 0f) : new Vector3(0f, 0f, (q.z < 0f ? -1f : 1f) * (z + r)); }
                    var push = s.Out(away); push.y = 0f; feet += push; normal = push.normalized; moved = true;
                }
                if (!moved) break;
            }
            return feet;
        }

        /// <summary> A body standing or flying: three spheres </summary>
        public bool BodyHits(Vector3 feet, float r = 0.22f) => Touches(feet + Vector3.up * 0.32f, r) || Touches(feet + Vector3.up * 0.9f, r) || Touches(feet + Vector3.up * 1.45f, r);

        /// <summary> A body hanging with its face to a wall whose normal is n: thin legs, or a cornice would stop every ledge above </summary>
        public bool HangHits(Vector3 feet, Vector3 n) => Touches(feet + Vector3.up * 1.42f + n * 0.05f, 0.22f) || Touches(feet + Vector3.up * 0.95f + n * 0.06f, 0.2f) || Touches(feet + Vector3.up * 0.35f + n * 0.1f, 0.1f);

        // ───────────────────────────── Stones that go ─────────────────────────────

        public readonly List<Stone> Loose = new List<Stone>();
        public const float SlabDelay = 0.45f, CrumbleDelay = 2.6f, CrumbleBack = 6f;

        public void Touch(Stone s) { if (s != null && s.Touched < 0f && (s.Role == Role.Slab || s.Crumbles)) { s.Touched = Time; Loose.Add(s); } }

        public void Step(float dt)
        {
            Time += dt;
            for (int i = Loose.Count - 1; i >= 0; i--)
            {
                var s = Loose[i]; float delay = s.Crumbles ? CrumbleDelay : SlabDelay, age = Time - s.Touched - delay; if (age < 0f) continue;
                if (s.Crumbles && age > CrumbleBack) { Back(s); Loose.RemoveAt(i); continue; }
                if (!s.Gone) { s.Gone = true; Remove(s); }
                float fall = Mathf.Min(age, 2.5f), tilt = fall * 0.7f; s.At = s.Home + Vector3.down * (8f * fall * fall); s.Rot = new Quaternion(Mathf.Sin(tilt) * 0.6f, 0f, Mathf.Sin(tilt) * 0.8f, Mathf.Cos(tilt)); s.Version++;
            }
        }

        void Back(Stone s) { if (!s.Gone) Remove(s); s.Gone = false; s.Touched = -1f; s.At = s.Home; s.Rot = Quaternion.identity; s.Version++; s.Bound(); Insert(s); }

        /// <summary> All stones back where they were </summary>
        public void Restore() { foreach (var s in Loose) Back(s); Loose.Clear(); }
    }
}

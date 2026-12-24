// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;

namespace Gameplay.Cameras
{
    /// <summary> Wall: stops camera, sight and feet. Small: a thing that fades. Post: thin and upright, fades too </summary>
    public enum Kind { Wall, Small, Post }

    public struct Solid { public Vector3 Min, Max; public Kind Kind; public Color Colour; public string Tag; }

    /// <summary> A box of the level that asks for a camera while the courier is in it </summary>
    public struct Zone { public Vector3 Min, Max; public Cam Cam; public int Priority; public bool Holds(Vector3 p, float margin) => p.x > Min.x - margin && p.x < Max.x + margin && p.y > Min.y - margin && p.y < Max.y + margin && p.z > Min.z - margin && p.z < Max.z + margin; }

    /// <summary> The night market: boxes and posts, its own casts, and where each camera is wanted </summary>
    public sealed class Stage
    {
        public readonly List<Solid> Solids = new List<Solid>(); public readonly List<Zone> Zones = new List<Zone>(); public readonly List<Vector3> Lamps = new List<Vector3>();

        public void Box(float x0, float x1, float y0, float y1, float z0, float z1, Color colour, Kind kind = Kind.Wall, string tag = "")
            => Solids.Add(new Solid { Min = new Vector3(x0, y0, z0), Max = new Vector3(x1, y1, z1), Kind = kind, Colour = colour, Tag = tag });

        /// <summary> Where a ball of this radius going from here first meets a wall, or the whole length </summary>
        public float Cast(Vector3 from, Vector3 dir, float length, float radius, bool everything = false)
        {
            float best = length;
            if (dir.y < -1e-5f) { float t = (radius - from.y) / dir.y; if (t >= 0f && t < best) best = t; }
            for (int i = 0; i < Solids.Count; i++)
            {
                var s = Solids[i]; if (!everything && s.Kind != Kind.Wall) continue;
                float near = 0f, far = best; bool miss = false;
                for (int a = 0; a < 3; a++)
                {
                    float o = from[a], d = dir[a], lo = s.Min[a] - radius, hi = s.Max[a] + radius;
                    if (Mathf.Abs(d) < 1e-7f) { if (o <= lo || o >= hi) { miss = true; break; } continue; }
                    float t0 = (lo - o) / d, t1 = (hi - o) / d; if (t0 > t1) { float k = t0; t0 = t1; t1 = k; }
                    if (t0 > near) near = t0; if (t1 < far) far = t1; if (near > far) { miss = true; break; }
                }
                if (!miss && near < best) best = near;
            }
            return best;
        }

        /// <summary> No wall between the two points </summary>
        public bool Sees(Vector3 a, Vector3 b) { var d = b - a; float l = d.magnitude; return l < 1e-4f || Cast(a, d / l, l, 0f) >= l - 1e-3f; }

        public bool Inside(Vector3 p, float radius)
        {
            if (p.y < radius) return true;
            for (int i = 0; i < Solids.Count; i++)
            {
                var s = Solids[i]; if (s.Kind != Kind.Wall) continue;
                if (p.x > s.Min.x - radius && p.x < s.Max.x + radius && p.y > s.Min.y - radius && p.y < s.Max.y + radius && p.z > s.Min.z - radius && p.z < s.Max.z + radius) return true;
            }
            return false;
        }

        /// <summary> The highest floor under a point that can be stepped on from that height </summary>
        public float Ground(float x, float z, float from)
        {
            float top = 0f;
            for (int i = 0; i < Solids.Count; i++)
            {
                var s = Solids[i];
                if (s.Kind == Kind.Wall && x >= s.Min.x && x <= s.Max.x && z >= s.Min.z && z <= s.Max.z && s.Max.y <= from + 0.45f && s.Max.y > top) top = s.Max.y;
            }
            return top;
        }

        /// <summary> Moves a walker and pushes it out of whatever it ran into </summary>
        public Vector3 Walk(Vector3 feet, Vector3 step, float radius)
        {
            var p = feet + step;
            for (int pass = 0; pass < 3; pass++)
                for (int i = 0; i < Solids.Count; i++)
                {
                    var s = Solids[i];
                    if (s.Max.y <= feet.y + 0.45f || s.Min.y >= feet.y + 1.7f) continue;
                    float cx = Mathf.Clamp(p.x, s.Min.x, s.Max.x), cz = Mathf.Clamp(p.z, s.Min.z, s.Max.z), dx = p.x - cx, dz = p.z - cz, d2 = dx * dx + dz * dz;
                    if (d2 >= radius * radius) continue;
                    if (d2 > 1e-8f) { float d = Mathf.Sqrt(d2); p.x = cx + dx / d * radius; p.z = cz + dz / d * radius; }
                    else
                    {
                        float l = p.x - s.Min.x + radius, r = s.Max.x + radius - p.x, b = p.z - s.Min.z + radius, f = s.Max.z + radius - p.z, m = Mathf.Min(Mathf.Min(l, r), Mathf.Min(b, f));
                        if (m == l) p.x -= l; else if (m == r) p.x += r; else if (m == b) p.z -= b; else p.z += f;
                    }
                }
            p.y = Ground(p.x, p.z, feet.y);
            return p;
        }

        static Color C(int r, int g, int b) => new Color32((byte)r, (byte)g, (byte)b, 255);
        public static readonly Color Brick = C(150, 92, 74), Plaster = C(186, 160, 128), Stone = C(128, 120, 116), Wood = C(128, 84, 52), Dark = C(78, 62, 58), Red = C(172, 54, 48), Blue = C(52, 96, 128), Green = C(64, 118, 84), Gold = C(214, 160, 66);

        void Post(float x, float z, float y, float high) => Box(x - 0.06f, x + 0.06f, y, y + high, z - 0.06f, z + 0.06f, Dark, Kind.Post, "post");
        void Want(Cam cam, int priority, float x0, float x1, float y0, float y1, float z0, float z1) => Zones.Add(new Zone { Cam = cam, Priority = priority, Min = new Vector3(x0, y0, z0), Max = new Vector3(x1, y1, z1) });

        public static Stage Market()
        {
            var s = new Stage();
            // The wall all round
            s.Box(-12.6f, 12.6f, 0f, 4.4f, -10.6f, -10f, Brick, tag: "outer"); s.Box(-12.6f, 12.6f, 0f, 4.4f, 10f, 10.6f, Brick, tag: "outer");
            s.Box(-12.6f, -12f, 0f, 4.4f, -10f, 10f, Brick, tag: "outer"); s.Box(12f, 12.6f, 0f, 4.4f, -10f, 10f, Brick, tag: "outer");
            // Two houses with an alley between them, covered for a stretch
            s.Box(3f, 7.4f, 0f, 3.2f, -2f, 4f, Plaster, tag: "house"); s.Box(9.4f, 12f, 0f, 3.2f, -4f, 4f, Plaster, tag: "house");
            s.Box(7.4f, 9.4f, 2.7f, 3.2f, 0f, 3f, Wood, tag: "roof");
            s.Box(3f, 8f, 0f, 3f, 8.2f, 10f, Plaster, tag: "house");
            // The terrace and the two stairs
            s.Box(-12f, 3f, 0f, 2.4f, 5f, 10f, Stone, tag: "terrace");
            for (int i = 0; i < 12; i++)
            {
                s.Box(8f - (i + 1) * 5f / 12f, 8f - i * 5f / 12f, 0f, 0.2f * (i + 1), 6f, 8.2f, Stone, tag: "step");
                if (i < 11) s.Box(-11.8f, -10f, 0f, 2.4f - 0.2f * (i + 1), 5f - (i + 1) * 5f / 12f, 5f - i * 5f / 12f, Stone, tag: "step");
            }
            // The tea room: low walls with two doors, open to the sky
            s.Box(-7.6f, -7.4f, 0f, 2.3f, -5f, -3.6f, Wood, tag: "tea"); s.Box(-7.6f, -7.4f, 0f, 2.3f, -1.9f, -0.2f, Wood, tag: "tea");
            s.Box(-12f, -10.2f, 0f, 2.3f, -5.2f, -5f, Wood, tag: "tea"); s.Box(-8.4f, -7.4f, 0f, 2.3f, -5.2f, -5f, Wood, tag: "tea");
            s.Box(-11.6f, -10.9f, 0f, 0.45f, -3.4f, -2.4f, Red, Kind.Small, "table");
            // Stalls: a counter, two posts and a cloth overhead
            s.Stall(-4.2f, -4.7f, Blue); s.Stall(-0.4f, -3.9f, Red); s.Stall(-4.6f, -0.6f, Green); s.Stall(0.2f, 0.4f, Gold);
            // Crates and jars
            s.Box(-6.3f, -5.7f, 0f, 0.6f, -9.9f, -9.3f, Wood, Kind.Small, "crate"); s.Box(1.6f, 2.3f, 0f, 0.7f, -3.6f, -2.9f, Wood, Kind.Small, "crate");
            s.Box(7.45f, 7.95f, 0f, 0.5f, -1.4f, -0.9f, Wood, Kind.Small, "crate"); s.Box(-1.8f, -1.2f, 2.4f, 3f, 9.3f, 9.9f, Wood, Kind.Small, "crate");
            // Posts that hold the lamps in the yard, and the rail of the gallery
            s.Post(-6f, -5.2f, 0f, 3.2f); s.Post(-2.2f, -8.2f, 0f, 3.2f); s.Post(2.4f, -8.6f, 0f, 3.2f); s.Post(1.8f, -1f, 0f, 3.2f); s.Post(-7f, 2.4f, 0f, 3.2f);
            for (float x = -9.6f; x < 3f; x += 1.55f) s.Post(x, 5.12f, 2.4f, 1f);
            s.Box(-10f, 2.95f, 3.3f, 3.38f, 5.06f, 5.18f, Dark, Kind.Small, "rail");
            float[] lamps = { -6f,3.1f,-5.2f, -2.2f,3.1f,-8.2f, 2.4f,3.1f,-8.6f, 1.8f,3.1f,-1f, -7f,3.1f,2.4f, -4.2f,2.1f,-4.8f, -0.4f,2.1f,-4f, -4.6f,2.1f,-0.7f, 0.2f,2.1f,0.3f,
                5f,2.7f,-3f, 8.4f,2.45f,0.6f, 8.4f,2.45f,2.4f, 8.4f,3f,-3.4f, 9.2f,2.6f,7f, 3.2f,3.8f,8.4f, -1f,4.2f,8.6f, -6f,4f,8.6f, -10.6f,4f,8.6f, -9.8f,2f,-2.8f, -10.9f,3f,1.2f, 8f,2.9f,-8.8f, -10f,2.8f,-8.6f };
            for (int i = 0; i + 2 < lamps.Length; i += 3) s.Lamps.Add(new Vector3(lamps[i], lamps[i + 1], lamps[i + 2]));

            s.Want(Cam.Follow, 1, -5.6f, -2f, -1f, 2f, -9.5f, -5.5f);
            s.Want(Cam.Group, 2, -2f, 1.6f, -1f, 2f, -8.6f, -4.4f);
            s.Want(Cam.Lock, 2, 2.2f, 7.2f, -1f, 2f, -9.8f, -3.4f);
            s.Want(Cam.First, 2, 7.4f, 9.4f, -1f, 2f, -0.2f, 3.2f);
            s.Want(Cam.Rail, 2, 2.6f, 8.3f, -1f, 4f, 5.6f, 8.3f);
            s.Want(Cam.Top, 2, -3f, 2.6f, 2f, 4f, 5f, 10f);
            s.Want(Cam.Side, 2, -12f, -3f, 2f, 4f, 5f, 10f);
            s.Want(Cam.Fixed, 2, -12f, -7.6f, -1f, 1.2f, -5f, -0.6f);
            return s;
        }

        void Stall(float x, float z, Color cloth)
        {
            Box(x - 1f, x + 1f, 0f, 0.95f, z - 0.3f, z + 0.3f, Wood, Kind.Small, "counter");
            Post(x - 1.1f, z + 0.5f, 0f, 2.4f); Post(x + 1.1f, z + 0.5f, 0f, 2.4f);
            Box(x - 1.25f, x + 1.25f, 2.4f, 2.5f, z - 0.3f, z + 0.9f, cloth, Kind.Small, "awning");
        }
    }
}

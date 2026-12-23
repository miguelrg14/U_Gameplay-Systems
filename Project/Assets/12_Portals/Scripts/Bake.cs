// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace Gameplay.Portals
{
    /// <summary> The faces of every block that somebody can see, in one mesh for each hall, and a picture with the light that reaches them </summary>
    public sealed class Bake : IDisposable
    {
        const float Fine = 4.5f; const int Side = 512;
        sealed class Face { public int Block, Axis, Hall, X, Y, W, H; public float Sign; public Vector3 Corner, U, V, Normal; }

        public readonly Mesh[] Meshes; public readonly Texture2D Light; readonly House house; readonly List<Face> faces = new List<Face>(); readonly Color32[] pixels; readonly Block[][] near; int next; public bool Done => next >= faces.Count; public int Faces => faces.Count;

        public Bake(House house)
        {
            this.house = house; Meshes = new Mesh[house.Halls.Count]; near = new Block[Meshes.Length][]; for (int h = 0; h < near.Length; h++) { var l = house.Blocks.FindAll(b => b.Hall == h); l.RemoveRange(0, 6); near[h] = l.ToArray(); } // the first six are the hull, which never hides one of its walls from another
            for (int i = 0; i < house.Blocks.Count; i++)
            {
                var b = house.Blocks[i]; var hall = house.Halls[b.Hall]; for (int axis = 0; axis < 3; axis++) for (int s = -1; s <= 1; s += 2)
                {
                    var lo = Vector3.Max(b.Min, hall.Min); var hi = Vector3.Min(b.Max, hall.Max); float at = s > 0 ? b.Max[axis] : b.Min[axis]; if (at <= hall.Min[axis] - 1e-4f || at >= hall.Max[axis] + 1e-4f || s < 0 && at <= hall.Min[axis] + 1e-4f || s > 0 && at >= hall.Max[axis] - 1e-4f) continue;
                    int u = (axis + 1) % 3, v = (axis + 2) % 3; if (hi[u] - lo[u] < 1e-4f || hi[v] - lo[v] < 1e-4f) continue; var c = Vector3.zero; c[axis] = at; c[u] = lo[u]; c[v] = lo[v]; var U = Vector3.zero; U[u] = hi[u] - lo[u]; var V = Vector3.zero; V[v] = hi[v] - lo[v]; var n = Vector3.zero; n[axis] = s;
                    faces.Add(new Face { Block = i, Axis = axis, Hall = b.Hall, Sign = s, Corner = c, U = U, V = V, Normal = n, W = Mathf.Clamp(Mathf.CeilToInt(U.magnitude * Fine) + 1, 2, Side / 2), H = Mathf.Clamp(Mathf.CeilToInt(V.magnitude * Fine) + 1, 2, Side / 2) });
                }
            }
            var order = new List<Face>(faces); order.Sort((a, b) => b.H.CompareTo(a.H)); int x = 0, y = 0, row = 0; foreach (var f in order) { if (x + f.W + 2 > Side) { x = 0; y += row; row = 0; } f.X = x + 1; f.Y = y + 1; x += f.W + 2; row = Mathf.Max(row, f.H + 2); } if (y + row > Side) UnityEngine.Debug.LogError("The light does not fit: " + (y + row));
            pixels = new Color32[Side * Side]; for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(70, 200, 0, 255); Light = new Texture2D(Side, Side, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave }; Light.SetPixels32(pixels); Light.Apply(false);
            for (int h = 0; h < Meshes.Length; h++)
            {
                var p = new List<Vector3>(); var n = new List<Vector3>(); var c = new List<Color>(); var uv = new List<Vector2>(); var k = new List<Vector2>(); var t = new List<int>();
                foreach (var f in faces) { if (f.Hall != h) continue; var b = house.Blocks[f.Block]; int at = p.Count; for (int q = 0; q < 4; q++) { int a = q == 1 || q == 2 ? 1 : 0, o = q > 1 ? 1 : 0; p.Add(f.Corner + f.U * a + f.V * o); n.Add(f.Normal); c.Add(b.Color.linear); uv.Add(new Vector2((f.X + 0.5f + a * (f.W - 1)) / Side, (f.Y + 0.5f + o * (f.H - 1)) / Side)); k.Add(new Vector2((float)b.Stuff, 0f)); } t.AddRange(f.Sign > 0f ? new[] { at, at + 1, at + 2, at, at + 2, at + 3 } : new[] { at, at + 2, at + 1, at, at + 3, at + 2 }); }
                var m = Meshes[h] = new Mesh { hideFlags = HideFlags.HideAndDontSave, indexFormat = IndexFormat.UInt32 }; m.SetVertices(p); m.SetNormals(n); m.SetColors(c); m.SetUVs(0, uv); m.SetUVs(1, k); m.SetTriangles(t, 0); m.RecalculateBounds();
            }
        }

        public void Dispose() { foreach (var m in Meshes) UnityEngine.Object.Destroy(m); UnityEngine.Object.Destroy(Light); }

        /// <summary> Works for a while. In a browser there is one thread and it goes on in the next frames </summary>
        public void Work(float milliseconds)
        {
            if (Done) return; var watch = Stopwatch.StartNew(); if (Application.platform != RuntimePlatform.WebGLPlayer) { Parallel.For(next, faces.Count, i => Lit(faces[i])); next = faces.Count; } else while (!Done && watch.Elapsed.TotalMilliseconds < milliseconds) Lit(faces[next++]); Light.SetPixels32(pixels); Light.Apply(false);
        }

        void Lit(Face f)
        {
            var hall = house.Halls[f.Hall]; var blocks = near[f.Hall]; var random = new System.Random(f.X * 977 + f.Y); var side = f.U.normalized; var tall = f.V.normalized; var raw = new Vector2[f.W * f.H];
            for (int y = 0; y < f.H; y++) for (int x = 0; x < f.W; x++)
            {
                var p = f.Corner + f.U * Mathf.Clamp(x / (f.W - 1f), 0.004f, 0.996f) + f.V * Mathf.Clamp(y / (f.H - 1f), 0.004f, 0.996f) + f.Normal * 0.012f; float direct = 0f, open = 0f; const int per = 5, round = 14;
                foreach (var l in hall.Lamps) { float half = Mathf.Sqrt(l.w) * 0.5f, got = 0f; for (int k = 0; k < per; k++) { var to = new Vector3(l.x + ((k % 2 + (float)random.NextDouble()) - 1f) * half, l.y - 0.02f, l.z + ((k / 2 % 2 + (float)random.NextDouble()) - 1f) * half) - p; float d = to.magnitude; if (d < 0.05f) { got += 0.6f; continue; } to /= d; float cos = Vector3.Dot(to, f.Normal); if (cos <= 0f || to.y <= 0f) continue; if (!Hidden(blocks, p, to, d - 0.03f)) got += cos * to.y / (d * d + 0.2f); } direct += got / per * l.w; }
                for (int k = 0; k < round; k++) { float a = (k + (float)random.NextDouble()) * 2.39996f, z = (k + 0.5f) / round, r = Mathf.Sqrt(z); var d = (side * (Mathf.Cos(a) * r) + tall * (Mathf.Sin(a) * r) + f.Normal * Mathf.Sqrt(1f - z)).normalized; float t = 1.8f; for (int q = 0; q < 3; q++) if (Mathf.Abs(d[q]) > 1e-5f) t = Mathf.Min(t, ((d[q] > 0f ? hall.Max[q] : hall.Min[q]) - p[q]) / d[q]); t = Mathf.Max(0f, Nearest(blocks, p, d, t)); open += t / 1.8f; }
                raw[y * f.W + x] = new Vector2(direct * 1.75f, 0.25f + 0.75f * open / round);
            }
            for (int y = -1; y <= f.H; y++) for (int x = -1; x <= f.W; x++)
            {
                Vector2 s = Vector2.zero; float w = 0f; for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++) { int a = Mathf.Clamp(x, 0, f.W - 1) + i, b = Mathf.Clamp(y, 0, f.H - 1) + j; if (a < 0 || b < 0 || a >= f.W || b >= f.H) continue; float k = i == 0 && j == 0 ? 2f : 1f; s += raw[b * f.W + a] * k; w += k; } s /= w;
                pixels[(f.Y + y) * Side + f.X + x] = new Color32((byte)(Mathf.Clamp01(s.x / 2.2f) * 255f), (byte)(Mathf.Clamp01(s.y) * 255f), 0, 255);
            }
        }

        static bool Hidden(Block[] blocks, Vector3 o, Vector3 d, float far) { foreach (var b in blocks) if (b.Stuff != Stuff.Lamp && Meets(b, o, d, far, out _)) return true; return false; }
        static float Nearest(Block[] blocks, Vector3 o, Vector3 d, float far) { foreach (var b in blocks) if (b.Stuff != Stuff.Lamp && Meets(b, o, d, far, out float t)) far = t; return far; }
        static bool Meets(in Block b, Vector3 o, Vector3 d, float far, out float near)
        {
            near = 0f; float x = 1f / (d.x == 0f ? 1e-9f : d.x), y = 1f / (d.y == 0f ? 1e-9f : d.y), z = 1f / (d.z == 0f ? 1e-9f : d.z); float a = (b.Min.x - o.x) * x, c = (b.Max.x - o.x) * x, lo = a < c ? a : c, hi = a < c ? c : a; a = (b.Min.y - o.y) * y; c = (b.Max.y - o.y) * y; if (a > c) (a, c) = (c, a); if (a > lo) lo = a; if (c < hi) hi = c; a = (b.Min.z - o.z) * z; c = (b.Max.z - o.z) * z; if (a > c) (a, c) = (c, a); if (a > lo) lo = a; if (c < hi) hi = c; near = lo > 0f ? lo : 0f; return hi >= near && near < far && hi > 1e-4f;
        }
    }
}

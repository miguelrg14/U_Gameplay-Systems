// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Gameplay.Parkour
{
    /// <summary>
    ///     Triangles being gathered. Colour alpha is how open a point is to the sky; Uv means moss and courses of blocks for stone,
    ///     sway in the wind and a number of its own for leaves and cloth
    /// </summary>
    public sealed class Pile
    {
        public readonly List<Vector3> Points = new List<Vector3>(), Normals = new List<Vector3>();
        public readonly List<Color> Colours = new List<Color>(); public readonly List<Vector2> Uv = new List<Vector2>(); public readonly List<int> Faces = new List<int>();
        public int Triangles => Faces.Count / 3;

        public int Point(Vector3 p, Vector3 n, Color c, Vector2 uv) { Points.Add(p); Normals.Add(n); Colours.Add(c); Uv.Add(uv); return Points.Count - 1; }

        /// <summary> A triangle turned so that it looks the way its normals do </summary>
        public void Tri(int a, int b, int c)
        {
            if (Vector3.Dot(Vector3.Cross(Points[b] - Points[a], Points[c] - Points[a]), Normals[a] + Normals[b] + Normals[c]) < 0f) (b, c) = (c, b);
            Faces.Add(a); Faces.Add(b); Faces.Add(c);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Color colour, Vector2 uv)
        {
            int k = Point(a, n, colour, uv); Point(b, n, colour, uv); Point(c, n, colour, uv); Point(d, n, colour, uv); Tri(k, k + 1, k + 2); Tri(k, k + 2, k + 3);
        }

        /// <summary> A plain box, for dressing </summary>
        public void Block(Vector3 at, Vector3 half, Quaternion turn, Color colour, float moss = 0f, float courses = 0f)
        {
            for (int axis = 0; axis < 3; axis++)
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 n = Vector3.zero, u = Vector3.zero, v = Vector3.zero; n[axis] = side; u[(axis + 1) % 3] = half[(axis + 1) % 3]; v[(axis + 2) % 3] = half[(axis + 2) % 3];
                    var c = at + turn * (n * half[axis]); u = turn * u; v = turn * v;
                    Quad(c - u - v, c + u - v, c + u + v, c - u + v, turn * n, colour, new Vector2(moss, courses));
                }
        }

        /// <summary> A round thing made by turning a profile about the upright axis </summary>
        public void Lathe(Vector3 at, Vector2[] profile, int sides, Color colour, float courses = 0f)
        {
            for (int i = 1; i < profile.Length; i++)
            {
                Vector2 a = profile[i - 1], b = profile[i]; var slope = new Vector2(b.y - a.y, a.x - b.x).normalized; int k = Points.Count;
                for (int j = 0; j <= sides; j++)
                {
                    float t = j * Mathf.PI * 2f / sides; var out_ = new Vector3(Mathf.Cos(t), 0f, Mathf.Sin(t)); var n = (out_ * slope.x + Vector3.up * slope.y).normalized;
                    Point(at + out_ * a.x + Vector3.up * a.y, n, colour, new Vector2(0f, courses)); Point(at + out_ * b.x + Vector3.up * b.y, n, colour, new Vector2(0f, courses));
                }
                for (int j = 0; j < sides; j++) { Tri(k + j * 2, k + j * 2 + 1, k + j * 2 + 2); Tri(k + j * 2 + 1, k + j * 2 + 3, k + j * 2 + 2); }
            }
        }

        public void Add(Pile other)
        {
            int k = Points.Count; Points.AddRange(other.Points); Normals.AddRange(other.Normals); Colours.AddRange(other.Colours); Uv.AddRange(other.Uv);
            foreach (int i in other.Faces) Faces.Add(k + i);
        }
    }

    /// <summary>
    ///     Turns the plain boxes the finder reads into masonry: rounded and chipped edges that stay within 3 cm of the box, rock relief
    ///     only where nobody climbs, and a pale worn lip with a dark line under it on every true hold
    /// </summary>
    public static class Masonry
    {
        public const float Bevel = 0.025f, Chip = 0.014f, Allowed = 0.03f;

        public static readonly Color Rock = new Color(0.36f, 0.27f, 0.18f), Trim = new Color(0.50f, 0.41f, 0.28f), Cliff = new Color(0.20f, 0.16f, 0.135f),
            Wood = new Color(0.22f, 0.13f, 0.07f), Loose = new Color(0.45f, 0.24f, 0.13f), Lip = new Color(0.82f, 0.68f, 0.45f), Under = new Color(0.045f, 0.033f, 0.028f);

        public static float Hash(float x, float y, float z)
        {
            unchecked
            {
                uint h = (uint)Mathf.RoundToInt(x * 97f) * 374761393u + (uint)Mathf.RoundToInt(y * 97f) * 668265263u + (uint)Mathf.RoundToInt(z * 97f) * 2147483647u;
                h = (h ^ (h >> 13)) * 1274126177u; return (h ^ (h >> 16)) % 4096u / 4095f;
            }
        }

        static float Value(float x, float y)
        {
            int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(y); float u = x - i, v = y - j; u = u * u * (3f - 2f * u); v = v * v * (3f - 2f * v);
            return Mathf.Lerp(Mathf.Lerp(Hash(i, j, 7f), Hash(i + 1, j, 7f), u), Mathf.Lerp(Hash(i, j + 1, 7f), Hash(i + 1, j + 1, 7f), u), v);
        }

        /// <summary> How deep the natural rock of a cliff may be cut here: nowhere near the way up </summary>
        public static float Relief(Vector3 p)
        {
            bool west = p.x < 34.5f; float over = west ? p.y - 13f : p.y - 24f, aside = Mathf.Max(-9f - p.x, p.x - 62f);
            return Mathf.Clamp01(Mathf.Max(over / 3f, aside / 4f));
        }

        public static bool Natural(Stone s) => s.Name.StartsWith("cliff");

        static List<float> Steps(float half, float bevel, float step)
        {
            var list = new List<float> { -half }; float a = -half + bevel, b = half - bevel; int n = Mathf.Max(1, Mathf.CeilToInt((b - a) / step));
            for (int i = 0; i <= n; i++) list.Add(Mathf.Lerp(a, b, i / (float)n));
            list.Add(half); return list;
        }

        /// <summary> How open to the sky a point of a face is, by what stands near in front of it </summary>
        static float Open(World w, Stone s, Vector3 p, Vector3 n)
        {
            float open = 1f;
            if (w.Touches(p + n * 0.5f, 0.38f, s)) open -= 0.3f;
            if (w.Touches(p + n * 0.3f + Vector3.up * 0.5f, 0.2f, s)) open -= 0.25f;
            if (w.Touches(p + n * 1.1f + Vector3.up * 0.7f, 0.6f, s)) open -= 0.15f;
            return open;
        }

        /// <summary> The stone as it is seen: a box with its corners worn round </summary>
        public static void Dress(World w, Stone s, List<Ledge> ledges, Pile into)
        {
            var mine = ledges.FindAll(l => l.Stone == s);
            var h = s.Half; bool natural = Natural(s), slab = s.Role == Role.Slab;
            float low = Mathf.Max(-h.y, -25f - s.At.y), bevel = Mathf.Min(Bevel, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.5f);
            var colour = slab ? Wood : s.Crumbles ? Loose : natural ? Cliff : s.Role == Role.Trim ? Trim : Rock;
            var uv = new Vector2(s.Role == Role.Trim ? 0.35f : slab ? 0f : 1f, natural ? -1f : slab ? 0f : s.Role == Role.Trim ? 0.45f : 1f);
            float step = natural ? 1.6f : 0.9f;
            var inner = h - Vector3.one * bevel;
            for (int axis = 0; axis < 3; axis++)
                for (int side = -1; side <= 1; side += 2)
                {
                    // Nobody ever sees under the sea, nor the far side of the cliffs
                    if (natural && ((axis == 2 && side > 0) || (axis == 1 && side < 0))) continue;
                    int a = (axis + 1) % 3, b = (axis + 2) % 3; var us = Steps(h[a], bevel, step); var vs = Steps(h[b], bevel, step);
                    int k = into.Points.Count;
                    for (int j = 0; j < vs.Count; j++)
                        for (int i = 0; i < us.Count; i++)
                        {
                            var box = Vector3.zero; box[axis] = side * h[axis]; box[a] = us[i]; box[b] = vs[j];
                            var q = new Vector3(Mathf.Clamp(box.x, -inner.x, inner.x), Mathf.Clamp(box.y, -inner.y, inner.y), Mathf.Clamp(box.z, -inner.z, inner.z));
                            var n = (box - q).normalized; var p = q + n * bevel;
                            var at = s.At + s.Out(p); var normal = s.Out(n);
                            int edges = (Mathf.Abs(box.x) >= inner.x ? 1 : 0) + (Mathf.Abs(box.y) >= inner.y ? 1 : 0) + (Mathf.Abs(box.z) >= inner.z ? 1 : 0);
                            if (natural)
                            {
                                float deep = Relief(at) * Mathf.Clamp01((s.Max.y - at.y - 1.6f) * 0.5f) * (Value(at.x * 0.45f, at.y * 0.8f) * 0.6f + Value(at.x * 1.3f + at.z, at.y * 2.1f) * 0.3f);
                                at -= s.Out(Vector3.Scale(n, Vector3.one)) * deep;
                            }
                            else if (edges >= 2 && !OnLedge(mine, at)) at -= normal * (Hash(at.x, at.y, at.z) * Chip);
                            var c = colour * (natural ? 0.75f + 0.5f * Value(at.x * 0.13f, at.y * 0.55f) : 0.9f + 0.2f * Hash(s.At.x, s.At.y, s.At.z));
                            c.a = Open(w, s, at, normal);
                            into.Point(at, normal, c, uv);
                        }
                    for (int j = 0; j + 1 < vs.Count; j++)
                        for (int i = 0; i + 1 < us.Count; i++)
                        {
                            int c = k + j * us.Count + i; if (into.Points[c].y < s.At.y + low - 1f && axis != 1) continue;
                            into.Tri(c, c + 1, c + us.Count + 1); into.Tri(c, c + us.Count + 1, c + us.Count);
                        }
                }
            // The language of the holds: a pale worn lip and a dark line under it, only where hands really go
            foreach (var l in mine)
            {
                var up = Vector3.up * 0.004f; var n = l.Normal; var along = l.Along;
                Vector3 a = l.A + along * 0.02f, b = l.B - along * 0.02f;
                into.Quad(a - n * 0.09f + up, b - n * 0.09f + up, b - n * 0.012f + up, a - n * 0.012f + up, Vector3.up, Lip, Vector2.zero);
                into.Quad(a - n * 0.012f + up, b - n * 0.012f + up, b + n * 0.003f - Vector3.up * 0.012f, a + n * 0.003f - Vector3.up * 0.012f, (n + Vector3.up).normalized, Lip, Vector2.zero);
                into.Quad(a + n * 0.003f - Vector3.up * 0.012f, b + n * 0.003f - Vector3.up * 0.012f, b + n * 0.003f - Vector3.up * 0.06f, a + n * 0.003f - Vector3.up * 0.06f, n, Lip, Vector2.zero);
                var dark = Under; dark.a = 0.4f;
                into.Quad(a + n * 0.004f - Vector3.up * 0.07f, b + n * 0.004f - Vector3.up * 0.07f, b + n * 0.004f - Vector3.up * 0.14f, a + n * 0.004f - Vector3.up * 0.14f, n, dark, Vector2.zero);
            }
        }

        static bool OnLedge(List<Ledge> ledges, Vector3 p)
        {
            foreach (var l in ledges) if ((p - l.At(l.Of(p))).sqrMagnitude < 0.08f * 0.08f) return true;
            return false;
        }

        /// <summary> True where a climber needs the air clear: in front of a hold, from its hands down to the feet </summary>
        public static bool InTheWay(List<Ledge> ledges, Vector3 p)
        {
            foreach (var l in ledges)
            {
                float dy = p.y - l.A.y; if (dy > 0.6f || dy < -2.1f) continue;
                var d = p - l.At(l.Of(p)); float out_ = d.x * l.Normal.x + d.z * l.Normal.z;
                if (out_ < -0.02f || out_ > 0.75f) continue;
                float aside = d.x * d.x + d.z * d.z - out_ * out_;
                if (aside < 0.2f * 0.2f && dy < 0.25f && dy > -1.95f) return true;
            }
            return false;
        }
    }
}

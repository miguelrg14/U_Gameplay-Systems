// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;

namespace Gameplay.Parkour
{
    /// <summary> A point of an edge: how high over the floor, whether a body can hang or stand there, whether the feet find wall </summary>
    public struct Sample { public Vector3 Edge; public float Low; public bool Free, Stand, Braced; public Stone Stone; }

    public sealed class Ledge
    {
        public Stone Stone; public Vector3 A, B, Normal; public float Length; public Sample[] Samples;
        public Vector3 Along => (B - A) / Mathf.Max(Length, 1e-4f);
        public Vector3 At(float u) => A + Along * u;
        public float Of(Vector3 p) => Mathf.Clamp(Vector3.Dot(p - A, Along), 0f, Length);
        public Sample Near(float u) => Samples[Mathf.Clamp(Mathf.RoundToInt(u / Mathf.Max(Length, 1e-4f) * (Samples.Length - 1)), 0, Samples.Length - 1)];
    }

    /// <summary> Finds the holds of any level made of boxes </summary>
    public static class LedgeFinder
    {
        public const float Out = 0.30f, Down = 1.86f, High = 1.96f;

        public static List<Ledge> Find(World w)
        {
            var list = new List<Ledge>(); foreach (var s in w.Stones) Of(w, s, list); Join(list); return list;
        }

        /// <summary> Feet of a body that hangs from an edge point </summary>
        public static Vector3 Hang(Vector3 edge, Vector3 n) => edge + n * Out + Vector3.down * Down;

        /// <summary> What a body can do at a point of an edge; false when there is no hold there </summary>
        public static bool Test(World w, Stone stone, Vector3 e, Vector3 n, out Sample s)
        {
            s = new Sample { Edge = e, Stone = stone };
            if (w.Touches(e - n * 0.05f + Vector3.up * 0.09f, 0.05f, stone) || w.Touches(e + n * 0.09f - Vector3.up * 0.02f, 0.05f, stone)) return false;
            s.Low = w.Ray(e + n * Out, Vector3.down, 100f, out var floor, stone) ? floor.Distance : 100f;
            s.Free = !w.HangHits(Hang(e, n), n);
            if (!s.Free && s.Low > High) return false;
            s.Stand = !w.BodyHits(e - n * 0.40f + Vector3.up * 0.06f, 0.25f);
            s.Braced = w.Ray(e + n * Out + Vector3.down * 1.45f, -n, 0.75f, out _);
            return true;
        }

        static void Of(World w, Stone box, List<Ledge> list)
        {
            if (box.Gone || box.Role == Role.Prop) return;
            for (int top = 0; top < 3; top++)
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    var up = Vector3.zero; up[top] = sign; if ((box.Rot * up).y <= 0.85f) continue;
                    var centre = box.At + box.Rot * (up * box.Half[top]);
                    for (int k = 1; k < 3; k++)
                        for (int side = -1; side <= 1; side += 2)
                        {
                            int across = (top + k) % 3, along = 3 - top - across;
                            var a = Vector3.zero; a[across] = side; var b = Vector3.zero; b[along] = 1f; a = box.Rot * a; b = box.Rot * b;
                            float length = box.Half[along] * 2f; var n = new Vector3(a.x, 0f, a.z);
                            if (length < 0.35f || Mathf.Abs(b.y) > 0.26f || n.sqrMagnitude < 0.5f) continue;
                            Run(w, box, centre + a * box.Half[across] - b * (length * 0.5f), b, length, n.normalized, list);
                        }
                }
        }

        static void Run(World w, Stone box, Vector3 from, Vector3 dir, float length, Vector3 n, List<Ledge> list)
        {
            int count = Mathf.Max(1, Mathf.RoundToInt(length / 0.1f)); var run = new List<Sample>();
            for (int i = 0; i <= count; i++)
            {
                var e = from + dir * Mathf.Clamp(i * length / count, 0.02f, length - 0.02f);
                if (Test(w, box, e, n, out var s)) run.Add(s); else Close(box, n, run, list);
            }
            Close(box, n, run, list);
        }

        static void Close(Stone box, Vector3 n, List<Sample> run, List<Ledge> list)
        {
            if (run.Count > 1) { var a = run[0].Edge; var b = run[run.Count - 1].Edge; if ((b - a).magnitude > 0.3f) list.Add(new Ledge { Stone = box, A = a, B = b, Normal = n, Length = (b - a).magnitude, Samples = run.ToArray() }); }
            run.Clear();
        }

        /// <summary> Runs of different stones that go on from each other become one; stones that fall stay apart </summary>
        static void Join(List<Ledge> list)
        {
            bool Stays(Stone s) => !s.Crumbles && s.Role != Role.Slab;
            for (int i = 0; i < list.Count; i++)
                for (int j = 0; j < list.Count; j++)
                {
                    Ledge a = list[i], b = list[j];
                    if (i == j || a.Stone == b.Stone || !Stays(a.Stone) || !Stays(b.Stone) || Vector3.Dot(a.Normal, b.Normal) < 0.9986f) continue;
                    foreach (bool turn in new[] { false, true })
                    {
                        Vector3 first = turn ? b.B : b.A, last = turn ? b.A : b.B;
                        if ((first - a.B).magnitude > 0.06f || Mathf.Abs(first.y - a.B.y) > 0.03f || Vector3.Dot(last - first, a.B - a.A) <= 0f) continue;
                        var s = new List<Sample>(a.Samples); var more = new List<Sample>(b.Samples); if (turn) more.Reverse(); s.AddRange(more);
                        a.Samples = s.ToArray(); a.B = last; a.Length = (a.B - a.A).magnitude; list.RemoveAt(j); if (j < i) i--; j = -1; break;
                    }
                }
        }
    }
}

// Miguel Rodríguez Gallego
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace Gameplay.Parkour
{
    public enum Way { Walk, Jump, JumpUp, Grab, Reach, Shimmy, Corner, LeapUp, LeapSide, LeapBack, DropTo, Drop, Climb, Rope, Slide, Vault, Mantle }

    public sealed class Node
    {
        public int Id; public Vector3 Feet, Grip, Normal; public Ledge Ledge; public bool Hang, Stand; public Stone Stone; public Rope Rope;
        public bool Floor => Ledge == null && Rope == null;
        public bool Gone => Stone != null && Stone.Gone;
    }

    public struct Edge { public int To; public Way Way; public float Time; public Vector3 Speed; }

    /// <summary> Places to stand or hang and the moves between them; every flight is checked against the stone </summary>
    public sealed class Graph
    {
        public readonly List<Node> Nodes = new List<Node>(); public readonly List<List<Edge>> From = new List<List<Edge>>();
        public readonly HashSet<long> Banned = new HashSet<long>(); public float Built;
        readonly Dictionary<long, List<Node>> hash = new Dictionary<long, List<Node>>(); World w;
        const float Cell = 3f;

        Node Add(Node n)
        {
            n.Id = Nodes.Count; Nodes.Add(n); From.Add(new List<Edge>());
            long k = Key(Mathf.FloorToInt(n.Feet.x / Cell), Mathf.FloorToInt(n.Feet.z / Cell)); if (!hash.TryGetValue(k, out var l)) hash[k] = l = new List<Node>(); l.Add(n); return n;
        }

        static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;
        void Link(Node a, Node b, Way way, float time, Vector3 speed = default) => From[a.Id].Add(new Edge { To = b.Id, Way = way, Time = time, Speed = speed });
        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        public void Around(Vector3 p, float r, List<Node> into)
        {
            into.Clear();
            for (int x = Mathf.FloorToInt((p.x - r) / Cell); x <= Mathf.FloorToInt((p.x + r) / Cell); x++)
                for (int z = Mathf.FloorToInt((p.z - r) / Cell); z <= Mathf.FloorToInt((p.z + r) / Cell); z++)
                    if (hash.TryGetValue(Key(x, z), out var l)) foreach (var n in l) if (Flat(n.Feet - p) <= r) into.Add(n);
        }

        /// <summary> A straight walk with floor all the way and nothing in the body </summary>
        public static bool Walkable(World w, Vector3 a, Vector3 b, float low = 0.36f, float high = 1.75f)
        {
            // On one flat top with nothing standing near the line there is nothing to step through
            if (Mathf.Abs(a.y - b.y) < 0.01f && w.Floor(a, 0.01f, 0.01f, 0.01f, out _, out var top0) && w.Floor(b, 0.01f, 0.01f, 0.01f, out _, out var top1) && top0 == top1
                && w.Empty(new Vector3(Mathf.Min(a.x, b.x) - 0.3f, a.y + low, Mathf.Min(a.z, b.z) - 0.3f), new Vector3(Mathf.Max(a.x, b.x) + 0.3f, a.y + high, Mathf.Max(a.z, b.z) + 0.3f))) return true;
            int n = Mathf.Max(1, Mathf.CeilToInt(Flat(b - a) / 0.2f)); float y = a.y;
            for (int i = 0; i <= n; i++)
            {
                var p = Vector3.Lerp(a, b, (float)i / n); p.y = y;
                if (!w.Floor(p, 0.12f, 0.36f, 0.36f, out float top, out _)) return false; y = p.y = top;
                if ((w.Push(p, 0.25f, out _, low, high) - p).sqrMagnitude > 1e-6f) return false;
            }
            return Mathf.Abs(y - b.y) < 0.36f;
        }

        /// <summary> How far the building has got, 0 to 1, for a bar on the screen </summary>
        public float Progress { get; private set; }

        public IEnumerator Build(World world, List<Ledge> ledges, List<Rope> ropes, float msPerFrame)
        {
            w = world; var watch = Stopwatch.StartNew(); var total = Stopwatch.StartNew(); var near = new List<Node>();
            bool Late() => watch.Elapsed.TotalMilliseconds > msPerFrame;

            var holds = new List<Node>();
            foreach (var l in ledges)
            {
                int n = Mathf.Max(1, Mathf.CeilToInt((l.Length - 0.5f) / 0.5f)); Node before = null;
                for (int i = 0; i <= n; i++)
                {
                    float u = l.Length < 0.6f ? l.Length * 0.5f : 0.25f + (l.Length - 0.5f) * i / n; var s = l.Near(u); var grip = l.At(u);
                    var node = Add(new Node { Grip = grip, Normal = l.Normal, Ledge = l, Stone = s.Stone, Feet = LedgeFinder.Hang(grip, l.Normal), Hang = s.Free && s.Low > LedgeFinder.High, Stand = s.Stand });
                    holds.Add(node);
                    if (before != null && before.Hang && node.Hang) { float t = Flat(node.Grip - before.Grip) / 0.95f; Link(before, node, Way.Shimmy, t); Link(node, before, Way.Shimmy, t); }
                    before = node; if (l.Length < 0.6f) break;
                }
                if (Late()) { yield return null; watch.Restart(); }
            }

            var floors = new List<Node>();
            foreach (var s in w.Stones)
            {
                if (s.NoFloor || s.Gone || s.Half.x < 0.3f || s.Half.z < 0.3f) continue;
                int nx = Mathf.Max(1, Mathf.RoundToInt((s.Half.x * 2f - 0.6f) / 1f)), nz = Mathf.Max(1, Mathf.RoundToInt((s.Half.z * 2f - 0.6f) / 1f));
                for (int i = 0; i <= nx; i++)
                    for (int j = 0; j <= nz; j++)
                    {
                        var f = s.At + s.Rot * new Vector3(Mathf.Lerp(-s.Half.x + 0.3f, s.Half.x - 0.3f, (float)i / nx), s.Half.y, Mathf.Lerp(-s.Half.z + 0.3f, s.Half.z - 0.3f, (float)j / nz));
                        if (!w.BodyHits(f + Vector3.up * 0.06f, 0.25f)) floors.Add(Add(new Node { Feet = f, Grip = f, Stone = s, Stand = true }));
                    }
                if (Late()) { yield return null; watch.Restart(); }
            }

            int done = 0;
            foreach (var a in floors)
            {
                Progress = 0.05f + 0.7f * done++ / floors.Count;
                Around(a.Feet, 6.8f, near);
                foreach (var b in near)
                {
                    if (b == a) continue; var d = b.Feet - a.Feet; float h = Flat(d), dy = d.y;
                    if (b.Floor)
                    {
                        if (h < 1.7f && Mathf.Abs(dy) < 0.36f && Walkable(w, a.Feet, b.Feet)) { Link(a, b, Way.Walk, d.magnitude / 5.2f); continue; }
                        if (h < 3f && Mathf.Abs(dy) < 0.1f && Walkable(w, a.Feet, b.Feet, 0.3f, 0.9f) && !Walkable(w, a.Feet, b.Feet)) { Link(a, b, Way.Slide, h / 5f); continue; }
                        if (h > 1.4f && h < 6.6f && dy < 1f && dy > -4f && !(Mathf.Abs(dy) < 0.36f && Walkable(w, a.Feet, b.Feet)))
                        { var arc = Jump.Solve(w, a.Feet, b.Feet, Limits.Run, null); // On the level a runner keeps running unless the hop saves much
                            if (arc.Good) Link(a, b, Way.Jump, arc.Time + (Mathf.Abs(dy) < 0.36f ? 0.7f : 0.25f), arc.Speed); }
                    }
                    else
                    {
                        float up = b.Grip.y - a.Feet.y; bool open = Vector3.Dot(a.Feet - b.Grip, b.Normal) > 0.05f;
                        if (!b.Hang) { if (b.Stand && up > 0.35f && up < 2.2f && open && h < 1.3f) Link(a, b, Way.Reach, 0.25f); continue; }
                        if (up < 1.2f || !open) continue;
                        var arc = Jump.Solve(w, a.Feet, b.Feet, h < 1.6f ? Limits.Stand : Limits.Run, null); if (arc.Good) Link(a, b, h < 1.6f ? Way.JumpUp : Way.Grab, arc.Time + 0.35f, arc.Speed);
                    }
                }
                if (Late()) { yield return null; watch.Restart(); }
            }

            done = 0;
            foreach (var o in holds)
            {
                Progress = 0.75f + 0.22f * done++ / holds.Count;
                if (o.Stand)
                {
                    var q = o.Grip - o.Normal * 0.45f; Around(q, 1.1f, near);
                    foreach (var f in near) if (f.Floor && Mathf.Abs(f.Feet.y - o.Grip.y) < 0.05f && Walkable(w, q, f.Feet)) Link(o, f, Way.Climb, o.Hang ? 1.25f : 0.75f);
                }
                if (!o.Hang) continue;
                Around(o.Feet, 0.8f, near);
                foreach (var f in near) if (f.Floor && o.Feet.y - f.Feet.y < 3f && o.Feet.y - f.Feet.y > -0.2f) Link(o, f, Way.Drop, 0.5f);
                Around(o.Feet, 4.6f, near);
                foreach (var p in near)
                {
                    if (p.Ledge == null || p.Ledge == o.Ledge || !p.Hang) continue;
                    var d = p.Grip - o.Grip; float length = d.magnitude; if (length > 4.6f) continue; float nn = Vector3.Dot(o.Normal, p.Normal);
                    if (Mathf.Abs(nn) < 0.2f && Mathf.Abs(d.y) < 0.12f && length < 0.95f) { Link(o, p, Way.Corner, 0.7f); continue; }
                    if (nn > 0.9f)
                    {
                        float deep = Vector3.Dot(d, o.Normal), side = Flat(d - o.Normal * deep); if (Mathf.Abs(deep) > 0.8f) continue;
                        if (side < 0.75f && d.y < -0.2f && d.y > -2.2f) { if (Jump.Drop(w, o.Feet, p.Feet, o.Normal).Good) Link(o, p, Way.DropTo, 0.55f); continue; }
                        if (d.y <= -1.6f) continue;
                        var way = side < 0.6f && d.y > 0f ? Way.LeapUp : Way.LeapSide;
                        var arc = Jump.Solve(w, o.Feet, p.Feet, way == Way.LeapUp ? Limits.LeapUp : Limits.LeapSide, o.Normal); if (arc.Good) Link(o, p, way, arc.Time + 0.45f, arc.Speed);
                    }
                    else if (nn < -0.9f && Vector3.Dot(d, o.Normal) > 1f)
                    { var arc = Jump.Solve(w, o.Feet, p.Feet, Limits.LeapBack, o.Normal); if (arc.Good) Link(o, p, Way.LeapBack, arc.Time + 0.6f, arc.Speed); }
                }
                if (Late()) { yield return null; watch.Restart(); }
            }

            // Ropes: who can jump to them, and then where a swing can put the body down
            foreach (var r in ropes)
            {
                var hang = Add(new Node { Rope = r, Feet = r.Rest + Vector3.down * Rope.Reach, Grip = r.Rest, Normal = Vector3.back });
                var speeds = new List<Vector3>();
                foreach (var a in floors)
                {
                    var meet = r.Meet(a.Feet); float h = Flat(meet - a.Feet); if (h > 6.8f || h < 2f || Mathf.Abs(a.Feet.y - hang.Feet.y) > 1.5f) continue;
                    var arc = Jump.Solve(w, a.Feet, meet, Limits.Run, null); if (!arc.Good) continue;
                    Link(a, hang, Way.Rope, arc.Time + 0.35f, arc.Speed); speeds.Add(arc.Speed + Vector3.down * (Jump.Gravity * arc.Time));
                }
                if (speeds.Count == 0) continue;
                var seen = new HashSet<int>(); var swing = new Rope(r.Pivot, r.Length); swing.Grab(r.Rest, speeds[speeds.Count / 2]);
                for (float t = 0f; t < 3f; t += 0.1f)
                {
                    for (int i = 0; i < 12; i++) swing.Step(1f / 120f, false);
                    if (swing.LetGo(w, this, Vector3.zero, out var goal, out var arc, out float help) && help <= Rope.Help && seen.Add(goal.Id)) Link(hang, goal, Way.Rope, t + arc.Time);
                    if (Late()) { yield return null; watch.Restart(); }
                }
            }
            Built = (float)total.Elapsed.TotalSeconds;
        }

        public void Ban(int a, int b) => Banned.Add(Key(a, b));

        /// <summary> Fastest chain of moves to a node that satisfies the goal; null when there is none </summary>
        public List<Edge> Path(int from, System.Func<Node, bool> goal)
        {
            int n = Nodes.Count; var best = new float[n]; var back = new int[n]; var how = new Edge[n]; for (int i = 0; i < n; i++) best[i] = float.MaxValue;
            var heap = new List<(float, int)>(); best[from] = 0f;
            void Push(float c, int id) { heap.Add((c, id)); for (int i = heap.Count - 1; i > 0;) { int p = (i - 1) / 2; if (heap[p].Item1 <= heap[i].Item1) break; (heap[p], heap[i]) = (heap[i], heap[p]); i = p; } }
            (float, int) Pop()
            {
                var top = heap[0]; int end = heap.Count - 1; heap[0] = heap[end]; heap.RemoveAt(end);
                for (int i = 0; ;) { int a = i * 2 + 1, m = i; if (a < end && heap[a].Item1 < heap[m].Item1) m = a; if (a + 1 < end && heap[a + 1].Item1 < heap[m].Item1) m = a + 1; if (m == i) break; (heap[m], heap[i]) = (heap[i], heap[m]); i = m; }
                return top;
            }
            Push(0f, from);
            while (heap.Count > 0)
            {
                var (cost, u) = Pop(); if (cost > best[u]) continue;
                if (goal(Nodes[u])) { var path = new List<Edge>(); for (int x = u; x != from; x = back[x]) path.Add(how[x]); path.Reverse(); return path; }
                foreach (var e in From[u])
                {
                    float c = cost + e.Time; if (c >= best[e.To] || Nodes[e.To].Gone || Banned.Contains(Key(u, e.To))) continue;
                    best[e.To] = c; back[e.To] = u; how[e.To] = e; Push(c, e.To);
                }
            }
            return null;
        }

        public float Time(List<Edge> path) { float t = 0f; if (path != null) foreach (var e in path) t += e.Time; return t; }
    }
}

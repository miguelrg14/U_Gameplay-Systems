// Miguel Rodríguez Gallego
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Gameplay.Parkour.Tests
{
    public class ParkourTests
    {
        const float Dt = Climber.Dt;
        static Place level; static List<Ledge> ledges; static Graph graph;

        static Graph Build(Place p, out List<Ledge> l)
        {
            l = LedgeFinder.Find(p.World); var g = new Graph(); var run = g.Build(p.World, l, p.Ropes, 1e9f); while (run.MoveNext()) { } return g;
        }

        static void Level() { if (graph != null) return; level = Place.Monastery(); graph = Build(level, out ledges); }

        static Vector3 Turned(float degrees, Vector3 v) { float a = degrees * Mathf.Deg2Rad; return new Vector3(v.x * Mathf.Cos(a) + v.z * Mathf.Sin(a), v.y, v.z * Mathf.Cos(a) - v.x * Mathf.Sin(a)); }

        // ───────────────────────────── 1. Ledges ─────────────────────────────

        /// <summary> Nearest stone, every one asked but those whose bounds are far: no hash, no help from the code under test </summary>
        static bool Within(World w, Vector3 p, float r, Stone but)
        {
            foreach (var s in w.Stones)
            {
                if (p.x - r >= s.Max.x || p.x + r <= s.Min.x || p.y - r >= s.Max.y || p.y + r <= s.Min.y || p.z - r >= s.Max.z || p.z + r <= s.Min.z || s == but) continue;
                if (s.Distance(p) < r) return true;
            }
            return false;
        }

        static readonly List<Stone> under = new List<Stone>();

        static bool BruteHold(World w, Stone s, Vector3 e, Vector3 n)
        {
            if (Within(w, e - n * 0.05f + Vector3.up * 0.09f, 0.0499f, s) || Within(w, e + n * 0.09f - Vector3.up * 0.02f, 0.0499f, s)) return false;
            var feet = LedgeFinder.Hang(e, n);
            if (!(Within(w, feet + Vector3.up * 1.42f + n * 0.05f, 0.2199f, null) || Within(w, feet + Vector3.up * 0.95f + n * 0.06f, 0.1999f, null) || Within(w, feet + Vector3.up * 0.35f + n * 0.1f, 0.0999f, null))) return true;
            var foot = e + n * 0.3f; under.Clear();
            foreach (var t in w.Stones) if (t != s && foot.x >= t.Min.x && foot.x <= t.Max.x && foot.z >= t.Min.z && foot.z <= t.Max.z && t.Min.y < e.y && t.Max.y > e.y - LedgeFinder.High) under.Add(t);
            for (float down = 0f; down <= LedgeFinder.High && under.Count > 0; down += 0.02f) foreach (var t in under) if (t.Distance(foot + Vector3.down * down) <= 0f) return true;
            return false;
        }

        [Test]
        public void LedgesAreRealHolds()
        {
            var random = new System.Random(7); float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            var w = new World(); var yaws = new Dictionary<Stone, float>();
            for (int i = 0; i < 200; i++)
            {
                float yaw = R(0f, 360f), a = yaw * Mathf.Deg2Rad * 0.5f;
                var s = w.Add(new Stone { Name = "box", At = new Vector3(R(-18f, 18f), R(0f, 7f), R(-18f, 18f)), Half = new Vector3(R(0.2f, 1.6f), R(0.15f, 1f), R(0.2f, 1.6f)), Rot = new Quaternion(0f, Mathf.Sin(a), 0f, Mathf.Cos(a)) });
                yaws[s] = yaw;
            }
            var found = LedgeFinder.Find(w); int samples = 0, holds = 0, got = 0;
            foreach (var l in found)
                foreach (var s in l.Samples)
                {
                    samples++; Assert.Less(s.Stone.Distance(s.Edge), 0.001f, "a sample off its stone");
                    Assert.IsTrue(BruteHold(w, s.Stone, s.Edge, l.Normal), "a sample that is not a hold at " + s.Edge);
                    Assert.IsFalse(Within(w, s.Edge + l.Normal * 0.09f, 0.0001f, s.Stone), "a sample under a covering stone");
                }
            foreach (var box in w.Stones)
                for (int side = 0; side < 4; side++)
                {
                    var n = Turned(yaws[box] + side * 90f, Vector3.forward); var along = Turned(90f, n);
                    float deep = side % 2 == 0 ? box.Half.z : box.Half.x, length = (side % 2 == 0 ? box.Half.x : box.Half.z) * 2f; if (length < 0.35f) continue;
                    var mid = box.At + n * deep + Vector3.up * box.Half.y; float start = 0f; bool was = false;
                    for (float u = 0.02f; u <= length; u += 0.02f)
                    {
                        bool good = u < length - 0.02f && BruteHold(w, box, mid + along * (u - length * 0.5f), n);
                        if (good && !was) start = u;
                        if (!good && was && u - start > 0.4f)
                        {
                            holds++; var p = mid + along * ((start + u) * 0.5f - length * 0.5f);
                            foreach (var l in found) if ((l.At(l.Of(p)) - p).magnitude < 0.07f) { got++; break; }
                        }
                        was = good;
                    }
                }
            TestContext.WriteLine($"ledges {found.Count}, samples {samples}, brute holds {holds}, found {got}");
            Assert.Greater(holds, 100); Assert.GreaterOrEqual(got, holds * 0.98f);
        }

        // ───────────────────────────── 2. Jumps ─────────────────────────────

        [Test]
        public void JumpsLandWhereTheyAim()
        {
            var w = new World(); var random = new System.Random(3); float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            var limits = new[] { Limits.Run, Limits.Stand, Limits.LeapUp, Limits.LeapSide, Limits.LeapBack }; int done = 0; float worst = 0f;
            for (int tries = 0; done < 2000 && tries < 20000; tries++)
            {
                var l = limits[tries % limits.Length]; var from = new Vector3(R(-1f, 1f), R(-1f, 1f), R(-1f, 1f)); var to = from + new Vector3(R(-4f, 4f), R(-2f, 1.2f), R(-4f, 4f));
                var move = done % 2 == 0 ? Vector3.zero : Turned(R(0f, 360f), Vector3.forward) * 0.5f;
                var first = Jump.Solve(w, from, to, l, null); if (!first.Good) continue;
                var arc = Jump.Solve(w, from, to + move * first.Time, l, null); if (!arc.Good) continue;
                Assert.LessOrEqual(arc.Speed.y, l.Up + 1e-3f); Assert.LessOrEqual(new Vector2(arc.Speed.x, arc.Speed.z).magnitude, l.Flat + 1e-3f);
                Vector3 p = from, v = arc.Speed; float left = arc.Time, t = 0f;
                while (left > 0f) { t += Mathf.Min(Dt, left); Jump.Fly(ref p, ref v, ref left, to + move * arc.Time, Dt); }
                worst = Mathf.Max(worst, (p - (to + move * t)).magnitude); done++;
            }
            TestContext.WriteLine($"jumps {done}, worst miss {worst:0.000000} m");
            Assert.AreEqual(2000, done); Assert.Less(worst, 0.01f);
        }

        // ───────────────────────────── 3. Clear arcs ─────────────────────────────

        [Test]
        public void EveryFlightOfTheLevelIsClear()
        {
            Level(); var w = level.World; int flights = 0, deep = 0; string first = "";
            foreach (var a in graph.Nodes)
                foreach (var e in graph.From[a.Id])
                {
                    var b = graph.Nodes[e.To]; Arc arc;
                    if (b.Rope != null) arc = Jump.Solve(w, a.Feet, b.Rope.Meet(a.Feet), Limits.Run, null);
                    else if (e.Way == Way.Jump) arc = Jump.Solve(w, a.Feet, b.Feet, Limits.Run, null);
                    else if (e.Way == Way.JumpUp) arc = Jump.Solve(w, a.Feet, b.Feet, Limits.Stand, null);
                    else if (e.Way == Way.Grab) arc = Jump.Solve(w, a.Feet, b.Feet, Limits.Run, null);
                    else if (e.Way == Way.LeapUp) arc = Jump.Solve(w, a.Feet, b.Feet, Limits.LeapUp, a.Normal);
                    else if (e.Way == Way.LeapSide) arc = Jump.Solve(w, a.Feet, b.Feet, Limits.LeapSide, a.Normal);
                    else if (e.Way == Way.LeapBack) arc = Jump.Solve(w, a.Feet, b.Feet, Limits.LeapBack, a.Normal);
                    else if (e.Way == Way.DropTo) arc = Jump.Drop(w, a.Feet, b.Feet, a.Normal);
                    else continue;
                    Assert.IsTrue(arc.Good, e.Way + " without a clear arc"); flights++; bool wall = arc.Wall != Vector3.zero;
                    for (float t = 0f; t < arc.Time; t += 1f / 240f)
                    {
                        var p = arc.At(t); var n = arc.Wall;
                        bool hit = wall ? w.Touches(p + Vector3.up * 1.42f + n * 0.05f, 0.19f) || w.Touches(p + Vector3.up * 0.95f + n * 0.06f, 0.17f) || w.Touches(p + Vector3.up * 0.35f + n * 0.1f, 0.07f)
                            : w.Touches(p + Vector3.up * 0.32f, 0.19f) || w.Touches(p + Vector3.up * 0.9f, 0.19f) || w.Touches(p + Vector3.up * 1.45f, 0.19f);
                        if (hit) { deep++; if (first == "") first = $"{e.Way} {a.Feet} to {b.Feet} at {t}"; break; }
                    }
                }
            TestContext.WriteLine($"ledges {ledges.Count}, nodes {graph.Nodes.Count}, flights {flights}, built in {graph.Built:0.00} s");
            Assert.Greater(flights, 500); Assert.AreEqual(0, deep, first);
        }

        // ───────────────────────────── 4. Route ─────────────────────────────

        static int NodeAt(Graph g, Checkpoint c)
        {
            int best = -1; float d = float.MaxValue;
            foreach (var n in g.Nodes) { if (c.Hang ? n.Ledge == null : !n.Floor) continue; float e = (n.Feet - c.Feet).magnitude; if (e < d) { d = e; best = n.Id; } }
            Assert.Less(d, 1f, "no node at " + c.Name); return best;
        }

        [Test]
        public void TheRouteExists()
        {
            Level(); var checks = level.Checks; int roof = NodeAt(graph, checks[checks.Count - 1]); float time = 0f;
            for (int i = 0; i + 1 < checks.Count; i++)
            {
                int from = NodeAt(graph, checks[i]), to = NodeAt(graph, checks[i + 1]);
                var path = graph.Path(from, n => n.Id == to); Assert.IsNotNull(path, $"no way from {checks[i].Name} to {checks[i + 1].Name}");
                Assert.IsNotNull(graph.Path(from, n => n.Id == roof), "no way to the roof from " + checks[i].Name);
                time += graph.Time(path); TestContext.WriteLine($"{checks[i + 1].Name}: {graph.Time(path):0.0} s");
            }
            TestContext.WriteLine($"planned {time:0.0} s"); Assert.Greater(time, 45f); Assert.Less(time, 90f);
        }

        // ───────────────────────────── 5. Pilot ─────────────────────────────

        /// <summary> Frames of some steps: the pad is made once a frame, as a player's would </summary>
        static float Play(Climber c, Graph g, Pilot pilot, int steps, float most, System.Func<bool> done, int falls = 0)
        {
            float t = 0f;
            while (t < most && !done() && c.Falls <= falls)
            {
                var pad = pilot.Drive(c, g, c.World, Dt * steps);
                for (int i = 0; i < steps; i++) { c.Step(pad, Dt); pad.Jump = pad.Low = false; t += Dt; }
            }
            return t;
        }

        [TestCase(1)]
        [TestCase(4)]
        public void ThePilotRingsTheBell(int steps)
        {
            Level(); var place = Place.Monastery(); var g = Build(place, out _); var c = new Climber(place, g); var pilot = new Pilot { Trace = true };
            var moves = new HashSet<Cue>(); c.Said += cue => moves.Add(cue);
            float t = Play(c, g, pilot, steps, 150f, () => c.Rang);
            TestContext.WriteLine($"time {t:0.0} s, checkpoint {c.Checkpoint}, falls {c.Falls}, plans {pilot.Plans}, given up {pilot.Gives}, moves {string.Join(" ", moves)}");
            Assert.IsTrue(c.Rang, $"stopped after checkpoint {c.Checkpoint} ({place.Checks[c.Checkpoint].Name}) at {c.Feet} {c.State}, falls {c.Falls}. {pilot.Log}");
            Assert.AreEqual(0, c.Falls);
        }

        // ───────────────────────────── 6. Lab ─────────────────────────────

        [Test]
        public void TheLabWallsCanBeClimbed()
        {
            int planned = 0, done = 0, all = 0; var bad = new List<string>(); var times = new List<float>();
            for (int seed = 0; seed < 100; seed++)
                {
                    float hard = seed % 3 * 0.5f;
                    var place = Lab.Wall(seed, hard); var g = Build(place, out _); all++;
                    if (g.Path(NodeAt(g, place.Checks[0]), n => n.Floor && n.Feet.y > Lab.Top - 0.1f) != null) planned++; else bad.Add($"{seed}/{hard} plan");
                    var c = new Climber(place, g); float t = Play(c, g, new Pilot(), 1, 60f, () => c.Checkpoint == 1, 1);
                    if (c.Checkpoint == 1 && c.Falls <= 1) { done++; times.Add(t); } else bad.Add($"{seed}/{hard} at {c.Feet:F1}");
                }
            times.Sort(); TestContext.WriteLine($"walls {all}, planned {planned}, climbed {done}, middle time {(times.Count > 0 ? times[times.Count / 2] : 0f):0.0} s. {string.Join("; ", bad)}");
            Assert.AreEqual(all, planned, string.Join("; ", bad)); Assert.GreaterOrEqual(done, all * 0.97f, string.Join("; ", bad));
        }

        // ───────────────────────────── 7. Forgiveness ─────────────────────────────

        static int Jumps(bool forgiving)
        {
            var place = new Place(); var w = place.World;
            w.Box("near", new Vector3(-8f, -3f, -1f), new Vector3(0f, 0f, 1f), Role.Rock); w.Box("far", new Vector3(4.9f, -3f, -1f), new Vector3(9f, 0f, 1f), Role.Rock);
            place.Checks.Add(new Checkpoint { Name = "start", Feet = new Vector3(-6f, 0f, 0f) }); var g = Build(place, out _);
            var random = new System.Random(11); int good = 0;
            for (int i = 0; i < 500; i++)
            {
                float error = 0.09f * Mathf.Sqrt(-2f * Mathf.Log(1f - (float)random.NextDouble())) * Mathf.Cos(2f * Mathf.PI * (float)random.NextDouble());
                var c = new Climber(place, g) { Buffered = forgiving }; if (!forgiving) c.Coyote = 0f;
                // The best moment: with the feet a hand short of the edge
                const float ideal = 1.02f; bool pressed = false;
                for (float t = 0f; t < 3f; t += Dt)
                {
                    var pad = new Pad { Yaw = 90f, Stick = Vector2.up, Pitch = 10f };
                    if (!pressed && t >= ideal + error) pad.Jump = pressed = true;
                    c.Step(pad, Dt); if (c.Feet.x > 4.9f && c.Feet.y > -0.1f && c.State != State.Air) { good++; break; }
                    if (c.Feet.y < -2f) break;
                }
            }
            return good;
        }

        [Test]
        public void EarlyAndLatePressesAreForgiven()
        {
            int with = Jumps(true), without = Jumps(false); TestContext.WriteLine($"with help {with / 5f:0.0}%, without {without / 5f:0.0}%");
            Assert.GreaterOrEqual(with, 425); Assert.Less(without, 200);
        }

        // ───────────────────────────── 8. Rope ─────────────────────────────

        [Test]
        public void TheRopeKeepsItsEnergyAndItsLength()
        {
            var r = new Rope(new Vector3(0f, 10f, 0f), 7.05f) { Damping = 0f }; r.Grab(r.Rest, new Vector3(6f, 0f, 1f));
            float Energy() => 0.5f * r.Speed.sqrMagnitude + Jump.Gravity * (r.Hands.y - r.Rest.y); float start = Energy(), drift = 0f, stretch = 0f;
            for (int i = 0; i < 2400; i++) { r.Step(Dt, false); drift = Mathf.Max(drift, Mathf.Abs(Energy() / start - 1f)); stretch = Mathf.Max(stretch, Mathf.Abs((r.Hands - r.Pivot).magnitude - r.Length)); }
            var p = new Rope(new Vector3(0f, 10f, 0f), 7.05f); p.Grab(p.Rest, new Vector3(3f, 0f, 0f)); float wide = 0f;
            for (int i = 0; i < 6000; i++) { p.Step(Dt, true); wide = Mathf.Max(wide, p.Angle); }
            TestContext.WriteLine($"energy drift {drift * 100f:0.000}%, length error {stretch * 1000f:0.000} mm, widest pumped {wide:0.0} degrees");
            Assert.Less(drift, 0.005f); Assert.Less(stretch, 0.001f); Assert.LessOrEqual(wide, 62.1f); Assert.Greater(wide, 50f);
        }

        [Test]
        public void ThePilotLandsFromTheRope()
        {
            Level(); var random = new System.Random(5); float R(float a, float b) => a + (float)random.NextDouble() * (b - a); int down = 0; var bad = "";
            for (int i = 0; i < 50; i++)
            {
                var place = Place.Monastery(); var c = new Climber(place, graph) { Checkpoint = 5 }; var rope = place.Ropes[0];
                var speed = Turned(R(-6f, 6f), Vector3.right) * R(3f, 8f); c.Hang(rope, speed);
                Play(c, graph, new Pilot(), 1, 20f, () => c.State != State.Rope && c.State != State.Air && c.Feet.x > 41f);
                if (c.Falls == 0 && c.Feet.x > 41f && c.Feet.y > 9.9f) down++; else bad += $"{speed} to {c.Feet} {c.State}; ";
            }
            TestContext.WriteLine($"landed {down} of 50. {bad}"); Assert.AreEqual(50, down, bad);
        }
    }
}

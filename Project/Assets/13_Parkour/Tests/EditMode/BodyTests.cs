// Miguel Rodríguez Gallego
using NUnit.Framework;
using UnityEngine;

namespace Gameplay.Parkour.Tests
{
    public class BodyTests
    {
        const float Dt = Climber.Dt;

        /// <summary> Distance to a stone, negative inside </summary>
        static float Signed(Stone s, Vector3 p)
        {
            var q = s.Local(p); float x = Mathf.Abs(q.x) - s.Half.x, y = Mathf.Abs(q.y) - s.Half.y, z = Mathf.Abs(q.z) - s.Half.z;
            if (x <= 0f && y <= 0f && z <= 0f) return Mathf.Max(x, Mathf.Max(y, z));
            return s.Distance(p);
        }

        static float Nearest(World w, Vector3 p)
        {
            float best = 1f;
            foreach (var s in w.Stones)
            {
                if (s.Gone || p.x < s.Min.x - 0.3f || p.x > s.Max.x + 0.3f || p.y < s.Min.y - 0.3f || p.y > s.Max.y + 0.3f || p.z < s.Min.z - 0.3f || p.z > s.Max.z + 0.3f) continue;
                best = Mathf.Min(best, Signed(s, p));
            }
            return best;
        }

        struct Tally
        {
            public float Worst, Sum; public int Count; public string Where;
            public void Add(float v, string where) { Sum += v; Count++; if (v > Worst) { Worst = v; Where = where; } }
            public override string ToString() => $"worst {Worst * 100f:0.00} cm, mean {(Count > 0 ? Sum / Count : 0f) * 100f:0.00} cm over {Count} ({Where})";
        }

        [Test]
        public void HandsAndFeetStayOnTheStoneAndNoJointJumps()
        {
            var place = Place.Monastery(); var ledges = LedgeFinder.Find(place.World); var g = new Graph(); var run = g.Build(place.World, ledges, place.Ropes, 1e9f); while (run.MoveNext()) { }
            var c = new Climber(place, g); var pilot = new Pilot(); var rig = new Rig(new Characters.Body(Rig.Courier())); var poser = new Poser(rig); var o = poser.Out;
            var grip = new Tally(); var hand = new Tally(); var sink = new Tally(); var sole = new Tally(); var sole2 = new Tally(); var slip = new Tally(); var rope = new Tally(); var jump = new Tally(); var change = new Tally();
            var last = new Vector3[Bones.Count]; var moved = new Vector3[Bones.Count]; bool has = false; var was = c.State; var feet = c.Feet; var plant = new Vector3[2]; var planted = new bool[2];
            // How far the middle of each part gets into stone, state by state
            var inside = new System.Collections.Generic.Dictionary<State, Tally>();
            var parts = new[] { (Bones.Hips, 0.09f), (Bones.Chest, 0.1f), (Bones.Head, 0.08f), (Bones.ForeR, 0.025f), (Bones.ForeL, 0.025f), (Bones.ShinR, 0.035f), (Bones.ShinL, 0.035f), (Bones.FootR, 0.02f), (Bones.FootL, 0.02f) };
            float bone = 0f, low = 180f, high = 0f; int since = 100, shorts = 0, holds = 0; float t = 0f;
            while (t < 150f && !c.Rang && c.Falls == 0)
            {
                var pad = pilot.Drive(c, g, c.World, Dt);
                c.Step(pad, Dt); t += Dt; poser.Step(c, c.World, Dt);
                string where = $"t {t:0.00} {c.State} {c.Feet:F1}";
                for (int i = 0; i < 2; i++)
                {
                    int w = i == 0 ? Bones.HandR : Bones.HandL, side = i == 0 ? 1 : -1; var at = o.At[w]; var turn = o.Turn[w];
                    if (o.Short[i] || o.Short[2 + i]) shorts++;
                    if (o.Held[i] || o.Planted[i]) holds++;
                    if (o.Held[i])
                    {
                        grip.Add((at - o.Goal[i]).magnitude, where);
                        if (o.Under[i] != null && !o.Under[i].Gone && c.State != State.Catch)
                        {
                            // The underside of the knuckles lies on the stone
                            var k = at + turn * new Vector3(0f, -0.0105f, 0.078f); float d = Signed(o.Under[i], k);
                            hand.Add(Mathf.Max(0f, d), where); sink.Add(Mathf.Max(0f, -d), where);
                        }
                    }
                    if (o.OnRope[i] && since > 30)
                    {
                        var p = at + turn * new Vector3(0f, -0.036f, 0.074f); var line = (c.Rope.Hands - c.Rope.Pivot).normalized; var d = p - c.Rope.Pivot;
                        rope.Add((d - line * Vector3.Dot(d, line)).magnitude, where);
                    }
                    int a = i == 0 ? Bones.ArmR : Bones.ArmL, l = i == 0 ? Bones.ThighR : Bones.ThighL, f = l + 2;
                    foreach (var (x, len) in new[] { (a, rig.UpperArm), (a + 1, rig.Forearm), (l, rig.Thigh), (l + 1, rig.Shin) }) bone = Mathf.Max(bone, Mathf.Abs((o.At[x + 1] - o.At[x]).magnitude - len));
                    foreach (var x in new[] { a, l }) { float angle = Vector3.Angle(o.At[x] - o.At[x + 1], o.At[x + 2] - o.At[x + 1]); low = Mathf.Min(low, angle); high = Mathf.Max(high, angle); }
                    if (o.Planted[i] && c.State != State.Shimmy)
                    {
                        float d = 1f;
                        foreach (var p in new[] { new Vector4(0f, -0.05f, -0.03f, 0.033f), new Vector4(0.008f, -0.045f, 0.075f, 0.036f), new Vector4(0.016f, -0.055f, 0.125f, 0.034f) })
                            d = Mathf.Min(d, Nearest(c.World, o.At[f] + o.Turn[f] * new Vector3(p.x * side, p.y, p.z)) - p.w);
                        if (c.State == State.Ground) sole.Add(Mathf.Abs(d), where); else if (c.State == State.Hang) sole2.Add(Mathf.Abs(d), where);
                    }
                    if (c.State == State.Ground && o.Planted[i] && planted[i] && new Vector2(c.Speed.x, c.Speed.z).magnitude > 0.3f)
                    {
                        // The ball of the foot stays put while the heel rises
                        var ball = o.At[f] + o.Turn[f] * new Vector3(0f, -0.075f, 0.09f); ball.y = 0f; slip.Add((ball - plant[i]).magnitude, where);
                    }
                    else { var ball = o.At[f] + o.Turn[f] * new Vector3(0f, -0.075f, 0.09f); ball.y = 0f; plant[i] = ball; }
                    planted[i] = o.Planted[i] && c.State == State.Ground;
                }
                inside.TryGetValue(c.State, out var deep);
                foreach (var (b, r) in parts)
                {
                    var p = o.At[b]; if (b == Bones.Head) p += o.Turn[b] * new Vector3(0f, 0.08f, 0.01f); if (b == Bones.Chest) p += o.Turn[b] * new Vector3(0f, 0.08f, 0f);
                    deep.Add(Mathf.Max(0f, r - Nearest(c.World, p)), $"t {t:0.00} {c.Feet:F1} bone {b}");
                }
                inside[c.State] = deep;
                if (c.State != was) since = 0; else since++;
                if (has && (c.Feet - feet).magnitude < 0.5f)
                    for (int b = 0; b < Bones.Count; b++)
                    {
                        var step = o.At[b] - c.Feet - last[b];
                        jump.Add(step.magnitude, where + " bone " + b);
                        if (since == 0) change.Add(Mathf.Max(0f, step.magnitude - moved[b].magnitude), where + " from " + was + " bone " + b);
                        moved[b] = step;
                    }
                for (int b = 0; b < Bones.Count; b++) last[b] = o.At[b] - c.Feet;
                has = true; was = c.State; feet = c.Feet;
            }
            TestContext.WriteLine($"held hand off its grip: {grip}\nknuckles above stone: {hand}\nknuckles into stone: {sink}\nboots on floor: {sole}\nboots on wall, hanging: {sole2}\nfoot slip: {slip}\nfist off rope: {rope}");
            foreach (var pair in inside) if (pair.Value.Worst > 0.01f) TestContext.WriteLine($"into stone, {pair.Key}: {pair.Value}");
            TestContext.WriteLine($"bone length error {bone * 1000f:0.000} mm, elbows and knees {low:0} to {high:0} degrees, out of reach {shorts} of {holds} steps resting\nlargest joint step: {jump}\nadded at a change of state: {change}");
            Assert.IsTrue(c.Rang, "the pilot did not finish");
            Assert.Less(shorts, holds * 0.01f); Assert.Less(grip.Worst, 0.005f); Assert.Less(rope.Worst, 0.02f); Assert.Less(bone, 0.0001f);
            Assert.GreaterOrEqual(low, 20f); Assert.LessOrEqual(high, 175f);
            Assert.Less(slip.Worst, 0.01f); Assert.Less(jump.Worst, 14f * Dt); Assert.Less(change.Worst, 0.02f);
        }
    }
}

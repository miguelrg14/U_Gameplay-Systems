// Miguel Rodríguez Gallego
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Gameplay.Portals.Tests
{
    public class PortalsTests
    {
        static void Near(Vector3 a, Vector3 b, float e, string what = "") => Assert.Less((a - b).magnitude, e, $"{what} {a} {b}");
        static Door Named(House h, string name, int hall) => h.Doors.First(d => d.Name == name && d.Hall == hall);
        static Body Man(House h, Vector3 at, float size = 1f) => new Body(h, false) { At = at, Size = size };
        static void Walk(Body b, Vector3 way, float seconds, bool jump = false) { for (float t = 0f; t < seconds; t += Body.Dt) { var d = b.Step(way, jump); if (d != null) way = Vector3.ProjectOnPlane(d.Rotation * way, b.Up).normalized; } }

        [Test]
        public void ThereAndBackIsTheSamePlace()
        {
            var h = new House(); var r = new System.Random(1); foreach (var d in h.Doors) for (int i = 0; i < 20; i++) { var p = d.At + new Vector3((float)r.NextDouble() - 0.5f, (float)r.NextDouble() - 0.5f, (float)r.NextDouble() - 0.5f) * 6f; Near(p, d.Other.Point(d.Point(p)), 1e-3f, d.Name); Near(d.Point(p), d.Map.MultiplyPoint3x4(p), 1e-3f, d.Name); var q = d.At + d.Out; Near(d.Point(q), d.Other.At - d.Other.Out * d.Scale, 1e-3f); Assert.AreEqual(1f, d.Scale * d.Other.Scale, 1e-5f); }
        }

        [Test]
        public void EveryDoorIsInItsWallAndCanBeWalkedThrough()
        {
            var h = new House(); foreach (var d in h.Doors)
            {
                Assert.Greater(d.Hosts.Count, 0, d.Name); var b = Man(h, d.At + d.Out * 0.9f - d.Up * (d.High * 0.5f - (Body.Eye + 0.02f) * d.High / 2.4f), d.High / 2.4f); b.Up = d.Up; int was = b.Crossings; if (d.High < 2f && d.Scale > 1f) { } for (int i = 0; i < 240 && b.Crossings == was; i++) b.Step(-d.Out, false); Assert.AreEqual(was + 1, b.Crossings, d.Name); Assert.AreEqual(d, b.Last); Assert.IsTrue(h.Halls[d.Other.Hall].Has(b.At, 0.1f), d.Name); Walk(b, Vector3.zero, 0.5f); Assert.IsTrue(b.Grounded, d.Name + " stands on the other side");
            }
        }

        [Test]
        public void ANaveOfTwentyFourMetresFitsInTheCupboard()
        {
            var h = new House(); var b = Man(h, h.Start); Walk(b, Vector3.forward, 1.5f); Assert.AreEqual(1, h.HallOf(b.At)); Walk(b, Vector3.right, 0.35f); Walk(b, Vector3.forward, 5.2f); Walk(b, Vector3.left, 0.45f); Walk(b, Vector3.forward, 2f); Assert.AreEqual(0, h.HallOf(b.At), $"{b.At}"); Assert.AreEqual(2, b.Crossings);
        }

        [Test]
        public void EachLapOfTheCorridorHalvesWhoWalksIt()
        {
            var h = new House(); var b = Man(h, new Vector3(200f, 1.65f, 0f)); for (int lap = 1; lap <= 4; lap++) { for (int i = 0; i < 120 * 60 && b.Crossings < lap; i++) b.Step(Vector3.forward, false); Assert.AreEqual(Mathf.Pow(0.5f, lap), b.Size, 1e-4f); Assert.AreEqual(b.Size * Body.Eye, b.At.y, b.Size * 0.25f, "stands on the floor"); }
            Walk(b, Vector3.back, 0.6f); Assert.AreEqual(1f / 8f, b.Size, 1e-4f, "and going back it grows"); for (int i = 0; i < 40; i++) Walk(b, Vector3.forward, 6f); Assert.Greater(b.Size, Body.Smallest);
        }

        [Test]
        public void TurningDoorsChangeWhatIsDown()
        {
            var h = new House(); var b = Man(h, new Vector3(302f, 1.65f, 4f)); for (int i = 0; i < 300 && b.Crossings == 0; i++) b.Step(Vector3.forward, false); Near(b.Up, Vector3.left, 1e-4f); Walk(b, Vector3.zero, 1f); Assert.IsTrue(b.Grounded); Assert.AreEqual(306f - Body.Eye, b.At.x, 0.05f, "stands on the wall"); Assert.AreEqual(4f, b.At.y, 0.3f);
            var q = new Body(h, true) { At = new Vector3(300f, 6f, 0f), Up = Vector3.right }; Walk(q, Vector3.zero, 3f); Assert.AreEqual(294f, q.At.x, 0.3f, "a ball thrown from there falls to the side");
        }

        [Test]
        public void DoorsKeepTheSpeed()
        {
            var h = new House(); Assert.IsTrue(h.Put(0, new Vector3(398f, 3f, -4.6f), Vector3.down)); Assert.IsTrue(h.Put(1, new Vector3(404f, 6f, -4f), new Vector3(0.4f, 0.2f, -1f)));
            var b = new Body(h, true) { At = h.Hand[0].At + Vector3.up * 4f }; while (b.Crossings == 0) b.Step(Vector3.zero, false); Assert.AreEqual(Mathf.Sqrt(2f * Body.Gravity * 4f), b.Speed.magnitude, 0.3f); Assert.Greater(b.Speed.z, 9f, "what fell now flies forward");
        }

        [Test]
        public void TheHighBlockIsReachedByFallingAndNotByWalking()
        {
            House Ready(bool low) { var h = new House(); Assert.IsTrue(h.Put(0, new Vector3(398f, 3f, -4.6f), Vector3.down)); Assert.IsTrue(low ? h.Put(1, new Vector3(397f, 1.6f, -4f), Vector3.back) : h.Put(1, new Vector3(404f, 6f, -4f), new Vector3(0.4f, 0.6f, -1f))); return h; }
            bool Reached(House h, Vector3 from, Vector3 speed) { var b = Man(h, from); b.Speed = speed; for (int i = 0; i < 120 * 4; i++) { b.Step(Vector3.zero, false); if (b.Grounded && b.At.y > 4f + 1.4f && b.At.x > 403f && b.At.z > -2.6f) return true; } return false; }
            var fling = Ready(false); Assert.IsTrue(Reached(fling, fling.Hand[0].At + Vector3.up * (4.64f + Body.Eye), Vector3.zero), "from the plank"); Assert.IsFalse(Reached(fling, fling.Hand[0].At + Vector3.up * (0.1f + Body.Eye), Vector3.zero), "a step is not enough"); var low = Ready(true); Assert.IsFalse(Reached(low, low.Hand[0].At + Vector3.up * (4.64f + Body.Eye), Vector3.zero), "by the low board");
            var run = new House(); var man = Man(run, new Vector3(394f, 4.64f + Body.Eye, -1.8f)); for (int i = 0; i < 480; i++) { man.Step(Vector3.right * 1.5f, man.At.x > 394.9f); Assert.IsFalse(man.Grounded && man.At.x > 403f && man.At.y > 5.4f, "jumping from the plank"); }
        }

        [Test]
        public void DoorsByHandOnlyGoWhereTheyFit()
        {
            var h = new House(); Assert.IsFalse(h.Put(0, h.Start, Vector3.back), "a wall without a board"); var r = new System.Random(3); int put = 0;
            for (int i = 0; i < 3000; i++) { var eye = new Vector3(392f + 16f * (float)r.NextDouble(), 1f + 7f * (float)r.NextDouble(), -7f + 4f * (float)r.NextDouble()); var dir = new Vector3((float)r.NextDouble() - 0.5f, (float)r.NextDouble() - 0.5f, (float)r.NextDouble() - 0.5f).normalized; if (!h.Put(i % 2, eye, dir)) continue; put++; var d = h.Hand[i % 2]; Assert.IsTrue(h.Boards.Any(b => { var q = Quaternion.Inverse(b.Rot) * (d.At - b.At); var u = Quaternion.Inverse(b.Rot) * d.Up; float w = Mathf.Abs(u.x) > 0.5f ? d.High : d.Wide, t = Mathf.Abs(u.x) > 0.5f ? d.Wide : d.High; return Mathf.Abs(q.z) < 0.05f && Mathf.Abs(q.x) + w * 0.5f <= b.Wide * 0.5f + 1e-3f && Mathf.Abs(q.y) + t * 0.5f <= b.High * 0.5f + 1e-3f; })); if (h.Hand[1 - i % 2] is Door o && Vector3.Dot(o.Out, d.Out) > 0.9f) Assert.Greater((o.At - d.At).magnitude, d.Wide - 0.01f); }
            Assert.Greater(put, 300);
        }

        [Test]
        public void LookingThroughADoorIsLookingFromTheOther()
        {
            var h = new House(); Assert.IsTrue(h.Look(h.Start, new Vector3(0f, -0.1f, 1f), out var at, out _, out int block, out _)); Assert.AreEqual(1, h.Blocks[block].Hall, "the look goes into the nave"); Assert.IsTrue(h.Halls[1].Has(at, 0.1f)); var lane = Named(h, "Lap", 2); Assert.IsNotNull(lane);
            Assert.IsFalse(h.Look(new Vector3(200f, 0.6f, 0f), Vector3.forward, out _, out _, out _, out _), "the corridor has no end");
        }

        [Test]
        public void NobodyGetsOutOfTheHouse()
        {
            var r = new System.Random(5); float F(float a, float b) => a + (b - a) * (float)r.NextDouble(); int doors = 0;
            for (int n = 0; n < 60; n++)
            {
                var h = new House(); h.Put(0, new Vector3(F(397f, 401f), 3f, F(-6f, -3f)), new Vector3(F(-0.5f, 0.5f), n % 2 == 0 ? -1f : 1f, F(-0.3f, 0.3f))); h.Put(1, new Vector3(404f, 5f, -4f), new Vector3(F(-1f, 0.5f), F(-0.3f, 0.4f), -1f)); bool ball = n % 3 == 0; int hall = n % 5; var hl = h.Halls[hall]; var b = new Body(h, ball) { At = new Vector3((hl.Min.x + hl.Max.x) * 0.5f + (hall == 0 ? 3f : 0f), 1.8f, (hl.Min.z + hl.Max.z) * 0.5f - 1f) }; var want = Vector3.zero;
                for (int i = 0; i < 120 * 20; i++) { if (i % 90 == 0) { want = new Vector3(F(-1f, 1f), F(-1f, 1f), F(-1f, 1f)); if (i / 90 % 3 != 0) { Door to = null; foreach (var q in h.Doors) if (q.Hall == h.HallOf(b.At) && (to == null || r.Next(2) == 0)) to = q; if (to != null) want = to.At - to.Out * 0.5f - b.At; } want = Vector3.ProjectOnPlane(want, b.Up).normalized * 1.5f; if (ball) b.Speed += new Vector3(F(-9f, 9f), F(-9f, 9f), F(-9f, 9f)) * b.Size; } var d = b.Step(ball ? Vector3.zero : want, i % 70 == 0); if (d != null) { doors++; want = Vector3.ProjectOnPlane(d.Rotation * want, b.Up); } Assert.GreaterOrEqual(h.HallOf(b.At), 0, $"run {n}, step {i}, {b.At}, last {b.Last?.Name}"); Assert.IsFalse(float.IsNaN(b.At.x)); }
            }
            Debug.Log($"{doors} doors crossed"); Assert.Greater(doors, 100);
        }
    }
}

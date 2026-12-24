// Miguel Rodríguez Gallego
using System.Globalization;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Gameplay.Cameras.Tests
{
    public class CameraTests
    {
        const float Dt = 1f / 60f;

        static void Say(string text) => Debug.Log("CAM " + text);
        static string N(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        /// <summary> A path given by time alone, so every rate walks the same one </summary>
        static Actor Path(float t)
        {
            var feet = new Vector3(-6f + 3f * Mathf.Sin(t * 0.7f), 0f, -7f + 1.2f * Mathf.Sin(t * 1.3f));
            var velocity = new Vector3(3f * 0.7f * Mathf.Cos(t * 0.7f), 0f, 1.2f * 1.3f * Mathf.Cos(t * 1.3f));
            return new Actor { Feet = feet, Velocity = velocity, Yaw = Mathq.Yaw(velocity) };
        }

        static Vector3[] Trace(Cam cam, int rate, bool damping)
        {
            var scene = new Scene { Stage = new Stage() }; scene.Ideas.Damping = damping; scene.Hero = Path(0f);
            var director = new Director(scene) { Forced = cam };
            var marks = new Vector3[20]; director.Step(0f);
            for (int i = 1; i <= 10 * rate; i++)
            {
                scene.Hero = Path(i / (float)rate); director.Step(1f / rate);
                if (i % (rate / 2) == 0) marks[i / (rate / 2) - 1] = director.Clean.At;
            }
            return marks;
        }

        [Test]
        public void DampingTakesTheSamePathAtAnyRate()
        {
            foreach (var cam in new[] { Cam.Follow, Cam.Top, Cam.Side, Cam.Orbit })
            {
                var fine = Trace(cam, 144, true); float worst = 0f;
                foreach (int rate in new[] { 30, 60 })
                {
                    var path = Trace(cam, rate, true);
                    for (int i = 0; i < path.Length; i++) worst = Mathf.Max(worst, (path[i] - fine[i]).magnitude);
                }
                Say($"{cam}: path differs by at most {N(worst)} m between 30, 60 and 144 steps a second");
                Assert.Less(worst, cam == Cam.Orbit ? 0.25f : 0.05f, cam.ToString());
            }
        }

        [Test]
        public void ARateOfSmoothingIsExactForATargetInAStraightLine()
        {
            float once = Damp.Step(0f, 1f, 5f, 0.2f, 1f), many = 0f;
            for (int i = 0; i < 144; i++) many = Damp.Step(many, 1f + 4f * i / 144f, 1f + 4f * (i + 1) / 144f, 0.2f, 1f / 144f);
            Assert.AreEqual(once, many, 1e-4f);
        }

        struct Run { public float Framed, Jump, Turn, Accel; public int Inside, Cuts, Frames, Lost; public int Used; public float Loop, Closest; public string Where; }

        static Run Loop(bool simple, System.Action<Ideas> set = null)
        {
            var s = new Session(); set?.Invoke(s.Scene.Ideas);
            var run = new Run { Closest = 99f }; Shot last = default; Vector2 speed = default; int since = 0;
            for (int i = 0; i < 60 * 300 && s.Loops == 0; i++)
            {
                if (simple) s.Director.Forced = Cam.Simple;
                s.Step(default, Dt);
                var d = s.Director; var shot = d.Clean; run.Frames++; run.Used |= 1 << (int)d.Live.Id;
                if (s.Scene.Stage.Inside(shot.At, 0.1f)) run.Inside++;
                bool eyes = false; for (int k = 0; k < d.Layers; k++) eyes |= d.CameraAt(k).Id == Cam.First;
                float away = Vector3.Distance(shot.At, s.Hero.Head);
                if (!simple && !eyes && d.Live.Id != Cam.Cine && away < run.Closest) { run.Closest = away; run.Where = d.Live.Name + " at " + N(i * Dt) + " s, layers " + d.Layers; }
                if (!eyes && d.Live.Id != Cam.Cine)
                {
                    var p = shot.See(s.Hero.Chest, s.Scene.Aspect);
                    if (p.z > 0f && Mathf.Abs(p.x) < 0.7f && Mathf.Abs(p.y) < 0.7f && s.Scene.Stage.Sees(shot.At, s.Hero.Chest)) run.Framed++; else run.Lost++;
                }
                if (d.Cut) { run.Cuts++; since = 0; }
                else if (i > 0)
                {
                    float jump = (shot.At - last.At).magnitude, yaw = Mathf.DeltaAngle(last.Yaw, shot.Yaw), pitch = shot.Pitch - last.Pitch;
                    run.Jump = Mathf.Max(run.Jump, jump); var v = new Vector2(yaw, pitch) / Dt; run.Turn = Mathf.Max(run.Turn, v.magnitude);
                    if (since > 1) run.Accel = Mathf.Max(run.Accel, (v - speed).magnitude / Dt);
                    speed = v; since++;
                }
                last = shot;
            }
            run.Framed /= Mathf.Max(1f, run.Framed + run.Lost); run.Loop = run.Frames * Dt;
            return run;
        }

        [Test]
        public void TheLoopVisitsEveryCameraAndKeepsTheCourierFramed()
        {
            var system = Loop(false); var simple = Loop(true);
            Say($"loop of {N(system.Loop)} s, {system.Cuts} cuts; courier in the soft zone and seen: system {N(system.Framed * 100f)} %, simple camera {N(simple.Framed * 100f)} %");
            for (int c = 0; c <= (int)Cam.Cine; c++) Assert.IsTrue((system.Used & (1 << c)) != 0, "never used " + (Cam)c);
            Assert.Greater(system.Framed, 0.97f); Assert.Less(simple.Framed, 0.85f);
        }

        [Test]
        public void TheCameraIsNeverInAWallAndNeverJumpsButAtCuts()
        {
            var run = Loop(false);
            Say($"frames inside a wall {run.Inside}; greatest step {N(run.Jump * 100f)} cm, turn {N(run.Turn)} deg/s, turn acceleration {N(run.Accel)} deg/s2");
            Say($"closest to the courier's head, first person and film apart: {N(run.Closest)} m ({run.Where})");
            Assert.AreEqual(0, run.Inside); Assert.Greater(run.Closest, 1f);
            Assert.Less(run.Jump, 0.3f); Assert.Less(run.Turn, 260f); Assert.Less(run.Accel, 2500f);
        }

        [Test]
        public void ItStaysOutOfWallsWithAnybodyAtTheStick()
        {
            var s = new Session(); var random = new System.Random(7); var pad = new Pad(); int inside = 0; s.Auto = false;
            for (int i = 0; i < 60 * 240; i++)
            {
                if (i % 50 == 0) pad = new Pad { Stick = new Vector2((float)random.NextDouble() * 2f - 1f, (float)random.NextDouble() * 2f - 1f), Run = random.Next(3) == 0 };
                pad.LookX = i % 400 < 60 ? 3f : 0f;
                if (i % 2400 == 0) { s.Auto = true; s.Resume(); s.Auto = false; }
                s.Step(pad, Dt); if (s.Scene.Stage.Inside(s.Director.Clean.At, 0.08f)) inside++;
            }
            Assert.AreEqual(0, inside);
        }

        [Test]
        public void WhiskersAndSlowReturnDoWhatTheySay()
        {
            var stage = new Stage(); stage.Box(-0.06f, 0.06f, 0f, 3f, -2.06f, -1.94f, Color.white, Kind.Post);
            var scene = new Scene { Stage = stage, Hero = new Actor() }; var orbit = new Orbit();
            for (int i = 0; i < 30; i++) orbit.Step(scene, Dt);
            float open = orbit.Arm; Assert.AreEqual(orbit.Length, open, 0.01f, "a thin post pulls the camera in");
            stage.Box(-3f, 3f, 0f, 4f, -2f, -1.8f, Color.white);
            int frames = 0; while (orbit.Arm > 1.8f && frames < 100) { orbit.Step(scene, Dt); frames++; }
            Assert.Less(frames, 3, "comes in at once");
            stage.Solids.RemoveAt(stage.Solids.Count - 1); float near = orbit.Arm;
            for (int i = 0; i < 27; i++) orbit.Step(scene, Dt);
            float half = (orbit.Arm - near) / (open - near);
            Say($"after 0.45 s it is {N(half * 100f)} % of the way back out"); Assert.AreEqual(0.5f, half, 0.05f);
        }

        [Test]
        public void GroupFramingHoldsEverybody()
        {
            var random = new System.Random(3); var points = new Vector3[8]; float tightest = 0f;
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            for (int k = 0; k < 2000; k++)
            {
                int n = 2 + random.Next(7); for (int i = 0; i < n; i++) points[i] = new Vector3(R(-5f, 5f), R(0f, 2f), R(-5f, 5f));
                float yaw = R(0f, 360f), pitch = R(-10f, 60f), field = R(25f, 70f), aspect = R(0.8f, 2.4f);
                var shot = new Shot { Yaw = yaw, Pitch = pitch, Field = field };
                shot.At = Mathq.Fit(points, n, 0.3f, yaw, pitch, field, aspect, 0.9f, 0.5f, out _);
                float worst = 0f;
                for (int i = 0; i < n; i++)
                {
                    var p = shot.See(points[i], aspect); Assert.Greater(p.z, 0.29f);
                    worst = Mathf.Max(worst, Mathf.Abs(p.x), Mathf.Abs(p.y));
                }
                Assert.Less(worst, 0.9001f); tightest = Mathf.Max(tightest, worst);
            }
            Say($"2000 random groups: nobody past {N(tightest)} of the picture");
        }

        [Test]
        public void BlendsStartAndEndExactlyAndKeepTheHorizonAndTheCourier()
        {
            var director = new Director(new Scene { Stage = new Stage() }); var random = new System.Random(11);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            var point = new Vector3(0f, 1f, 0f); int fair = 0, plain = 0;
            for (int k = 0; k < 500; k++)
            {
                Shot Make()
                {
                    var s = new Shot { Field = R(35f, 70f) };
                    s.At = point - Mathq.Ahead(R(0f, 360f), R(-5f, 60f)) * R(2.5f, 8f);
                    s.Place(point, R(-0.6f, 0.6f), R(-0.6f, 0.6f), 1.3f); return s;
                }
                Shot a = Make(), b = Make(), start = director.Mix(a, b, 0f, 1.3f, point, true), end = director.Mix(a, b, 1f, 1.3f, point, true);
                Assert.Less((start.At - a.At).magnitude + (end.At - b.At).magnitude, 1e-5f);
                Assert.Less(Vector3.Angle(start.Forward, a.Forward) + Vector3.Angle(end.Forward, b.Forward), 0.1f);
                bool kept = true, keptPlain = true;
                for (int i = 1; i < 20; i++)
                {
                    var m = director.Mix(a, b, i / 20f, 1.3f, point, true); var q = director.Mix(a, b, i / 20f, 1.3f, point, false);
                    Assert.AreEqual(0f, m.Roll); Assert.Greater(m.Up.y, 0f);
                    var p = m.See(point, 1.3f); if (p.z <= 0f || Mathf.Abs(p.x) > 0.7f || Mathf.Abs(p.y) > 0.7f) kept = false;
                    var o = q.See(point, 1.3f); if (o.z <= 0f || Mathf.Abs(o.x) > 0.7f || Mathf.Abs(o.y) > 0.7f) keptPlain = false;
                }
                if (kept) fair++; if (keptPlain) plain++;
            }
            Say($"500 random pairs: courier kept all the way in {fair} fair blends and {plain} plain ones");
            Assert.AreEqual(500, fair); Assert.Less(plain, 450);
        }

        [Test]
        public void CinematicModeOnlyCrossesTheLineByMoving()
        {
            var s = new Session(); s.Auto = false; s.Step(default, Dt); s.Cinematic = true;
            var cinema = s.Director.Cinema; int side = 0, cuts = 0, crossed = 0, atCuts = 0; float headRoom = 0f;
            for (int i = 0; i < 60 * 40; i++)
            {
                s.Step(default, Dt);
                int now = cinema.SideOf(s.Director.Clean.At);
                if (i > 120 && side != 0 && now != side) { crossed++; if (s.Director.Cut) atCuts++; else Assert.IsTrue(cinema.Moving, "crossed while not moving"); }
                side = now;
                if (s.Director.Cut)
                {
                    cuts++; var c = cinema.Best[0]; Assert.IsFalse(c.Crosses); Assert.IsFalse(c.Blocked);
                    Assert.Greater(c.Thirds, 0.5f); Assert.Greater(c.Head, 0.5f);
                }
            }
            Say($"{cuts} cuts, the line crossed {crossed} times, all while moving; {cinema.Tried} shots tried for a line");
            Assert.Greater(cuts, 8); Assert.Greater(crossed, 0); Assert.AreEqual(0, atCuts);
        }

        [Test]
        public void ShakeFadesToExactlyNothing()
        {
            var shake = new Shake { Strength = 1f }; var rest = new Shot { At = new Vector3(1f, 2f, 3f), Yaw = 30f, Pitch = 5f, Field = 50f };
            shake.Add(1f); float most = 0f; int frames = 0;
            while (shake.Trauma > 0f && frames < 600) { var s = rest; shake.Step(ref s, Dt); most = Mathf.Max(most, (s.At - rest.At).magnitude); frames++; }
            var after = rest; shake.Step(ref after, Dt);
            Assert.AreEqual(rest.At.x, after.At.x); Assert.AreEqual(rest.Yaw, after.Yaw); Assert.AreEqual(rest.Pitch, after.Pitch); Assert.AreEqual(0f, after.Roll);
            Say($"full trauma moves up to {N(most * 100f)} cm and is gone after {N(frames * Dt)} s");
            Assert.Greater(most, 0.03f); Assert.Less(frames * Dt, 1f);
        }

        [Test]
        public void AStepMakesNoGarbage()
        {
            var s = new Session(); for (int i = 0; i < 600; i++) s.Step(default, Dt);
            Assert.That(() => { for (int i = 0; i < 3000; i++) s.Step(default, Dt); }, Is.Not.AllocatingGCMemory());
        }
    }
}

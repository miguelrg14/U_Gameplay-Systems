// Miguel Rodríguez Gallego
using NUnit.Framework;
using UnityEngine;

namespace Gameplay.Parkour.Tests
{
    public class EyeTests
    {
        [Test]
        public void TheCameraSeesTheCourierAllTheWayUpAndTurnsWithoutJerks()
        {
            var place = Place.Monastery(); var ledges = LedgeFinder.Find(place.World); var g = new Graph(); var run = g.Build(place.World, ledges, place.Ropes, 1e9f); while (run.MoveNext()) { }
            var c = new Climber(place, g); var pilot = new Pilot(); var eye = new Eye { Place = place };
            const float Dt = Climber.Dt; float rang = 1e9f, t = 0f, yawSpeed = 0f, pitchSpeed = 0f, worst = 0f, fastest = 0f, near = 99f, field = 0f; var was = Vector2.zero; int steps = 0, hidden = 0, inside = 0, close = 0;
            while (t < 150f && c.Falls == 0 && !(c.Rang && t > rang + 9f))
            {
                c.Step(pilot.Drive(c, g, c.World, Dt), Dt); t += Dt; if (c.Rang && rang > t) rang = t;
                var next = c.Goal != null && c.State == State.Air ? c.Goal.Point : c.Aim != null ? c.Aim.Point : place.Checks[Mathf.Min(c.Checkpoint + 1, place.Checks.Count - 1)].Feet;
                eye.Step(c.World, c, c.Feet, next, Dt); steps++;
                var d = eye.At - eye.Anchor; if (d.magnitude > 0.02f && c.World.Ray(eye.Anchor, d.normalized, d.magnitude, out _)) hidden++;
                if (c.World.Touches(eye.At, 0.1f)) inside++;
                if (eye.Distance < 1.5f) { close++; if (close % 20 == 0) TestContext.WriteLine($"CLOSE t {t:0.0} {c.State} {c.Feet:F1} d {eye.Distance:0.0} yaw {eye.Yaw:0} pitch {eye.Pitch:0}"); } near = Mathf.Min(near, eye.Distance); field = Mathf.Max(field, eye.Field);
                if (steps > 1)
                {
                    var speed = new Vector2(Mathf.DeltaAngle(was.x, eye.Yaw), eye.Pitch - was.y) / Dt;
                    if (steps > 2) worst = Mathf.Max(worst, Mathf.Max(Mathf.Abs(speed.x - yawSpeed), Mathf.Abs(speed.y - pitchSpeed)) / Dt);
                    yawSpeed = speed.x; pitchSpeed = speed.y; fastest = Mathf.Max(fastest, speed.magnitude);
                }
                was = new Vector2(eye.Yaw, eye.Pitch);
            }
            TestContext.WriteLine($"camera over {steps} steps: hidden {hidden}, inside stone {inside}, closer than 1.5 m {close}, nearest {near:0.00} m, turning gains at most {worst:0} deg/s2, fastest {fastest:0} deg/s");
            Assert.IsTrue(c.Rang, "the pilot did not finish");
            Assert.AreEqual(0, hidden); Assert.AreEqual(0, inside);
            Assert.Less(worst, Eye.Spin * 1.3f); Assert.Less(fastest, Eye.Fastest * 1.3f); Assert.Less(close, steps * 0.03f);
        }
    }
}

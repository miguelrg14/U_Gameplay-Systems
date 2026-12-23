// Miguel Rodríguez Gallego
using NUnit.Framework;
using UnityEngine;

namespace Gameplay.Parkour.Tests
{
    public class ScarfTests
    {
        [Test]
        public void TheScarfTrailsBehindAndBelowAllTheWayUp()
        {
            var place = Place.Monastery(); var ledges = LedgeFinder.Find(place.World); var g = new Graph(); var run = g.Build(place.World, ledges, place.Ropes, 1e9f); while (run.MoveNext()) { }
            var c = new Climber(place, g); var pilot = new Pilot(); var poser = new Poser(new Rig(new Gameplay.Characters.Body(Rig.Courier())));
            float high = -9f, ahead = -9f, steep = 0f, t = 0f; int steps = 0;
            while (t < 150f && !c.Rang)
            {
                c.Step(pilot.Drive(c, g, c.World, Climber.Dt), Climber.Dt); poser.Step(c, c.World, Climber.Dt); t += Climber.Dt;
                // tumbling and falling turn him head over heels: no rule holds there
                if (t < 0.5f || c.State == State.Roll || c.State == State.Fall) continue;
                var s = poser.Out; var headTurn = s.Turn[Bones.Head]; var head = s.At[Bones.Head] + headTurn * Vector3.up * 0.07f; var face = headTurn * Vector3.forward; face.y = 0f; face = face.normalized;
                float crown = head.y + 0.11f; steps++;
                foreach (var tail in poser.Threads.Tails)
                    for (int i = 1; i < tail.Length; i++)
                    {
                        high = Mathf.Max(high, tail[i].y - crown); steep = Mathf.Max(steep, 90f - Vector3.Angle(Vector3.up, tail[i] - tail[i - 1]));
                        if (Mathf.Abs(tail[i].y - head.y) < 0.12f && (tail[i] - head).sqrMagnitude < 0.09f) ahead = Mathf.Max(ahead, Vector3.Dot(tail[i] - head, face));
                    }
            }
            TestContext.WriteLine($"scarf over {steps} steps: highest {high * 100f:0.0} cm from the crown, furthest ahead by the face {ahead * 100f:0.0} cm, steepest rise {steep:0} degrees");
            Assert.IsTrue(c.Rang);
            Assert.LessOrEqual(high, 0.05f); Assert.LessOrEqual(ahead, 0.02f);
        }
    }
}

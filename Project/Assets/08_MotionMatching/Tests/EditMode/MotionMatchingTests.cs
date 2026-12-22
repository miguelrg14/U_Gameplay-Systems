// Miguel Rodríguez Gallego
using NUnit.Framework;
using UnityEngine;
using Is = UnityEngine.TestTools.Constraints.Is;
using UnityEngine.TestTools.Constraints;

namespace Gameplay.MotionMatching.Tests
{
    public class MotionMatchingTests
    {
        static readonly MotionData data = new MotionData(6, 30, 1);
        static readonly Matcher matcher = new Matcher(data);

        static Vector2 Foot(int frame, int side)
        {
            int o = frame * PoseMap.Size + PoseMap.Foot(side);
            return data.Path[frame] + Springs.Out(new Vector2(data.Pose[o], data.Pose[o + 2]), data.Yaw[frame]);
        }

        struct Drive
        {
            public float Slip, Apart, WorstApart, WorstHand;
            public int Jumps;
        }

        static Drive Go(bool inertial, bool feet, int seconds = 40)
        {
            var walker = new Walker(matcher) { Inertial = inertial, LockFeet = feet };
            var random = new System.Random(3);
            Vector2 goal = default;
            float yaw = 0;
            var result = new Drive();
            int planted = 0, hand = PoseMap.Hand(0) + 2;
            for (int i = 0; i < seconds * 60; i++)
            {
                if (i % 90 == 0)
                {
                    double what = random.NextDouble();
                    yaw = Springs.Wrap((float)random.NextDouble() * 6.28f);
                    goal = Springs.Heading(yaw) * (what < 0.2 ? 0 : what < 0.6 ? MotionData.Walk : MotionData.Run);
                }
                float before = walker.Pose[hand];
                walker.Step(goal, yaw);
                result.WorstHand = Mathf.Max(result.WorstHand, Mathf.Abs(walker.Pose[hand] - before) * 60);
                float apart = (walker.Wanted - walker.Position).magnitude;
                result.Apart += apart / (seconds * 60);
                result.WorstApart = Mathf.Max(result.WorstApart, apart);
                for (int side = 0; side < 2; side++)
                    if (walker.Planted(side))
                    {
                        result.Slip += walker.Slip[side];
                        planted++;
                    }
            }
            result.Slip /= planted;
            result.Jumps = walker.Jumps;
            return result;
        }

        [Test]
        public void ASpring_TakesTheSamePath_InOneStepOrMany()
        {
            Vector2 a = default, va = new Vector2(1, 0), aa = default, b = a, vb = va, ab = aa, goal = new Vector2(0, 3);
            Springs.Move(ref a, ref va, ref aa, goal, 0.2f, 0.5f);
            for (int i = 0; i < 50; i++) Springs.Move(ref b, ref vb, ref ab, goal, 0.2f, 0.01f);
            Assert.Less((a - b).magnitude, 1e-4f);
            Assert.Less((va - vb).magnitude, 1e-3f);
        }

        [Test]
        public void ASpringForAngles_GoesTheShortWay()
        {
            float yaw = 3, rate = 0;
            for (int i = 0; i < 20; i++)
            {
                Springs.Turn(ref yaw, ref rate, -3, 0.2f, 0.02f);
                Assert.Greater(Mathf.Abs(yaw), 2.9f);
            }
            for (int i = 0; i < 100; i++) Springs.Turn(ref yaw, ref rate, -3, 0.2f, 0.02f);
            Assert.AreEqual(-3, yaw, 1e-3f);
        }

        [Test]
        public void InTheRecordings_PlantedFeetDoNotMove()
        {
            int planted = 0;
            for (int f = 1; f < data.Frames; f++)
            {
                if (f % data.PerTake == 0) continue;
                for (int side = 0; side < 2; side++)
                {
                    if (!data.Contact[f * 2 + side] || !data.Contact[(f - 1) * 2 + side]) continue;
                    planted++;
                    Assert.Less((Foot(f, side) - Foot(f - 1, side)).magnitude, 1e-4f, $"frame {f}");
                }
            }
            Assert.Greater(planted, data.Frames / 2);
        }

        [Test]
        public void TheRecordings_CoverStandingWalkingAndRunning()
        {
            int still = 0, walk = 0, run = 0, left = 0, right = 0;
            for (int f = 0; f < data.Frames; f++)
            {
                float v = data.Velocity[f].magnitude;
                if (v < 0.1f) still++;
                if (Mathf.Abs(v - MotionData.Walk) < 0.2f) walk++;
                if (Mathf.Abs(v - MotionData.Run) < 0.3f) run++;
                if (data.TurnRate[f] < -1) left++;
                if (data.TurnRate[f] > 1) right++;
            }
            foreach (int n in new[] { still, walk, run, left, right }) Assert.Greater(n, 400);
        }

        [Test]
        public void SkippingBoxes_FindsTheSameAsLookingAtEverything()
        {
            var random = new System.Random(5);
            var query = new float[Matcher.Size];
            Vector2[] places = new Vector2[3], ways = new Vector2[3];
            int looked = 0;
            for (int i = 0; i < 200; i++)
            {
                for (int k = 0; k < 3; k++)
                {
                    places[k] = new Vector2((float)random.NextDouble() * 2 - 1, (float)random.NextDouble() * 3) * (k + 1) * 0.4f;
                    ways[k] = Springs.Heading((float)random.NextDouble() * 4 - 2);
                }
                matcher.Query(random.Next(data.Frames), places, ways, query);
                float a = float.MaxValue, b = float.MaxValue;
                int fast = matcher.Search(query, ref a);
                looked += matcher.Looked;
                int slow = matcher.Search(query, ref b, false);
                Assert.AreEqual(slow, fast);
                Assert.AreEqual(b, a);
                Assert.AreEqual(matcher.Cost(fast, query), a, 1e-2f);
            }
            Assert.Less(looked / 200f, data.Frames * 0.5f);
        }

        [Test]
        public void AskedForItsOwnFuture_AFrameFindsItself()
        {
            var query = new float[Matcher.Size];
            Vector2[] places = new Vector2[3], ways = new Vector2[3];
            foreach (int f in new[] { 200, 1500, 4000, 7777 })
            {
                for (int k = 0; k < 3; k++)
                {
                    int then = f + 20 * (k + 1);
                    places[k] = Springs.In(data.Path[then] - data.Path[f], data.Yaw[f]);
                    ways[k] = Springs.Heading(data.Yaw[then] - data.Yaw[f]);
                }
                matcher.Query(f, places, ways, query);
                float best = float.MaxValue;
                int found = matcher.Search(query, ref best);
                Assert.Less(best, 1e-3f);
                Assert.LessOrEqual(matcher.Cost(f, query), 1e-3f, $"{found} is as good as {f}");
            }
        }

        [Test]
        public void TheBody_GoesWhereItIsAsked()
        {
            var drive = Go(true, true);
            Assert.Less(drive.Apart, 0.15f);
            Assert.Less(drive.WorstApart, 0.8f);
            Assert.Greater(drive.Jumps, 40);
        }

        [Test]
        public void FadingTheDifference_HidesTheJumps()
        {
            Assert.Less(Go(true, false).WorstHand * 3, Go(false, false).WorstHand);
        }

        [Test]
        public void HoldingFeet_StopsThemFromSliding()
        {
            float held = Go(true, true).Slip, free = Go(true, false).Slip;
            Assert.Less(held, 0.02f, "under two centimetres a second");
            Assert.Less(held * 8, free);
        }

        [Test]
        public void ItNeverRunsOffTheEndOfATake()
        {
            var walker = new Walker(matcher) { SearchEvery = 100 };
            for (int i = 0; i < 60 * 120; i++)
            {
                int before = walker.Frame;
                walker.Step(Springs.Heading(0) * MotionData.Run, 0);
                if (walker.Frame == before + 1) Assert.AreEqual(before / data.PerTake, walker.Frame / data.PerTake);
            }
        }

        [Test]
        public void SteppingAllocatesNothing()
        {
            var walker = new Walker(matcher);
            for (int i = 0; i < 120; i++) walker.Step(new Vector2(0, 1.4f), 0);
            Assert.That(() =>
            {
                for (int i = 0; i < 60; i++) walker.Step(new Vector2(0, 1.4f), 0);
            }, Is.Not.AllocatingGCMemory());
        }
    }
}

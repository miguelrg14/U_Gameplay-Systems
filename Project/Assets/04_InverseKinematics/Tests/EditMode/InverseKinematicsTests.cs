// Miguel Rodríguez Gallego
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Gameplay.InverseKinematics.Tests
{
    public class InverseKinematicsTests
    {
        static Chain Arm(int bones = 5, float limit = 180f) =>
            new Chain(Vector2.zero, new[] { 1.2f, 1f, 0.9f, 0.8f, 0.6f, 0.5f }[..bones], Vector2.up) { AngleLimit = limit };

        static void AssertLengthsKept(Chain chain)
        {
            for (int i = 0; i < chain.Bones; i++)
                Assert.AreEqual(chain.Lengths[i], Vector2.Distance(chain.Joints[i], chain.Joints[i + 1]), 1e-3f, $"bone {i}");
            Assert.AreEqual(Vector2.zero, chain.Base, "the base stays put");
        }

        delegate SolveResult Solver(Chain chain, Vector2 target, float tolerance, int iterations);

        static IEnumerable<Vector2> Targets(int count, float radius)
        {
            var random = new System.Random(4);
            for (int i = 0; i < count; i++)
            {
                float angle = (float)random.NextDouble() * Mathf.PI * 2f, r = radius * Mathf.Sqrt((float)random.NextDouble());
                yield return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r;
            }
        }

        [Test]
        public void BothSolversReachTargetsAndFabrikNeedsFarFewerIterations()
        {
            var reachedBy = new int[2];
            var iterationsBy = new float[2];
            int total = 0;
            var solvers = new Solver[] { Fabrik.Solve, Ccd.Solve };
            var arms = new[] { Arm(), Arm() };
            foreach (var target in Targets(200, arms[0].Reach * 0.95f))
            {
                if (target.magnitude < 0.5f) continue; // the tip cannot fold back onto the base
                total++;
                for (int s = 0; s < 2; s++)
                {
                    var result = solvers[s](arms[s], target, 1e-3f, 60);
                    if (result.Reached) reachedBy[s]++;
                    iterationsBy[s] += result.Iterations;
                    AssertLengthsKept(arms[s]);
                }
            }
            Debug.Log($"FABRIK reached {reachedBy[0]}/{total} in {iterationsBy[0] / total:0.0} iterations on average; CCD {reachedBy[1]}/{total} in {iterationsBy[1] / total:0.0}");
            Assert.Greater(reachedBy[0], total * 0.97f, "FABRIK reaches nearly every target within 1 mm");
            Assert.Greater(reachedBy[1], total * 0.6f, "CCD reaches most");
            Assert.Less(iterationsBy[0] * 3f, iterationsBy[1], "FABRIK needs a third of the iterations or fewer");
        }

        [Test]
        public void OutOfReachTheChainPointsStraightAtTheTarget()
        {
            foreach (Solver solve in new Solver[] { Fabrik.Solve, Ccd.Solve })
            {
                var arm = Arm();
                var target = new Vector2(10f, 3f);
                var result = solve(arm, target, 1e-3f, 60);
                Assert.IsFalse(result.Reached);
                Vector2 dir = target.normalized;
                for (int i = 1; i <= arm.Bones; i++)
                    Assert.Less(Vector2.Distance(arm.Joints[i], dir * Vector2.Distance(arm.Joints[i], Vector2.zero)), 0.02f, "every joint on the line");
                Assert.AreEqual(target.magnitude - arm.Reach, result.Error, 0.01f);
            }
            Assert.AreEqual(1, Fabrik.Solve(Arm(), new Vector2(10f, 3f), 1e-3f, 60).Iterations, "FABRIK lays it straight at once");
        }

        [Test]
        public void JointLimitsAreRespected()
        {
            var reached = new int[2];
            var solvers = new Solver[] { Fabrik.Solve, Ccd.Solve };
            for (int s = 0; s < 2; s++)
            {
                var solve = solvers[s];
                var arm = Arm(6, 40f);
                foreach (var target in Targets(200, arm.Reach))
                {
                    if (solve(arm, target, 1e-2f, 60).Reached) reached[s]++;
                    for (int i = 0; i < arm.Bones; i++)
                        Assert.LessOrEqual(Mathf.Abs(arm.Bend(i)), 40f + 0.05f, $"joint {i}");
                    AssertLengthsKept(arm);
                }
            }
            Debug.Log($"With 40° limits: FABRIK reached {reached[0]}/200, CCD {reached[1]}/200");
            // Clamping one joint at a time is not a full solver: both stop short of targets the arm could in principle reach
            Assert.Greater(reached[0], 20);
            Assert.Greater(reached[1], 20);
        }

        [Test]
        public void TwoBonesAreSolvedExactlyWithTheKneeOnTheChosenSide()
        {
            Vector2 hip = new Vector2(1f, 2f), foot = new Vector2(1.6f, 0.4f);
            Assert.IsTrue(TwoBone.Solve(hip, foot, 1f, 1.1f, 1f, out var knee, out var end));
            Assert.AreEqual(0f, Vector2.Distance(end, foot), 1e-5f);
            Assert.AreEqual(1f, Vector2.Distance(hip, knee), 1e-4f);
            Assert.AreEqual(1.1f, Vector2.Distance(knee, foot), 1e-4f);
            // +1 puts the knee to the left of hip → foot (counter-clockwise), −1 to the right
            Vector2 d = foot - hip;
            Assert.Greater(d.x * (knee - hip).y - d.y * (knee - hip).x, 0f);
            TwoBone.Solve(hip, foot, 1f, 1.1f, -1f, out var other, out _);
            Assert.Less(d.x * (other - hip).y - d.y * (other - hip).x, 0f);

            Assert.IsFalse(TwoBone.Solve(hip, hip + new Vector2(0f, -5f), 1f, 1.1f, 1f, out knee, out end));
            Assert.AreEqual(2.1f, Vector2.Distance(hip, end), 1e-3f, "out of reach: straight");
        }

        [Test]
        public void TheWalkerKeepsTwoFeetDownAndPlantedFeetStayPut()
        {
            float Ground(float x) => 0.5f * Mathf.Sin(x * 0.7f) + 0.3f * Mathf.Sin(x * 1.9f);
            var walker = new Walker(Ground, 0f);
            var plantedAt = new Vector2?[walker.Legs.Length];
            const float dt = 1f / 60f;
            for (int frame = 0; frame < 600; frame++)
            {
                walker.Step(dt);
                Assert.GreaterOrEqual(walker.PlantedCount, 2, $"frame {frame}");
                for (int i = 0; i < walker.Legs.Length; i++)
                {
                    var leg = walker.Legs[i];
                    if (!leg.Planted)
                    {
                        plantedAt[i] = null;
                        continue;
                    }
                    Assert.AreEqual(Ground(leg.Foot.x), leg.Foot.y, 1e-4f, "a planted foot is on the ground");
                    if (plantedAt[i].HasValue) Assert.AreEqual(plantedAt[i].Value, leg.Foot, "and does not slide");
                    plantedAt[i] = leg.Foot;
                    // The leg can reach its foot: the knee is a real solution
                    Assert.AreEqual(walker.LowerLength, Vector2.Distance(leg.Knee, leg.Foot), 0.05f);
                }
            }
            Assert.AreEqual(walker.Speed * 10f, walker.BodyX, 1e-2f);
            foreach (var leg in walker.Legs) Assert.Greater(leg.Steps, 5);
        }
    }
}

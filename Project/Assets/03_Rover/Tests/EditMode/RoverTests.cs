// Miguel Rodríguez Gallego
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Gameplay.Shared;

namespace Gameplay.Rover.Tests
{
    public class RoverTests
    {
        const float Dt = 0.01f;
        GameObject root;
        SimulationMode previousMode;

        static readonly Vector3[] Mounts =
        {
            new Vector3(-1.15f, -0.15f, 1.3f), new Vector3(1.15f, -0.15f, 1.3f),
            new Vector3(-1.15f, -0.15f, 0f), new Vector3(1.15f, -0.15f, 0f),
            new Vector3(-1.15f, -0.15f, -1.3f), new Vector3(1.15f, -0.15f, -1.3f),
        };
        static readonly float[] Steer = { 1f, 1f, 0f, 0f, -1f, -1f };

        [SetUp]
        public void SetUp()
        {
            previousMode = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            root = new GameObject("Test world");
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(root);
            Physics.simulationMode = previousMode;
        }

        void Ground(float tilt = 0f) =>
            LevelKit.Block(root.transform, "Ground", new Vector3(0f, -0.5f, 0f), new Vector3(400f, 1f, 400f), Quaternion.Euler(tilt, 0f, 0f), Color.gray);

        RaycastVehicle Rover(Vector3 position, VehicleSettings settings = null, Quaternion? rotation = null)
        {
            var go = new GameObject("Rover") { layer = 2 };
            go.transform.SetParent(root.transform);
            go.transform.SetPositionAndRotation(position, rotation ?? Quaternion.identity);
            var body = go.AddComponent<Rigidbody>();
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(2f, 0.5f, 3.1f);
            box.center = new Vector3(0f, 0.1f, 0f);
            body.centerOfMass = new Vector3(0f, -0.1f, 0f);
            Physics.SyncTransforms();
            return new RaycastVehicle(body, settings ?? new VehicleSettings(), Mounts, Steer);
        }

        static void Run(RaycastVehicle rover, float seconds, float throttle = 0f, float steer = 0f, bool brake = false, System.Action each = null)
        {
            for (int i = 0; i < Mathf.RoundToInt(seconds / Dt); i++)
            {
                rover.Step(throttle, steer, brake, Dt);
                Physics.Simulate(Dt);
                each?.Invoke();
            }
        }

        static float RestHeight(RaycastVehicle rover) =>
            rover.Settings.RestLength + rover.Settings.WheelRadius - rover.StaticCompression - Mounts[0].y;

        [Test]
        public void SettlesWithTheSpringsSaggingByMgOverNk()
        {
            Ground();
            var rover = Rover(new Vector3(0f, 0.9f, 0f), new VehicleSettings { DampingRatio = 1f });
            Run(rover, 3f, brake: true);
            Assert.AreEqual(6, rover.GroundedCount);
            float mean = 0f;
            foreach (var w in rover.Wheels) mean += w.Compression / 6f;
            Assert.AreEqual(rover.StaticCompression, mean, 0.03f * rover.StaticCompression);
            Assert.AreEqual(RestHeight(rover), rover.Body.position.y, 0.003f);
        }

        /// <summary> Height above rest after a small drop, and the times and values of its extremes </summary>
        List<(float time, float value)> Extremes(float dampingRatio, out float firstDip)
        {
            Ground();
            var settings = new VehicleSettings { DampingRatio = dampingRatio };
            var probe = Rover(new Vector3(50f, 5f, 50f), settings); // only to read the rest height
            float rest = RestHeight(probe);
            Object.DestroyImmediate(probe.Body.gameObject);
            var rover = Rover(new Vector3(0f, rest + 0.03f, 0f), settings);

            var samples = new List<(float, float)>();
            float time = 0f;
            Run(rover, 2f, brake: true, each: () =>
            {
                time += Dt;
                samples.Add((time, rover.Body.position.y - rest));
            });
            var extremes = new List<(float, float)>();
            for (int i = 1; i < samples.Count - 1; i++)
            {
                float a = samples[i - 1].Item2, b = samples[i].Item2, c = samples[i + 1].Item2;
                if ((b < a && b <= c) || (b > a && b >= c)) extremes.Add(samples[i]);
            }
            firstDip = extremes.Count > 0 ? extremes[0].Item2 : 0f;
            return extremes;
        }

        [Test]
        public void TheDampingRatioSetsTheBounce()
        {
            // Lightly damped: each extreme is e^(−ζπ/√(1−ζ²)) of the one before, half a damped period apart
            const float zeta = 0.2f;
            var light = Extremes(zeta, out float dip);
            Assert.Less(dip, -0.01f, "dips below rest first");
            Assert.GreaterOrEqual(light.Count, 4);
            float expectedRatio = Mathf.Exp(-zeta * Mathf.PI / Mathf.Sqrt(1f - zeta * zeta));
            float ratio = -light[1].value / light[0].value;
            Assert.AreEqual(expectedRatio, ratio, 0.06f, "rebound over dip");

            var rover = new VehicleSettings();
            float omega0 = Mathf.Sqrt(rover.Stiffness / (rover.Mass / 6f));
            float halfPeriod = Mathf.PI / (omega0 * Mathf.Sqrt(1f - zeta * zeta));
            Assert.AreEqual(halfPeriod, light[2].time - light[1].time, 0.05f * halfPeriod + Dt);

            Object.DestroyImmediate(root);
            root = new GameObject("Test world");
            // Critically damped, let go 3 cm above rest: it sinks to rest and never goes past it
            var critical = Extremes(1f, out _);
            float lowest = 0f;
            foreach (var (_, value) in critical) lowest = Mathf.Min(lowest, value);
            Assert.Greater(lowest, -0.05f * 0.03f);
        }

        [Test]
        public void SideGripStopsASideslip()
        {
            // Each rover in a world of its own: one simulation step moves every body in the scene
            float SideSpeedAfter(float grip)
            {
                Object.DestroyImmediate(root);
                root = new GameObject("Test world");
                Ground();
                var rover = Rover(new Vector3(0f, 0.85f, 0f), new VehicleSettings { LateralGrip = grip });
                Run(rover, 1f);
                rover.Body.linearVelocity = new Vector3(3f, 0f, 0f); // sideways
                Run(rover, 1f);
                return Mathf.Abs(rover.Body.linearVelocity.x);
            }
            Assert.Less(SideSpeedAfter(5000f), 0.1f);
            Assert.Greater(SideSpeedAfter(0f), 2.5f);
        }

        [Test]
        public void DrivesStraightAndSteersTowardTheInput()
        {
            Ground();
            var straight = Rover(new Vector3(0f, 0.85f, 0f));
            Run(straight, 4f, throttle: 1f);
            Assert.Greater(straight.ForwardSpeed, 6f);
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(0f, straight.Body.rotation.eulerAngles.y)), 2f);

            Object.DestroyImmediate(root);
            root = new GameObject("Test world");
            Ground();
            var turning = Rover(new Vector3(0f, 0.85f, 0f));
            float heading = 0f, last = 0f;
            Run(turning, 4f, throttle: 0.6f, steer: 1f, each: () =>
            {
                float now = turning.Body.rotation.eulerAngles.y;
                heading += Mathf.DeltaAngle(last, now);
                last = now;
            });
            Assert.Greater(heading, 45f, "steering right turns right (front and rear wheels turn opposite ways)");
        }

        [Test]
        public void BrakesHoldOnAGentleSlopeButNotOnASteepOne()
        {
            float Slide(float degrees)
            {
                Object.DestroyImmediate(root);
                root = new GameObject("Test world");
                Ground(-degrees); // rises toward +z
                var tilt = Quaternion.Euler(-degrees, 0f, 0f);
                var rover = Rover(tilt * new Vector3(0f, 0.85f, 0f), rotation: tilt);
                Run(rover, 1f, brake: true);
                Vector3 start = rover.Body.position;
                Run(rover, 3f, brake: true);
                return Vector3.Distance(start, rover.Body.position);
            }
            // μ = 1 holds up to 45°. The brake acts like a stiff damper, so a parked rover creeps a few cm per second
            Assert.Less(Slide(15f), 0.4f);
            Assert.Greater(Slide(50f), 3f);
        }

        [Test]
        public void AWheelInTheAirPushesNothing()
        {
            Ground();
            var rover = Rover(new Vector3(0f, 3f, 0f));
            rover.Step(1f, 0.5f, false, Dt);
            Assert.AreEqual(0, rover.GroundedCount);
            foreach (var w in rover.Wheels)
            {
                Assert.AreEqual(0f, w.SpringForce);
                Assert.AreEqual(Vector3.zero, w.TyreForce);
            }
        }
    }
}

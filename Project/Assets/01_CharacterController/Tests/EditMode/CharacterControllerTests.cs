// Miguel Rodríguez Gallego
using NUnit.Framework;
using UnityEngine;
using Gameplay.Shared;

namespace Gameplay.CharacterController.Tests
{
    public class CharacterControllerTests
    {
        const float Dt = 1f / 60f;
        GameObject root;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("Test level");
            LevelKit.Block(root.transform, "Floor", new Vector3(0f, -0.5f, 0f), new Vector3(60f, 1f, 60f), Color.gray);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(root);

        CharacterBrain Spawn(Vector3 at, MotorSettings settings = null)
        {
            var player = new GameObject("Player");
            player.transform.SetParent(root.transform);
            var motor = new KinematicMotor(player.AddComponent<CapsuleCollider>(), settings ?? new MotorSettings(), at);
            Physics.SyncTransforms();
            motor.Teleport(at);
            return new CharacterBrain(motor, new MovementSettings());
        }

        static void Run(CharacterBrain brain, MoveInput input, float seconds, System.Action<CharacterBrain> each = null, MovingPlatform platform = null)
        {
            for (int i = 0; i < Mathf.RoundToInt(seconds / Dt); i++)
            {
                platform?.Advance(Dt);
                Physics.SyncTransforms();
                brain.Step(input, Dt);
                input.JumpPressed = false;
                each?.Invoke(brain);
            }
        }

        static readonly MoveInput Forward = new MoveInput { Move = new Vector2(0f, 1f) };

        void Stairs(float x, float riser, int count, float z = 2f)
        {
            for (int i = 0; i < count; i++)
                LevelKit.Block(root.transform, "Step", new Vector3(x, riser * (i + 1) / 2f, z + i * 0.5f + 0.25f), new Vector3(3f, riser * (i + 1), 0.5f), Color.blue);
            LevelKit.Block(root.transform, "Landing", new Vector3(x, riser * count / 2f, z + count * 0.5f + 1.5f), new Vector3(3f, riser * count, 3f), Color.blue);
            BackWall(x, z + count * 0.5f + 3f);
        }

        // Stops the walker at the far end of a landing, so it cannot walk off the back
        void BackWall(float x, float z) => LevelKit.Block(root.transform, "Back wall", new Vector3(x, 3f, z + 0.5f), new Vector3(3f, 6f, 1f), Color.red);

        void RampWithLanding(float x, float degrees, float height)
        {
            LevelKit.Ramp(root.transform, "Ramp", new Vector3(x, 0f, 2f), 3f, height, degrees, Color.green);
            float run = height / Mathf.Tan(degrees * Mathf.Deg2Rad);
            LevelKit.Block(root.transform, "Top", new Vector3(x, height / 2f, 2f + run + 2f), new Vector3(3f, height, 4f), Color.green);
            BackWall(x, 2f + run + 4f);
        }

        [Test]
        public void ClimbsRampsUpToTheSlopeLimitOnly()
        {
            RampWithLanding(-5f, 30f, 2f);
            RampWithLanding(5f, 60f, 2f);
            var gentle = Spawn(new Vector3(-5f, 0f, 0f));
            var steep = Spawn(new Vector3(5f, 0f, 0f));
            Run(gentle, Forward, 3f);
            Run(steep, Forward, 3f);
            Assert.AreEqual(2f, gentle.Motor.Position.y, 0.05f, "up the 30° ramp onto the top");
            Assert.IsTrue(gentle.Motor.Ground.Grounded);
            Assert.Less(steep.Motor.Position.y, 0.45f, "the 60° ramp stays a wall (at most a step up its foot)");
        }

        [Test]
        public void StepsUpToTheStepHeightOnly()
        {
            Stairs(-5f, 0.3f, 5);
            Stairs(5f, 0.5f, 5);
            var low = Spawn(new Vector3(-5f, 0f, 0f));
            var high = Spawn(new Vector3(5f, 0f, 0f));
            Run(low, Forward, 3f);
            Run(high, Forward, 3f);
            Assert.AreEqual(1.5f, low.Motor.Position.y, 0.04f, "five 0.3 m steps");
            Assert.GreaterOrEqual(low.Motor.TotalSteps, 5);
            Assert.Less(high.Motor.Position.y, 0.05f, "0.5 m is above the 0.4 m step height");
            Assert.AreEqual(0, high.Motor.TotalSteps);

            var settings = new MotorSettings { StepUp = false };
            var noStep = Spawn(new Vector3(0f, 0f, 0f), settings);
            Stairs(0f, 0.3f, 1);
            Run(noStep, Forward, 2f);
            Assert.Less(noStep.Motor.Position.y, 0.05f, "without step-up even a 0.3 m step blocks");
        }

        [Test]
        public void NeverTunnelsThroughAThinWall()
        {
            LevelKit.Block(root.transform, "Wall", new Vector3(0f, 1f, 3f), new Vector3(4f, 2f, 0.05f), Color.red);
            var brain = Spawn(Vector3.zero);
            Physics.SyncTransforms();
            brain.Motor.Move(new Vector3(0f, 0f, 40f), false);
            float limit = 3f - 0.025f - brain.Motor.Settings.Radius;
            Assert.LessOrEqual(brain.Motor.Position.z, limit + 1e-3f);
            Assert.Greater(brain.Motor.Position.z, limit - brain.Motor.Settings.Skin * 2f, "stops a skin short");
        }

        [Test]
        public void SlidesAlongAWallKeepingTheTangentialPart()
        {
            LevelKit.Block(root.transform, "Wall", new Vector3(1.5f, 1f, 0f), new Vector3(1f, 2f, 40f), Color.red);
            var brain = Spawn(Vector3.zero);
            for (int i = 0; i < 60; i++)
            {
                Physics.SyncTransforms();
                brain.Motor.Move(new Vector3(0.05f, 0f, 0.05f), true);
            }
            float limit = 1f - brain.Motor.Settings.Radius;
            Assert.LessOrEqual(brain.Motor.Position.x, limit + 1e-3f);
            Assert.AreEqual(3f, brain.Motor.Position.z, 0.05f, "the part along the wall is kept in full");
            Assert.AreEqual(brain.Motor.Settings.Skin, brain.Motor.Position.y, 2e-3f, "a skin above the floor");
        }

        [Test]
        public void SnappingKeepsTheFeetOnStairsGoingDown()
        {
            int Airborne(MotorSettings settings)
            {
                var brain = Spawn(new Vector3(0f, 1.25f, 6f), settings);
                int frames = 0;
                Run(brain, new MoveInput { Move = new Vector2(0f, 1f), Yaw = 180f }, 1.5f, b => { if (!b.Motor.Ground.Grounded) frames++; });
                Assert.AreEqual(0f, brain.Motor.Position.y, 0.035f, "reached the bottom");
                return frames;
            }
            Stairs(0f, 0.25f, 5);
            Assert.AreEqual(0, Airborne(new MotorSettings()), "with snapping every frame is grounded");
            Assert.Greater(Airborne(new MotorSettings { SnapToGround = false }), 10, "without it each step is a small fall");
        }

        [Test]
        public void AJumpPeaksAtTheJumpHeightAndARoofCutsItShort()
        {
            var brain = Spawn(Vector3.zero);
            float peak = 0f;
            var jump = new MoveInput { JumpPressed = true, JumpHeld = true };
            Run(brain, jump, 1.5f, b => peak = Mathf.Max(peak, b.Motor.Position.y));
            Assert.AreEqual(brain.Settings.JumpHeight, peak, 0.02f * brain.Settings.JumpHeight);
            Assert.IsTrue(brain.Motor.Ground.Grounded, "landed again");

            LevelKit.Block(root.transform, "Roof", new Vector3(10f, 2.55f, 0f), new Vector3(4f, 0.5f, 4f), Color.red);
            var under = Spawn(new Vector3(10f, 0f, 0f));
            peak = 0f;
            Run(under, jump, 1.5f, b => peak = Mathf.Max(peak, b.Motor.Position.y));
            Assert.LessOrEqual(peak, 2.3f - 1.8f + 1e-3f, "the head stops at the roof");
            Assert.IsTrue(under.Motor.Ground.Grounded);
        }

        [Test]
        public void RidesMovingAndSpinningPlatforms()
        {
            var block = LevelKit.Block(root.transform, "Shuttle", new Vector3(0f, 0.15f, 10f), new Vector3(3f, 0.3f, 3f), Color.yellow);
            var shuttle = block.AddComponent<MovingPlatform>();
            shuttle.Init(new Vector3(0f, 0.15f, 10f), new Vector3(8f, 1.15f, 10f), 8f, 0f);
            Physics.SyncTransforms();
            var rider = Spawn(new Vector3(0f, 0.3f, 10f));
            Run(rider, default, 4f, null, shuttle); // half a period: from one end to the other
            Assert.AreEqual(8f, rider.Motor.Position.x, 0.05f);
            Assert.AreEqual(1.3f, rider.Motor.Position.y, 0.03f);
            Assert.IsTrue(rider.Motor.Ground.Grounded);

            var disc = LevelKit.Block(root.transform, "Spinner", new Vector3(-10f, 0.15f, -10f), new Vector3(5f, 0.3f, 5f), Color.yellow);
            var spinner = disc.AddComponent<MovingPlatform>();
            spinner.Init(disc.transform.position, disc.transform.position, 0f, 90f);
            Physics.SyncTransforms();
            var passenger = Spawn(new Vector3(-8.5f, 0.3f, -10f));
            Run(passenger, default, 1f, null, spinner);
            // A quarter turn about +y takes +x to −z
            Assert.AreEqual(-10f, passenger.Motor.Position.x, 0.05f);
            Assert.AreEqual(-11.5f, passenger.Motor.Position.z, 0.05f);
            Assert.AreEqual(90f, passenger.PlatformTurn, 1f, "and turns with it");
        }

        [Test]
        public void PushedOutOfAnythingItStartsInside()
        {
            LevelKit.Block(root.transform, "Box", new Vector3(0.3f, 1f, 0f), new Vector3(1f, 2f, 1f), Color.red);
            var brain = Spawn(Vector3.zero);
            var settings = brain.Motor.Settings;
            Vector3 p = brain.Motor.Position;
            var found = Physics.OverlapCapsule(p + Vector3.up * settings.Radius, p + Vector3.up * (settings.Height - settings.Radius),
                                               settings.Radius - 1e-3f);
            foreach (var c in found)
                Assert.IsTrue(c is CapsuleCollider || c.name == "Floor", $"still inside {c.name}");
            Assert.Less(brain.Motor.Position.x, 0.3f - 0.5f - settings.Radius + 0.01f);
        }
    }
}

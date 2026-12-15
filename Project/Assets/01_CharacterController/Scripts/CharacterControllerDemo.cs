// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Gameplay.Shared;

namespace Gameplay.CharacterController
{
    /// <summary> A kinematic capsule on an obstacle course: stairs, ramps, moving platforms, a crease and a low roof </summary>
    [DemoScene("CC_CharacterController")]
    public class CharacterControllerDemo : MonoBehaviour
    {
        const float Dt = 1f / 60f;

        readonly MotorSettings motorSettings = new MotorSettings();
        readonly MovementSettings movement = new MovementSettings();
        KinematicMotor motor;
        CharacterBrain brain;
        Transform player, body;
        readonly List<MovingPlatform> platforms = new List<MovingPlatform>();
        readonly List<(Vector3 position, string text)> labels = new List<(Vector3, string)>();

        OrbitCamera orbit;
        Camera cam;
        ShapeBatch shapes;
        float accumulator;
        bool jumpQueued;
        float facing;

        // Trail: positions with their state, to colour ground, air and step-ups
        readonly List<(Vector3 p, int state)> trail = new List<(Vector3, int)>();
        bool showTrail = true, showContacts = true;
        Vector3 lastContactPoint;
        readonly List<Vector3> lastContacts = new List<Vector3>();

        // Autopilot: walks a tour of the course; a waypoint it cannot reach in time is skipped
        bool autopilot = true;
        int waypoint;
        float stallTimer, bestDistance;
        static readonly Vector3 Spawn = new Vector3(0f, 0f, -4f);
        static readonly (Vector3 target, bool jump, float patience)[] Tour =
        {
            (new Vector3(-9f, 0, 3.2f), false, 1f),           // the red 0.55 m stairs: a wall
            (new Vector3(-12.5f, 0, 2.5f), false, 2f),        // the 0.35 m stairs, up and off the back
            (new Vector3(-12.5f, 0, 8.5f), false, 2f),
            (new Vector3(-12.5f, 0, 11f), false, 2f),
            (new Vector3(-19.5f, 0, 11f), false, 2f),
            (new Vector3(-19.5f, 0, 1f), false, 2f),
            (new Vector3(2.5f, 0, 1f), false, 2f),            // up the 40° ramp
            (new Vector3(2.5f, 0, 8.5f), false, 2f),
            (new Vector3(2.5f, 0, 10.5f), false, 2f),
            (new Vector3(10f, 0, 10.5f), false, 2f),
            (new Vector3(14f, 0, 10.5f), false, 2f),          // onto the lift, and wait for it
            (new Vector3(14f, 0, 13.5f), false, 9f),
            (new Vector3(14f, 0, 16.5f), false, 2f),          // off the 4 m ledge
            (new Vector3(17f, 0, 20f), false, 4f),            // a turn on the spinning floor
            (new Vector3(12f, 0, 30f), false, 2f),
            (new Vector3(-2f, 0, 34f), false, 2f),            // across the rubble
            (new Vector3(-2f, 0, 41f), true, 2f),
            (new Vector3(0f, 0, 26f), false, 2f),             // through the tunnel, jumping into its roof
            (new Vector3(0f, 0, 22f), true, 2f),
            (new Vector3(0f, 0, 18f), false, 2f),
            (new Vector3(-12f, 0, 19f), false, 2f),           // into the crease
            (new Vector3(-12f, 0, 28f), false, 1.5f),
            (new Vector3(-12f, 0, 19f), false, 2f),
            (new Vector3(-16f, 0, 27f), false, 2f),           // over the crest
            (new Vector3(-16f, 0, 42f), false, 2f),
            (new Vector3(-6f, 0, 46f), false, 2f),
            (new Vector3(Spawn.x, 0, Spawn.z), false, 2f),
        };

        void Awake()
        {
            cam = Camera.main;
            if (cam != null)
            {
                if (!cam.TryGetComponent(out orbit)) orbit = cam.gameObject.AddComponent<OrbitCamera>();
                orbit.Distance = 15f;
                orbit.Pitch = 36f;
                orbit.Yaw = 25f;
                orbit.MinDistance = 2f;
                orbit.MaxDistance = 60f;
                cam.backgroundColor = new Color32(24, 28, 36, 255);
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.orthographic = false;
                cam.fieldOfView = 55f;
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = 300f;
            }
            shapes = new ShapeBatch();
            BuildCourse();

            var playerObject = new GameObject("Player");
            player = playerObject.transform;
            var collider = playerObject.AddComponent<CapsuleCollider>();
            body = LevelKit.Visual(player, PrimitiveType.Capsule, new Color(1f, 0.55f, 0.25f)).transform;
            var nose = LevelKit.Visual(body, PrimitiveType.Cube, new Color(0.15f, 0.15f, 0.18f)).transform;
            nose.localPosition = new Vector3(0f, 0.35f, 0.42f);
            nose.localScale = new Vector3(0.5f, 0.12f, 0.2f);
            motor = new KinematicMotor(collider, motorSettings, Spawn);
            brain = new CharacterBrain(motor, movement);
            Physics.SyncTransforms();
            motor.Teleport(Spawn);

            var args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-ccManual") >= 0) autopilot = false;
        }

        void OnDestroy() => shapes?.Dispose();

        // ------------------------------------------------------------------ the course

        void BuildCourse()
        {
            var root = new GameObject("Course").transform;
            var floor = new Color(0.5f, 0.53f, 0.58f);
            var stairs = new Color(0.36f, 0.58f, 0.85f);
            var ramps = new Color(0.42f, 0.72f, 0.5f);
            var steep = new Color(0.82f, 0.4f, 0.38f);
            var platform = new Color(0.95f, 0.78f, 0.3f);
            var obstacle = new Color(0.62f, 0.5f, 0.82f);

            LevelKit.Block(root, "Floor", new Vector3(0f, -0.5f, 20f), new Vector3(46f, 1f, 66f), floor);

            // Three staircases of five steps, 0.5 m deep: 0.2 m and 0.35 m risers climb, 0.55 m is above the step height
            float[] risers = { 0.2f, 0.35f, 0.55f };
            float[] stairX = { -16f, -12.5f, -9f };
            for (int s = 0; s < 3; s++)
            {
                float h = risers[s];
                for (int i = 0; i < 5; i++)
                    LevelKit.Block(root, $"Step {h} {i}", new Vector3(stairX[s], h * (i + 1) / 2f, 4.25f + i * 0.5f), new Vector3(3f, h * (i + 1), 0.5f),
                                   s == 2 ? steep : stairs);
                LevelKit.Block(root, $"Landing {h}", new Vector3(stairX[s], h * 5 / 2f, 7.5f), new Vector3(3f, h * 5, 2f), s == 2 ? steep : stairs);
                labels.Add((new Vector3(stairX[s], h * 5 + 0.6f, 5.5f), $"{h:0.00} m steps"));
            }

            // Ramps 2.5 m high at 20°, 40° and 55°; the slope limit is 50°
            float[] angles = { 20f, 40f, 55f };
            float[] rampX = { -2f, 2.5f, 7f };
            for (int r = 0; r < 3; r++)
            {
                float a = angles[r];
                const float height = 2.5f;
                float run = height / Mathf.Tan(a * Mathf.Deg2Rad);
                var color = a > motorSettings.SlopeLimit ? steep : ramps;
                LevelKit.Ramp(root, $"Ramp {a}", new Vector3(rampX[r], 0f, 4f), 3.5f, height, a, color);
                LevelKit.Block(root, $"Ramp top {a}", new Vector3(rampX[r], height / 2f, 4f + run + 1f), new Vector3(3.5f, height, 2f), color);
                labels.Add((new Vector3(rampX[r], height + 0.6f, 4f + run), $"{a:0}° ramp"));
            }

            // A lift up to a high ledge, a spinning floor and a shuttle
            LevelKit.Block(root, "Ledge", new Vector3(14f, 2f, 13.5f), new Vector3(5f, 4f, 3f), obstacle);
            AddPlatform(root, "Lift", new Vector3(14f, 0f, 10.5f), new Vector3(3f, 0.3f, 3f), new Vector3(0f, -0.15f, 0f), new Vector3(0f, 3.85f, 0f), 7f, 0f, platform);
            labels.Add((new Vector3(14f, 4.6f, 13.5f), "lift to a 4 m ledge"));
            AddPlatform(root, "Spinner", new Vector3(17f, 0f, 20f), new Vector3(5f, 0.3f, 5f), new Vector3(0f, 0.15f, 0f), new Vector3(0f, 0.15f, 0f), 0f, 35f, platform);
            labels.Add((new Vector3(17f, 1f, 20f), "spinning floor"));
            AddPlatform(root, "Shuttle", new Vector3(0f, 0f, 30f), new Vector3(3f, 0.3f, 3f), new Vector3(12f, 0.15f, 0f), new Vector3(19f, 0.15f, 0f), 8f, 0f, platform);
            labels.Add((new Vector3(15f, 1f, 30f), "shuttle"));

            // A tunnel lower than a jump: the head hits the roof
            LevelKit.Block(root, "Tunnel left", new Vector3(-1.75f, 1f, 22f), new Vector3(0.5f, 2f, 4f), obstacle);
            LevelKit.Block(root, "Tunnel right", new Vector3(1.75f, 1f, 22f), new Vector3(0.5f, 2f, 4f), obstacle);
            LevelKit.Block(root, "Tunnel roof", new Vector3(0f, 2.25f, 22f), new Vector3(4f, 0.5f, 4f), obstacle);
            labels.Add((new Vector3(0f, 2.9f, 22f), "2 m roof"));

            // A 60° crease: walking into it slides along neither wall
            LevelKit.Block(root, "Crease A", new Vector3(-13f, 1f, 25f), new Vector3(0.4f, 2f, 5f), Quaternion.Euler(0f, 30f, 0f), obstacle);
            LevelKit.Block(root, "Crease B", new Vector3(-11f, 1f, 25f), new Vector3(0.4f, 2f, 5f), Quaternion.Euler(0f, -30f, 0f), obstacle);
            labels.Add((new Vector3(-12f, 2.6f, 26f), "crease"));

            // Rubble: low boxes of random height, stepped over and snapped down onto
            var random = new System.Random(7);
            for (int i = 0; i < 60; i++)
            {
                float x = -8f + (float)random.NextDouble() * 12f, z = 33f + (float)random.NextDouble() * 9f;
                float h = 0.05f + (float)random.NextDouble() * 0.3f, w = 0.6f + (float)random.NextDouble() * 1.2f;
                LevelKit.Block(root, "Rubble", new Vector3(x, h / 2f, z), new Vector3(w, h, w), Quaternion.Euler(0f, (float)random.NextDouble() * 90f, 0f),
                               Color.Lerp(floor, stairs, 0.5f));
            }
            labels.Add((new Vector3(-2f, 1f, 38f), "rubble up to 0.35 m"));

            // A crest: up 15° then down 15°, where only ground snapping keeps the feet down
            float run15 = 1.2f / Mathf.Tan(15f * Mathf.Deg2Rad);
            LevelKit.Ramp(root, "Crest up", new Vector3(-16f, 0f, 30f), 3.5f, 1.2f, 15f, ramps);
            LevelKit.Ramp(root, "Crest down", new Vector3(-16f, 0f, 30f + 2f * run15), 3.5f, 1.2f, 15f, ramps, 180f);
            labels.Add((new Vector3(-16f, 2f, 30f + run15), "15° crest"));
        }

        void AddPlatform(Transform root, string name, Vector3 at, Vector3 size, Vector3 from, Vector3 to, float period, float spin, Color color)
        {
            var block = LevelKit.Block(root, name, at + from, size, color);
            var moving = block.AddComponent<MovingPlatform>();
            moving.Init(at + from, at + to, period, spin);
            platforms.Add(moving);
        }

        // ------------------------------------------------------------------ simulation

        MoveInput ReadInput()
        {
            var input = new MoveInput { Yaw = orbit != null ? orbit.Yaw : 0f };
            if (LabInput.KeyHeld(Key.W) || LabInput.KeyHeld(Key.UpArrow)) input.Move.y += 1f;
            if (LabInput.KeyHeld(Key.S) || LabInput.KeyHeld(Key.DownArrow)) input.Move.y -= 1f;
            if (LabInput.KeyHeld(Key.D) || LabInput.KeyHeld(Key.RightArrow)) input.Move.x += 1f;
            if (LabInput.KeyHeld(Key.A) || LabInput.KeyHeld(Key.LeftArrow)) input.Move.x -= 1f;
            input.Sprint = LabInput.Shift;
            input.JumpHeld = LabInput.KeyHeld(Key.Space);
            if (input.Move != Vector2.zero || LabInput.KeyDown(Key.Space)) autopilot = false;

            if (autopilot) Autopilot(ref input);
            return input;
        }

        void Autopilot(ref MoveInput input)
        {
            var (target, jump, patience) = Tour[waypoint];
            Vector3 to = target - motor.Position;
            to.y = 0f;
            float distance = to.magnitude;
            if (distance < 0.6f || stallTimer > patience)
            {
                waypoint = (waypoint + 1) % Tour.Length;
                stallTimer = 0f;
                bestDistance = float.MaxValue;
                if (jump) jumpQueued = true;
                return;
            }
            if (distance < bestDistance - 0.05f)
            {
                bestDistance = distance;
                stallTimer = 0f;
            }
            else stallTimer += Dt;
            // Steer in the camera's frame, as a player would
            Vector3 local = Quaternion.Euler(0f, -input.Yaw, 0f) * (to / distance);
            input.Move = new Vector2(local.x, local.z) * Mathf.Clamp01(distance);
            input.JumpHeld = true;
        }

        void Update()
        {
            if (LabInput.KeyDown(Key.Space)) jumpQueued = true;
            if (LabInput.KeyDown(Key.R)) Respawn();
            if (LabInput.KeyDown(Key.F)) autopilot = !autopilot;

            accumulator = Mathf.Min(accumulator + Time.deltaTime, 0.1f);
            while (accumulator >= Dt)
            {
                accumulator -= Dt;
                foreach (var platform in platforms) platform.Advance(Dt);
                Physics.SyncTransforms();

                var input = ReadInput();
                input.JumpPressed = jumpQueued;
                jumpQueued = false;
                if (orbit != null) input.Yaw = orbit.Yaw;
                float before = orbit != null ? orbit.Yaw : 0f;
                brain.Step(input, Dt);
                // A spinning platform turns the view with the player
                if (orbit != null && brain.Platform != null) orbit.Yaw = before + brain.Platform.YawDelta;

                if (motor.Position.y < -20f) Respawn();
                int state = motor.LastStepUp > 0f ? 2 : motor.Ground.Grounded ? 0 : 1;
                if (trail.Count == 0 || (trail[trail.Count - 1].p - motor.Position).sqrMagnitude > 0.01f || state == 2)
                {
                    trail.Add((motor.Position, state));
                    if (trail.Count > 1500) trail.RemoveAt(0);
                }
                if (motor.Contacts.Count > 0)
                {
                    lastContacts.Clear();
                    lastContacts.AddRange(motor.Contacts);
                    lastContactPoint = motor.Position + Vector3.up * motorSettings.Height * 0.5f;
                }
            }

            player.position = motor.Position;
            Vector3 flat = new Vector3(brain.Velocity.x, 0f, brain.Velocity.z);
            if (flat.sqrMagnitude > 0.05f) facing = Mathf.MoveTowardsAngle(facing, Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg, 720f * Time.deltaTime);
            body.localRotation = Quaternion.Euler(0f, facing, 0f);
            body.localPosition = new Vector3(0f, motorSettings.Height / 2f, 0f);
            body.localScale = new Vector3(motorSettings.Radius * 2f, motorSettings.Height / 2f, motorSettings.Radius * 2f);
            if (orbit != null) orbit.Target = Vector3.Lerp(orbit.Target, motor.Position + Vector3.up * 1.4f, 1f - Mathf.Exp(-12f * Time.deltaTime));
        }

        void Respawn()
        {
            brain.Velocity = Vector3.zero;
            motor.Teleport(Spawn);
            trail.Clear();
        }

        // ------------------------------------------------------------------ drawing

        readonly List<Vector3> segment = new List<Vector3>();

        void LateUpdate()
        {
            shapes.Clear();
            if (showTrail && trail.Count > 1)
            {
                var colors = new[] { new Color(0.35f, 0.9f, 0.55f), new Color(1f, 0.6f, 0.3f), new Color(0.4f, 0.8f, 1f) };
                segment.Clear();
                int current = trail[0].state;
                for (int i = 0; i < trail.Count; i++)
                {
                    var (p, state) = trail[i];
                    if (state == 2)
                    {
                        // Step-ups as short vertical ticks
                        shapes.Line(p, p + Vector3.up * 0.4f, colors[2]);
                        state = 0;
                    }
                    segment.Add(p + Vector3.up * 0.03f);
                    if (state != current || i == trail.Count - 1)
                    {
                        if (segment.Count > 1) shapes.Polyline(segment, colors[current]);
                        segment.Clear();
                        segment.Add(p + Vector3.up * 0.03f);
                        current = state;
                    }
                }
            }

            // Ground: a ring under the feet, and the ground normal
            if (motor.Ground.Found)
            {
                var color = motor.Ground.Walkable ? new Color(0.35f, 0.9f, 0.55f) : new Color(1f, 0.35f, 0.3f);
                segment.Clear();
                Vector3 n = motor.Ground.Normal;
                Vector3 t1 = Vector3.Cross(n, Vector3.forward).sqrMagnitude > 1e-4f ? Vector3.Cross(n, Vector3.forward).normalized : Vector3.right;
                Vector3 t2 = Vector3.Cross(n, t1);
                for (int s = 0; s <= 32; s++)
                {
                    float a = s / 32f * Mathf.PI * 2f;
                    segment.Add(motor.Ground.Point + n * 0.02f + (t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a)) * motorSettings.Radius);
                }
                shapes.Polyline(segment, color);
                shapes.Line(motor.Ground.Point, motor.Ground.Point + n * 0.8f, color);
            }
            if (showContacts)
                foreach (var normal in lastContacts)
                    shapes.Line(lastContactPoint, lastContactPoint + normal * 0.9f, new Color(1f, 0.85f, 0.3f));
            shapes.Render();
        }

        GUIStyle labelStyle;

        void OnGUI()
        {
            if (cam != null)
            {
                labelStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow, fontSize = Mathf.RoundToInt(13 * PanelGUI.Scale) };
                labelStyle.normal.textColor = new Color(1f, 1f, 1f, 0.85f);
                foreach (var (position, text) in labels)
                {
                    Vector3 screen = cam.WorldToScreenPoint(position);
                    if (screen.z < 0.5f || screen.z > 45f) continue;
                    var size = labelStyle.CalcSize(new GUIContent(text));
                    GUI.Label(new Rect(screen.x - size.x / 2f, Screen.height - screen.y - size.y / 2f, size.x, size.y), text, labelStyle);
                }
            }

            PanelGUI.Begin();
            PanelGUI.Title("Character Controller", "A capsule moved by sweeps, not forces");

            PanelGUI.Header("State");
            var ground = motor.Ground;
            PanelGUI.Value("Ground", !ground.Found ? "in the air" : ground.Walkable ? $"floor, {ground.Angle:0}°" : $"too steep, {ground.Angle:0}°",
                           ground.Grounded ? new Color(0.45f, 0.9f, 0.6f) : new Color(1f, 0.6f, 0.35f));
            Vector3 v = brain.Velocity;
            PanelGUI.Value("Speed, across · up", $"{new Vector2(v.x, v.z).magnitude:0.0} · {v.y:0.0} m/s");
            PanelGUI.Value("Riding", brain.Platform != null ? brain.Platform.name : "—");
            PanelGUI.Value("Sweeps in last move", $"{motor.LastSlides}");
            PanelGUI.Value("Steps climbed", $"{motor.TotalSteps}");
            PanelGUI.Value("Jumps", $"{brain.Jumps}");

            PanelGUI.Header("Motor");
            motorSettings.SlopeLimit = PanelGUI.Slider("Slope limit", motorSettings.SlopeLimit, 10f, 80f, "0°");
            motorSettings.StepHeight = PanelGUI.Slider("Step height", motorSettings.StepHeight, 0f, 0.8f, "0.00 m");
            motorSettings.SnapDistance = PanelGUI.Slider("Ground snap", motorSettings.SnapDistance, 0f, 1f, "0.00 m");
            motorSettings.StepUp = PanelGUI.Toggle("Step up", motorSettings.StepUp);
            motorSettings.SnapToGround = PanelGUI.Toggle("Snap to ground", motorSettings.SnapToGround);

            PanelGUI.Header("Movement");
            movement.WalkSpeed = PanelGUI.Slider("Walk speed", movement.WalkSpeed, 1f, 12f, "0.0 m/s");
            movement.JumpHeight = PanelGUI.Slider("Jump height", movement.JumpHeight, 0.2f, 3f, "0.00 m");
            movement.Gravity = PanelGUI.Slider("Gravity", movement.Gravity, 5f, 50f, "0 m/s²");
            PanelGUI.Muted($"Take-off speed √(2gh) = {brain.JumpSpeed:0.00} m/s");

            PanelGUI.Header("View");
            showTrail = PanelGUI.Toggle("Trail (green ground, orange air, blue steps)", showTrail);
            showContacts = PanelGUI.Toggle("Contact normals", showContacts);
            autopilot = PanelGUI.Toggle("Autopilot tour (F)", autopilot);
            if (PanelGUI.Button("Respawn (R)")) Respawn();
            PanelGUI.End();
        }
    }
}

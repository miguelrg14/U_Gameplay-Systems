// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Gameplay.Shared;

namespace Gameplay.Rover
{
    /// <summary> A six-wheeled rover on raycast springs, driving over rough ground, with a drop test that measures the damping </summary>
    [DemoScene("RV_Rover")]
    public class RoverDemo : MonoBehaviour
    {
        const float FixedStep = 0.01f;

        readonly VehicleSettings settings = new VehicleSettings();
        RaycastVehicle vehicle;
        Rigidbody body;
        readonly Transform[] wheelVisuals = new Transform[6];
        OrbitCamera orbit;
        Camera cam;
        ShapeBatch shapes;
        float previousFixedStep;

        bool autopilot = true, followCamera = true, showForces = true;
        float stuckTime, reverseTime;
        float throttle, steer;
        bool brake;

        // Drop test: lift the rover over the flat pad, let go, and record the body's height around its rest height
        readonly ChartSeries heightSeries = new ChartSeries(new Color32(96, 190, 235, 255), 400);
        bool dropping;
        float dropTime, restHeight, dropPeak, dropTrough;
        string dropResult = "—";

        static readonly Vector3[] Mounts =
        {
            new Vector3(-1.15f, -0.15f, 1.3f), new Vector3(1.15f, -0.15f, 1.3f),
            new Vector3(-1.15f, -0.15f, 0f), new Vector3(1.15f, -0.15f, 0f),
            new Vector3(-1.15f, -0.15f, -1.3f), new Vector3(1.15f, -0.15f, -1.3f),
        };
        static readonly float[] SteerSigns = { 1f, 1f, 0f, 0f, -1f, -1f };

        void Awake()
        {
            previousFixedStep = Time.fixedDeltaTime;
            Time.fixedDeltaTime = FixedStep;
            cam = Camera.main;
            if (cam != null)
            {
                if (!cam.TryGetComponent(out orbit)) orbit = cam.gameObject.AddComponent<OrbitCamera>();
                orbit.Distance = 14f;
                orbit.Pitch = 24f;
                orbit.Yaw = 30f;
                orbit.MaxDistance = 80f;
                cam.backgroundColor = new Color32(26, 22, 24, 255);
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.orthographic = false;
                cam.fieldOfView = 55f;
                cam.farClipPlane = 500f;
            }
            shapes = new ShapeBatch();
            BuildTerrain();
            BuildRover();

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-rvDrop") >= 0) Invoke(nameof(StartDrop), 1.5f);
        }

        void OnDestroy()
        {
            Time.fixedDeltaTime = previousFixedStep;
            shapes?.Dispose();
        }

        // ------------------------------------------------------------------ world

        static float Height(float x, float z)
        {
            float h = 0f, amplitude = 2.6f, frequency = 0.018f;
            for (int o = 0; o < 5; o++)
            {
                h += (Mathf.PerlinNoise(x * frequency + 31.7f, z * frequency + 12.3f) - 0.5f) * 2f * amplitude;
                amplitude *= 0.45f;
                frequency *= 2.1f;
            }
            // A flat pad around the start, for the drop test
            float pad = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(9f, 16f, Mathf.Sqrt(x * x + z * z)));
            return h * pad;
        }

        void BuildTerrain()
        {
            const int n = 160;
            const float size = 160f;
            var vertices = new Vector3[(n + 1) * (n + 1)];
            for (int j = 0; j <= n; j++)
            for (int i = 0; i <= n; i++)
            {
                float x = -size / 2f + size * i / n, z = -size / 2f + size * j / n;
                vertices[j * (n + 1) + i] = new Vector3(x, Height(x, z), z);
            }
            var triangles = new int[n * n * 6];
            int k = 0;
            for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                int a = j * (n + 1) + i;
                triangles[k++] = a; triangles[k++] = a + n + 1; triangles[k++] = a + 1;
                triangles[k++] = a + 1; triangles[k++] = a + n + 1; triangles[k++] = a + n + 2;
            }
            var mesh = new Mesh { name = "Terrain", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var terrain = new GameObject("Terrain");
            terrain.AddComponent<MeshFilter>().sharedMesh = mesh;
            terrain.AddComponent<MeshRenderer>().sharedMaterial = LevelKit.Material(new Color(0.72f, 0.45f, 0.3f));
            terrain.AddComponent<MeshCollider>().sharedMesh = mesh;

            // Rocks, half buried
            var random = new System.Random(3);
            for (int r = 0; r < 70; r++)
            {
                float angle = (float)random.NextDouble() * Mathf.PI * 2f, distance = 18f + (float)random.NextDouble() * 50f;
                float x = Mathf.Cos(angle) * distance, z = Mathf.Sin(angle) * distance;
                // Low enough to pass under the chassis (0.75 m clearance): a vertical ray cannot see a rock face ahead
                float s = 0.3f + (float)Math.Pow(random.NextDouble(), 2) * 0.8f;
                var rotation = Quaternion.Euler((float)random.NextDouble() * 360f, (float)random.NextDouble() * 360f, (float)random.NextDouble() * 360f);
                LevelKit.Block(terrain.transform, "Rock", new Vector3(x, Height(x, z), z), new Vector3(s, s * 0.7f, s * 1.2f), rotation, new Color(0.5f, 0.35f, 0.28f));
            }
        }

        void BuildRover()
        {
            var rover = new GameObject("Rover");
            rover.layer = 2; // Ignore Raycast: the wheel rays must not hit the rover itself
            rover.transform.position = new Vector3(0f, 1.2f, 0f);
            body = rover.AddComponent<Rigidbody>();
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.Continuous;
            var box = rover.AddComponent<BoxCollider>();
            box.size = new Vector3(2f, 0.5f, 3.1f);
            box.center = new Vector3(0f, 0.1f, 0f);
            body.centerOfMass = new Vector3(0f, -0.1f, 0f);

            var hull = LevelKit.Visual(rover.transform, PrimitiveType.Cube, new Color(0.85f, 0.85f, 0.82f)).transform;
            hull.localScale = box.size;
            hull.localPosition = box.center;
            var deck = LevelKit.Visual(rover.transform, PrimitiveType.Cube, new Color(0.2f, 0.28f, 0.45f)).transform;
            deck.localScale = new Vector3(2.6f, 0.06f, 2.2f);
            deck.localPosition = new Vector3(0f, 0.42f, -0.3f);
            var mast = LevelKit.Visual(rover.transform, PrimitiveType.Cube, new Color(0.8f, 0.8f, 0.78f)).transform;
            mast.localScale = new Vector3(0.12f, 1.1f, 0.12f);
            mast.localPosition = new Vector3(0.5f, 0.9f, 1.1f);
            var head = LevelKit.Visual(rover.transform, PrimitiveType.Cube, new Color(0.3f, 0.3f, 0.32f)).transform;
            head.localScale = new Vector3(0.5f, 0.22f, 0.25f);
            head.localPosition = new Vector3(0.5f, 1.5f, 1.15f);
            foreach (var t in rover.GetComponentsInChildren<Transform>()) t.gameObject.layer = 2;

            for (int i = 0; i < 6; i++)
            {
                var wheel = new GameObject($"Wheel {i}").transform;
                var tyre = LevelKit.Visual(wheel, PrimitiveType.Cylinder, new Color(0.18f, 0.18f, 0.2f)).transform;
                tyre.localRotation = Quaternion.Euler(0f, 0f, 90f);
                tyre.localScale = new Vector3(settings.WheelRadius * 2f, 0.18f, settings.WheelRadius * 2f);
                // A spoke so the spin shows
                var spoke = LevelKit.Visual(tyre, PrimitiveType.Cube, new Color(0.85f, 0.75f, 0.3f)).transform;
                spoke.localScale = new Vector3(0.9f, 1.05f, 0.12f);
                wheelVisuals[i] = wheel;
            }
            vehicle = new RaycastVehicle(body, settings, Mounts, SteerSigns);
        }

        // ------------------------------------------------------------------ driving

        void ReadInput()
        {
            float t = 0f, s = 0f;
            if (LabInput.KeyHeld(Key.W) || LabInput.KeyHeld(Key.UpArrow)) t += 1f;
            if (LabInput.KeyHeld(Key.S) || LabInput.KeyHeld(Key.DownArrow)) t -= 1f;
            if (LabInput.KeyHeld(Key.D) || LabInput.KeyHeld(Key.RightArrow)) s += 1f;
            if (LabInput.KeyHeld(Key.A) || LabInput.KeyHeld(Key.LeftArrow)) s -= 1f;
            brake = LabInput.KeyHeld(Key.Space);
            if (t != 0f || s != 0f || brake) autopilot = false;
            if (LabInput.KeyDown(Key.F)) autopilot = !autopilot;
            if (LabInput.KeyDown(Key.R)) Reset(new Vector3(0f, 1.2f, 0f));
            if (LabInput.KeyDown(Key.T)) StartDrop();

            if (autopilot && !dropping)
            {
                // Drive a wide circle through the rough ground: aim at a point ahead on the circle
                Vector3 p = body.position;
                float angle = Mathf.Atan2(p.z, p.x) + 0.35f;
                Vector3 target = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 34f;
                Vector3 to = target - p;
                to.y = 0f;
                Vector3 forward = Vector3.ProjectOnPlane(body.transform.forward, Vector3.up).normalized;
                float error = Vector3.SignedAngle(forward, to, Vector3.up);
                s = Mathf.Clamp(error / 30f, -1f, 1f);
                t = 0.75f;
                // Stuck on something: back off for a moment with the wheels turned the other way
                stuckTime = Mathf.Abs(vehicle.ForwardSpeed) < 0.3f ? stuckTime + Time.deltaTime : 0f;
                if (stuckTime > 2f) { reverseTime = 1.5f; stuckTime = 0f; }
                if (reverseTime > 0f)
                {
                    reverseTime -= Time.deltaTime;
                    t = -0.8f;
                    s = -s;
                }
            }
            if (dropping) { t = 0f; s = 0f; }
            throttle = t;
            steer = Mathf.MoveTowards(steer, s, 3f * Time.deltaTime);
        }

        void Reset(Vector3 position)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.position = position;
            body.rotation = Quaternion.identity;
            body.transform.SetPositionAndRotation(position, Quaternion.identity);
        }

        void StartDrop()
        {
            autopilot = false;
            Reset(new Vector3(0f, 1.2f, 0f));
            // The height it will settle at: the springs shortened by m g / (n k)
            restHeight = settings.RestLength + settings.WheelRadius - vehicle.StaticCompression - Mounts[0].y;
            Reset(new Vector3(0f, restHeight + 0.6f, 0f));
            dropping = true;
            dropTime = 0f;
            dropPeak = float.MinValue;
            dropTrough = float.MaxValue;
            heightSeries.Clear();
            dropResult = "measuring…";
        }

        void FixedUpdate()
        {
            vehicle.ApplyMass();
            vehicle.Step(throttle, steer, brake || dropping, Time.fixedDeltaTime);

            if (dropping)
            {
                dropTime += Time.fixedDeltaTime;
                float offset = body.position.y - restHeight;
                heightSeries.Add(dropTime, offset * 100f);
                // After the first landing, the deepest dip below rest and the highest rebound after it
                if (dropTime > 0.15f)
                {
                    dropTrough = Mathf.Min(dropTrough, offset);
                    if (offset > dropPeak && dropTrough < 0f) dropPeak = offset;
                }
                if (dropTime > 3f)
                {
                    dropping = false;
                    float rebound = dropTrough < 0f ? Mathf.Max(0f, dropPeak) / -dropTrough : 0f;
                    float z = settings.DampingRatio;
                    float theory = z < 1f ? Mathf.Exp(-z * Mathf.PI / Mathf.Sqrt(1f - z * z)) : 0f;
                    dropResult = $"{rebound * 100f:0}% (ideal spring {theory * 100f:0}%)";
                }
            }
        }

        void Update()
        {
            ReadInput();
            if (body.position.y < -30f) Reset(new Vector3(0f, 1.2f, 0f));
        }

        void LateUpdate()
        {
            var t = body.transform;
            for (int i = 0; i < 6; i++)
            {
                var w = vehicle.Wheels[i];
                Vector3 mount = t.TransformPoint(w.Mount);
                float length = settings.RestLength - w.Compression;
                wheelVisuals[i].SetPositionAndRotation(mount - t.up * length,
                    t.rotation * Quaternion.Euler(0f, w.SteerAngle, 0f) * Quaternion.Euler(w.Spin, 0f, 0f));
            }

            if (orbit != null)
            {
                orbit.Target = Vector3.Lerp(orbit.Target, body.position + Vector3.up * 0.8f, 1f - Mathf.Exp(-8f * Time.deltaTime));
                if (followCamera && !LabInput.RightHeld)
                {
                    float heading = Mathf.Atan2(t.forward.x, t.forward.z) * Mathf.Rad2Deg;
                    orbit.Yaw = Mathf.LerpAngle(orbit.Yaw, heading + 35f, 1f - Mathf.Exp(-1.5f * Time.deltaTime));
                }
            }

            shapes.Clear();
            if (showForces)
                for (int i = 0; i < 6; i++)
                {
                    var w = vehicle.Wheels[i];
                    Vector3 mount = t.TransformPoint(w.Mount);
                    shapes.Line(mount, w.Contact, w.Grounded ? new Color(1f, 1f, 1f, 0.6f) : new Color(1f, 0.4f, 0.3f, 0.8f));
                    if (!w.Grounded) continue;
                    // Load in green (1 m per 2 kN), tyre force in yellow
                    shapes.Line(w.Contact, w.Contact + t.up * (w.SpringForce / 2000f), new Color(0.35f, 0.9f, 0.55f));
                    shapes.Line(w.Contact, w.Contact + w.TyreForce / 2000f, new Color(1f, 0.85f, 0.3f));
                }
            shapes.Render();
        }

        // ------------------------------------------------------------------ UI

        void OnGUI()
        {
            PanelGUI.Begin();
            PanelGUI.Title("Rover", "Six raycast springs and friction-circle tyres");

            PanelGUI.Header("State");
            PanelGUI.Value("Speed", $"{vehicle.ForwardSpeed:0.0} m/s");
            PanelGUI.Value("Wheels on the ground", $"{vehicle.GroundedCount} / 6", vehicle.GroundedCount == 6 ? (Color?)null : new Color(1f, 0.6f, 0.35f));
            Rect bars = PanelGUI.Reserve(46);
            for (int i = 0; i < 6; i++)
            {
                var w = vehicle.Wheels[i];
                float fill = Mathf.Clamp01(w.Compression / settings.RestLength);
                float width = bars.width / 6f;
                var slot = new Rect(bars.x + i * width + 3f, bars.y, width - 6f, bars.height);
                GUI.color = new Color(1f, 1f, 1f, 0.12f);
                GUI.DrawTexture(slot, Texture2D.whiteTexture);
                GUI.color = w.Grounded ? new Color(0.35f, 0.9f, 0.55f) : new Color(1f, 0.4f, 0.3f);
                GUI.DrawTexture(new Rect(slot.x, slot.yMax - slot.height * fill, slot.width, slot.height * fill), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }
            PanelGUI.Muted("Spring compression per wheel (front left … rear right)");

            PanelGUI.Header("Suspension");
            settings.Stiffness = PanelGUI.Slider("Stiffness per wheel", settings.Stiffness, 5000f, 60000f, "0 N/m");
            settings.DampingRatio = PanelGUI.Slider("Damping ratio ζ", settings.DampingRatio, 0f, 1.5f);
            settings.RestLength = PanelGUI.Slider("Rest length", settings.RestLength, 0.2f, 0.8f, "0.00 m");
            PanelGUI.Value("Bounce frequency √(k/m) / 2π", $"{vehicle.NaturalFrequency:0.00} Hz");
            PanelGUI.Value("Sag at rest m g / (n k)", $"{vehicle.StaticCompression * 100f:0.0} cm");

            PanelGUI.Header("Drop test (T)");
            if (PanelGUI.Button("Drop from 60 cm")) StartDrop();
            LineChart.Draw(PanelGUI.Reserve(70), new[] { heightSeries }, float.NaN, float.NaN, "0", caption: "height above rest, cm, over 3 s");
            PanelGUI.Value("Rebound / dip", dropResult);

            PanelGUI.Header("Tyres and motor");
            settings.LateralGrip = PanelGUI.Slider("Side grip", settings.LateralGrip, 500f, 8000f, "0 N·s/m");
            settings.Friction = PanelGUI.Slider("Friction μ", settings.Friction, 0.1f, 1.5f);
            settings.MotorForce = PanelGUI.Slider("Motor force", settings.MotorForce, 500f, 9000f, "0 N");

            PanelGUI.Header("View");
            autopilot = PanelGUI.Toggle("Autopilot (F)", autopilot);
            followCamera = PanelGUI.Toggle("Camera follows heading", followCamera);
            showForces = PanelGUI.Toggle("Rays, loads (green), tyre forces (yellow)", showForces);
            if (PanelGUI.Button("Reset (R)")) Reset(new Vector3(0f, 1.2f, 0f));
            PanelGUI.End();
        }
    }
}

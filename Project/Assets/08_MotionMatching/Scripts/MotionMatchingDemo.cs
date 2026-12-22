// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Diagnostics;
using Gameplay.Shared;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Gameplay.MotionMatching
{
    /// <summary> A figure moved by searching minutes of motion ten times a second, and a map of which moment it is living </summary>
    [DemoScene("MM_MotionMatching")]
    public class MotionMatchingDemo : MonoBehaviour
    {
        static readonly Color Skin = new Color32(225, 228, 236, 255), Left = new Color32(80, 165, 235, 255), Right = new Color32(245, 145, 65, 255), Ground = new Color32(52, 58, 74, 255);
        const int MapSize = 220;
        const float MapTurn = 7f, MapSpeed = 4.6f;

        MotionData data;
        Matcher matcher;
        Walker walker;
        OrbitCamera orbit;
        Camera cam;
        bool alone = true, paths = true;
        float speed = 1, clock, feet = 0.75f, path = 1, searchMs, slip, looked, apart;
        Vector2 goal;
        float goalYaw, autoUntil;
        System.Random random = new System.Random(4);

        Transform root;
        readonly Dictionary<string, Transform> parts = new Dictionary<string, Transform>();
        readonly Transform[] marks = new Transform[4];
        readonly Transform[] prints = new Transform[36];
        readonly float[] printAge = new float[36];
        readonly bool[] wasDown = new bool[2];
        int nextPrint;
        Texture2D map, grid;
        Material groundMaterial;
        ShapeBatch lines;
        readonly Vector3[] line = new Vector3[4];
        readonly List<Vector2> trail = new List<Vector2>();

        void Awake()
        {
            data = new MotionData(12, 45, 1);
            matcher = new Matcher(data);
            walker = new Walker(matcher);
            lines = new ShapeBatch();
            root = new GameObject("Figure").transform;
            BuildFigure();
            BuildGround();
            BuildMap();
            cam = Camera.main;
            if (cam != null)
            {
                if (!cam.TryGetComponent(out orbit)) orbit = cam.gameObject.AddComponent<OrbitCamera>();
                orbit.Distance = 4f;
                orbit.Pitch = 16;
                orbit.Yaw = 35;
                orbit.MaxDistance = 25;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color32(34, 40, 55, 255);
                cam.farClipPlane = 200;
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color32(34, 40, 55, 255);
            RenderSettings.fogStartDistance = 12;
            RenderSettings.fogEndDistance = 45;
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-mmRun");
            if (at < 0 || at + 1 >= args.Length || !int.TryParse(args[at + 1], out int frames)) return;
            for (int i = 0; i < frames; i++) Tick();
            speed = 0.01f;
        }

        void OnDestroy()
        {
            lines?.Dispose();
            Destroy(map);
            Destroy(grid);
            Destroy(groundMaterial);
        }

        Transform Part(string name, PrimitiveType type, Color color)
        {
            var part = LevelKit.Visual(root, type, color).transform;
            part.name = name;
            parts[name] = part;
            return part;
        }

        void BuildFigure()
        {
            foreach (string name in new[] { "Spine", "Neck", "Shoulders", "Pelvis" }) Part(name, PrimitiveType.Capsule, Skin);
            Part("Head", PrimitiveType.Sphere, Skin);
            Part("Nose", PrimitiveType.Sphere, Skin);
            foreach (string side in new[] { "L", "R" })
            {
                var c = side == "L" ? Left : Right;
                foreach (string name in new[] { "Thigh", "Shin", "Arm", "Forearm" }) Part(name + side, PrimitiveType.Capsule, c);
                Part("Foot" + side, PrimitiveType.Cube, c);
                Part("Hand" + side, PrimitiveType.Sphere, Skin);
            }
            for (int i = 0; i < marks.Length; i++)
            {
                marks[i] = LevelKit.Visual(root, PrimitiveType.Cylinder, i == 3 ? new Color32(120, 220, 150, 255) : new Color32(250, 205, 90, 255)).transform;
                marks[i].localScale = i == 3 ? new Vector3(0.5f, 0.004f, 0.5f) : new Vector3(0.14f, 0.006f, 0.14f);
            }
            for (int i = 0; i < prints.Length; i++)
            {
                prints[i] = LevelKit.Visual(root, PrimitiveType.Cube, i % 2 == 0 ? Left : Right).transform;
                printAge[i] = 99;
                prints[i].gameObject.SetActive(false);
            }
        }

        void BuildGround()
        {
            const int size = 128;
            grid = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++) grid.SetPixel(x, y, x < 2 || y < 2 ? new Color(1.9f, 1.9f, 1.9f) * 0.52f : (x / 64 + y / 64) % 2 == 0 ? Color.white * 0.5f : Color.white * 0.46f);
            grid.Apply();
            var floor = LevelKit.Visual(root, PrimitiveType.Plane, Ground);
            floor.transform.localScale = Vector3.one * 40;
            var renderer = floor.GetComponent<Renderer>();
            groundMaterial = new Material(renderer.sharedMaterial) { mainTexture = grid, mainTextureScale = Vector2.one * 200 };
            groundMaterial.color = new Color(0.17f, 0.2f, 0.28f);
            renderer.sharedMaterial = groundMaterial;
        }

        /// <summary> Every frame of the recordings, by how fast it turns and how fast it goes </summary>
        void BuildMap()
        {
            var count = new int[MapSize * MapSize];
            for (int f = 0; f < data.Frames; f++)
            {
                var p = OnMap(f);
                int x = (int)(p.x * MapSize), y = (int)(p.y * MapSize);
                if (x >= 0 && y >= 0 && x < MapSize && y < MapSize) count[y * MapSize + x]++;
            }
            map = new Texture2D(MapSize, MapSize, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            var pixels = new Color32[count.Length];
            for (int i = 0; i < count.Length; i++)
                pixels[i] = Color.Lerp(new Color(0.07f, 0.08f, 0.11f), new Color(0.45f, 0.72f, 0.95f), count[i] == 0 ? 0 : 0.25f + 0.25f * Mathf.Log(count[i], 2));
            map.SetPixels32(pixels);
            map.Apply();
        }

        Vector2 OnMap(int frame) => new Vector2(0.5f + data.TurnRate[frame] / (2 * MapTurn), 0.03f + data.Velocity[frame].magnitude / MapSpeed);

        void Update()
        {
            Vector2 keys = new Vector2(Axis(Key.A, Key.LeftArrow, Key.D, Key.RightArrow), Axis(Key.S, Key.DownArrow, Key.W, Key.UpArrow));
            if (keys != Vector2.zero) alone = false;
            if (!alone)
            {
                goal = Vector2.zero;
                if (keys != Vector2.zero)
                {
                    float look = orbit != null ? orbit.transform.eulerAngles.y * Mathf.Deg2Rad : 0;
                    goal = Springs.Out(keys.normalized, look) * (LabInput.Shift ? MotionData.Run : MotionData.Walk);
                    goalYaw = Springs.YawOf(goal);
                }
            }
            clock += Mathf.Min(Time.deltaTime, 0.05f) * speed;
            for (; clock >= MotionData.Dt; clock -= MotionData.Dt) Tick();
            DrawFigure();
            if (orbit != null) orbit.Target = Vector3.Lerp(orbit.Target, new Vector3(walker.Position.x, 0.85f, walker.Position.y), Time.time < 1 ? 1 : 1 - Mathf.Exp(-6 * Time.deltaTime));
        }

        static float Axis(Key less, Key less2, Key more, Key more2) =>
            (LabInput.KeyHeld(more) || LabInput.KeyHeld(more2) ? 1 : 0) - (LabInput.KeyHeld(less) || LabInput.KeyHeld(less2) ? 1 : 0);

        void Tick()
        {
            if (alone && (autoUntil -= MotionData.Dt) <= 0)
            {
                double what = random.NextDouble();
                goalYaw = Springs.Wrap(goalYaw + (float)(random.NextDouble() * 2 - 1) * 2.4f);
                if (walker.Position.magnitude > 40) goalYaw = Springs.YawOf(-walker.Position);
                goal = Springs.Heading(goalYaw) * (what < 0.15 ? 0 : what < 0.55 ? MotionData.Walk : MotionData.Run);
                autoUntil = 1 + 2 * (float)random.NextDouble();
            }
            long from = Stopwatch.GetTimestamp();
            walker.Step(goal, goalYaw);
            if (walker.Searched)
            {
                searchMs = Mathf.Lerp(searchMs, (Stopwatch.GetTimestamp() - from) * 1000f / Stopwatch.Frequency, 0.1f);
                looked = Mathf.Lerp(looked, matcher.Looked, 0.1f);
            }
            apart = Mathf.Lerp(apart, (walker.Wanted - walker.Position).magnitude, 0.05f);
            for (int side = 0; side < 2; side++)
            {
                bool down = walker.Planted(side);
                if (down) slip = Mathf.Lerp(slip, walker.Slip[side], 0.02f);
                if (down && !wasDown[side]) Print(side);
                wasDown[side] = down;
            }
            for (int i = 0; i < printAge.Length; i++) printAge[i] += MotionData.Dt;
            trail.Add(walker.Position);
            if (trail.Count > 240) trail.RemoveAt(0);
        }

        void Print(int side)
        {
            int i = nextPrint * 2 + side;
            if (side == 1) nextPrint = (nextPrint + 1) % (prints.Length / 2);
            var at = walker.FootInWorld(side);
            printAge[i] = 0;
            prints[i].position = new Vector3(at.x, 0.002f, at.z);
            prints[i].rotation = Quaternion.Euler(0, (walker.Yaw + walker.Pose[PoseMap.Foot(side) + 3]) * Mathf.Rad2Deg, 0);
        }

        static void Bone(Transform part, Vector3 a, Vector3 b, float width)
        {
            part.position = (a + b) / 2;
            part.rotation = Quaternion.FromToRotation(Vector3.up, b - a);
            part.localScale = new Vector3(width, (b - a).magnitude / 2 + width * 0.25f, width);
        }

        /// <summary> The knee or elbow, from the two ends and which way it bends. An end out of reach is brought closer </summary>
        static Vector3 Joint(Vector3 a, ref Vector3 b, float upper, float lower, Vector3 bend)
        {
            Vector3 to = b - a;
            float d = Mathf.Clamp(to.magnitude, 0.05f, (upper + lower) * 0.999f);
            Vector3 way = to.normalized, side = Vector3.ProjectOnPlane(bend, way).normalized;
            b = a + way * d;
            float along = (upper * upper - lower * lower + d * d) / (2 * d);
            return a + way * along + side * Mathf.Sqrt(Mathf.Max(0, upper * upper - along * along));
        }

        void DrawFigure()
        {
            var pose = walker.Pose;
            Quaternion turn = Quaternion.Euler(0, walker.Yaw * Mathf.Rad2Deg, 0);
            Vector3 ground = new Vector3(walker.Position.x, 0, walker.Position.y);
            Vector3 At(float x, float y, float z) => ground + turn * new Vector3(x, y, z);

            float hx = pose[PoseMap.Hips], hy = pose[PoseMap.Hips + 1], hz = pose[PoseMap.Hips + 2], lx = pose[PoseMap.Lean], lz = pose[PoseMap.Lean + 1], twist = pose[PoseMap.Shoulders];
            Vector3 hips = At(hx, hy, hz), chest = At(hx + lx * 0.85f, hy + 0.44f, hz + lz * 0.85f), head = At(hx + lx, hy + 0.71f, hz + lz + 0.03f);
            Quaternion shoulders = turn * Quaternion.Euler(0, twist * Mathf.Rad2Deg, 0), pelvis = turn * Quaternion.Euler(0, -twist * 0.7f * Mathf.Rad2Deg, 0);
            Bone(parts["Spine"], hips + Vector3.up * 0.04f, chest - Vector3.up * 0.06f, 0.24f);
            Bone(parts["Pelvis"], hips + pelvis * Vector3.left * 0.1f, hips + pelvis * Vector3.right * 0.1f, 0.2f);
            Bone(parts["Shoulders"], chest + shoulders * Vector3.left * 0.16f, chest + shoulders * Vector3.right * 0.16f, 0.17f);
            Bone(parts["Neck"], chest, head, 0.09f);
            parts["Head"].position = head + Vector3.up * 0.05f;
            parts["Head"].localScale = new Vector3(0.19f, 0.25f, 0.22f);
            parts["Nose"].position = head + Vector3.up * 0.04f + turn * Vector3.forward * 0.11f;
            parts["Nose"].localScale = Vector3.one * 0.045f;
            for (int side = 0; side < 2; side++)
            {
                string s = side == 0 ? "L" : "R";
                float sign = side == 0 ? -1 : 1;
                int o = PoseMap.Foot(side);
                Vector3 ball = At(pose[o], pose[o + 1], pose[o + 2]), hip = hips + pelvis * new Vector3(sign * 0.1f, -0.04f, 0);
                Quaternion foot = turn * Quaternion.Euler(pose[o + 4] * Mathf.Rad2Deg, pose[o + 3] * Mathf.Rad2Deg, 0);
                // The pose keeps the ball of the foot; the ankle turns around it as the heel lifts
                Vector3 toAnkle = foot * new Vector3(0, 0.085f, -0.15f), ankle = ball + toAnkle;
                Vector3 knee = Joint(hip, ref ankle, 0.43f, 0.42f, turn * new Vector3(sign * 0.12f, 0, 1) + foot * Vector3.forward * 0.5f);
                ball = ankle - toAnkle;
                Bone(parts["Thigh" + s], hip, knee, 0.15f);
                Bone(parts["Shin" + s], knee, ankle, 0.115f);
                parts["Foot" + s].SetPositionAndRotation(ball + foot * new Vector3(0, 0.035f, -0.05f), foot);
                parts["Foot" + s].localScale = new Vector3(0.095f, 0.07f, 0.27f);

                Vector3 shoulder = chest + shoulders * new Vector3(sign * 0.2f, -0.01f, 0);
                int h = PoseMap.Hand(side);
                Vector3 hand = At(pose[h] + hx, pose[h + 1] + hy - 0.89f, pose[h + 2] + hz);
                Vector3 elbow = Joint(shoulder, ref hand, 0.28f, 0.27f, shoulders * new Vector3(sign * 0.35f, -0.3f, -1));
                Bone(parts["Arm" + s], shoulder, elbow, 0.095f);
                Bone(parts["Forearm" + s], elbow, hand, 0.08f);
                parts["Hand" + s].position = hand;
                parts["Hand" + s].localScale = Vector3.one * 0.1f;
            }
            for (int i = 0; i < prints.Length; i++)
            {
                float left = 1 - printAge[i] / 6;
                prints[i].gameObject.SetActive(paths && left > 0);
                if (left > 0) prints[i].localScale = new Vector3(0.1f, 0.004f, 0.26f) * Mathf.Min(1, left * 3);
            }
            for (int i = 0; i < marks.Length; i++)
            {
                marks[i].gameObject.SetActive(paths);
                var at = i == 3 ? walker.Wanted : walker.Position + Springs.Out(walker.Places[i], walker.Yaw);
                marks[i].position = new Vector3(at.x, 0.008f, at.y);
            }
            lines.Clear();
            if (paths)
            {
                line[0] = ground + Vector3.up * 0.02f;
                for (int i = 0; i < 3; i++)
                {
                    line[i + 1] = marks[i].position + Vector3.up * 0.02f;
                    var way = Springs.Out(walker.Ways[i], walker.Yaw) * 0.35f;
                    lines.Line(line[i + 1], line[i + 1] + new Vector3(way.x, 0, way.y), new Color(1, 0.6f, 0.1f));
                }
                lines.Polyline(line, new Color(1, 0.6f, 0.1f));
                // What was found: where that moment of the recordings went next
                int end = Mathf.Min(data.EndOfTake(walker.Frame), walker.Frame + 60);
                Vector3 before = line[0];
                for (int f = walker.Frame + 6; f <= end; f += 6)
                {
                    var p = walker.Position + Springs.Out(Springs.In(data.Path[f] - data.Path[walker.Frame], data.Yaw[walker.Frame]), walker.Yaw);
                    var next = new Vector3(p.x, 0.025f, p.y);
                    lines.Line(before, next, new Color(0.2f, 0.6f, 1));
                    before = next;
                }
            }
            lines.Render();
        }

        void OnGUI()
        {
            GUI.depth = 0;
            PanelGUI.Begin();
            PanelGUI.Title("Motion Matching", "Animation as a search");
            alone = PanelGUI.Toggle("The computer steers", alone);
            paths = PanelGUI.Toggle("Show paths and footprints", paths);
            speed = PanelGUI.Slider("Speed", speed, 0.05f, 1.5f, "0.00 x");
            PanelGUI.Header("The jump");
            walker.Inertial = PanelGUI.Toggle("Fade the difference", walker.Inertial);
            if (walker.Inertial) walker.BlendHalflife = PanelGUI.Slider("Half gone in", walker.BlendHalflife, 0.02f, 0.3f, "0.00 s");
            walker.LockFeet = PanelGUI.Toggle("Hold planted feet", walker.LockFeet);
            walker.Pull = PanelGUI.Slider("Pull towards the wish", walker.Pull, 0, 0.8f, "0 %");
            PanelGUI.Header("The search");
            walker.SearchEvery = PanelGUI.Slider("Every", walker.SearchEvery, 0.03f, 1f, "0.00 s");
            float f = PanelGUI.Slider("Keep the pose", feet, 0.1f, 3, "0.0"), t = PanelGUI.Slider("Obey the player", path, 0.1f, 3, "0.0");
            if (f != feet || t != path)
            {
                (feet, path) = (f, t);
                matcher.Weigh(feet, path);
            }
            PanelGUI.Value("Frames to choose from", $"{data.Frames:N0}");
            PanelGUI.Value("Looked at · time", $"{looked:0} · {searchMs:0.00} ms");
            PanelGUI.Value("Feet slip", $"{slip * 100:0.0} cm/s", slip < 0.03f ? new Color(0.5f, 0.95f, 0.6f) : new Color(1, 0.6f, 0.45f));
            PanelGUI.Value("Away from the wish", $"{apart * 100:0} cm");
            PanelGUI.Header("The moment being lived");
            var r = PanelGUI.Reserve(190);
            GUI.DrawTexture(r, map, ScaleMode.StretchToFill);
            Vector2 On(int frame)
            {
                var p = OnMap(frame);
                return new Vector2(r.x + Mathf.Clamp01(p.x) * r.width, r.yMax - Mathf.Clamp01(p.y) * r.height);
            }
            float dot = 5 * PanelGUI.Scale;
            for (int i = 14; i >= 0; i--) Dot(On(Mathf.Max(walker.Frame / data.PerTake * data.PerTake, walker.Frame - i * 3)), dot * (1 - i * 0.05f), new Color(1, 0.55f, 0.15f, 1 - i * 0.065f));
            if (walker.SinceJump < 0.4f) Dot(On(walker.From), dot, new Color(1, 1, 1, 1 - walker.SinceJump * 2.5f));
            PanelGUI.Muted($"Up: faster. Sideways: turning. Take {walker.Frame / data.PerTake + 1}, second {walker.Frame % data.PerTake / 60f:0.0}  ·  {walker.Jumps} jumps");
            PanelGUI.End();
        }

        static void Dot(Vector2 at, float size, Color c)
        {
            var before = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(new Rect(at.x - size / 2, at.y - size / 2, size, size), Texture2D.whiteTexture);
            GUI.color = before;
        }
    }
}

// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Gameplay.Shared;

namespace Gameplay.Parkour
{
    /// <summary> Pictures of the courier: each pose taken from the game itself, where it happens, with its own camera </summary>
    public sealed class Studio
    {
        public bool Shown { get; private set; }
        readonly List<(string name, Camera cam, int cell)> views = new List<(string, Camera, int)>();

        // Each camera sees its own courier only, not those posed next to it
        readonly Dictionary<Camera, GameObject> own = new Dictionary<Camera, GameObject>();
        void Only(ScriptableRenderContext context, Camera camera) { if (own.ContainsKey(camera)) foreach (var pair in own) pair.Value.SetActive(pair.Key == camera); }
        public void Close() => RenderPipelineManager.beginCameraRendering -= Only;

        /// <summary> Six moments of one stride of the sprint, each seen square from the side </summary>
        public void Stride(Hero hero, Place place, Graph graph, Camera main)
        {
            Shown = true; var root = new GameObject("Studio").transform;
            place.World.Restore(); var c = new Climber(place, graph); var poser = new Poser(hero.Rig); var pad = new Pad { Stick = Vector2.up, Yaw = 90f };
            void Run(float seconds) { for (float t = 0f; t < seconds; t += Climber.Dt) { c.Step(pad, Climber.Dt); poser.Step(c, c.World, Climber.Dt); } }
            Run(0.4f);
            main.cullingMask = 0; RenderPipelineManager.beginCameraRendering += Only;
            for (int i = 0; i < 6; i++)
            {
                var pose = new Skeleton(); pose.Copy(poser.Out); var tails = new[] { (Vector3[])poser.Threads.Tails[0].Clone(), (Vector3[])poser.Threads.Tails[1].Clone() };
                var cam = View(root, main, "Stride " + (i + 1), i, 3, 2);
                var figure = hero.Spawn(root); figure.Pose(pose, tails, 0f); own[cam] = figure.Root.gameObject;
                cam.fieldOfView = 26f; cam.transform.position = c.Feet + new Vector3(0f, 0.95f, -4.6f); cam.transform.LookAt(c.Feet + new Vector3(0f, 0.9f, 0f));
                // A stride at full speed is 2.45 m: a sixth of it between pictures
                Run(2.45f / Climber.RunSpeed / 6f);
            }
        }

        Camera View(Transform root, Camera main, string name, int cell, int across, int down)
        {
            var cam = new GameObject("View " + name).AddComponent<Camera>(); cam.transform.SetParent(root, false);
            cam.clearFlags = main.clearFlags; cam.backgroundColor = main.backgroundColor; cam.nearClipPlane = 0.05f; cam.farClipPlane = 600f;
            cam.rect = new Rect(cell % across / (float)across, 1f - (cell / across + 1) / (float)down, 1f / across, 1f / down);
            views.Add((name, cam, cell)); grid = (across, down); return cam;
        }
        (int across, int down) grid;

        public void Open(Hero hero, Place place, List<Ledge> ledges, Graph graph, Camera main, bool face)
        {
            Shown = true; var root = new GameObject("Studio").transform;
            var shots = new Dictionary<string, (Skeleton pose, Vector3[][] tails, Vector3 feet, float yaw)>();
            Climber c = null; Poser poser = null;
            void Keep(string name)
            {
                if (shots.ContainsKey(name)) return;
                var copy = new Skeleton(); copy.Copy(poser.Out); var tails = new[] { (Vector3[])poser.Threads.Tails[0].Clone(), (Vector3[])poser.Threads.Tails[1].Clone() };
                shots[name] = (copy, tails, c.Feet, c.Yaw);
                if (c.State == State.Rope) Cord(root, c.Rope);
            }
            void Fresh() { place.World.Restore(); c = new Climber(place, graph); poser = new Poser(hero.Rig); }
            void Run(Pad pad, float seconds) { for (float t = 0f; t < seconds; t += Climber.Dt) { c.Step(pad, Climber.Dt); poser.Step(c, c.World, Climber.Dt); } }

            // The pilot's own climb gives most of them
            Fresh(); Run(default, 1f); Keep("Idle"); var pilot = new Pilot(); float since = 0f; var was = c.State;
            for (float t = 0f; t < 150f && !c.Rang && !face; t += Climber.Dt)
            {
                c.Step(pilot.Drive(c, graph, c.World, Climber.Dt), Climber.Dt); poser.Step(c, c.World, Climber.Dt);
                since = c.State == was ? since + Climber.Dt : 0f; was = c.State; float part = c.Time / Mathf.Max(0.01f, c.Length);
                var goal = c.Goal;
                if (c.State == State.Ground && since > 0.6f && new Vector2(c.Speed.x, c.Speed.z).magnitude > 5.8f) Keep("Run");
                if (c.State == State.Air && goal != null && (goal.Node == null || goal.Node.Ledge == null) && goal.Way != Way.LeapBack && c.Flight > 0.4f) Keep("Jump");
                if (c.State == State.Air && goal != null && goal.Way == Way.LeapBack && c.Flight > 0.3f) Keep("Leap back");
                if (c.State == State.Climb && part > 0.55f) Keep("Climb up");
                if (c.State == State.Vault && part > 0.45f) Keep("Vault");
                if (c.State == State.Slide && since > 0.3f) Keep("Slide");
                                if (c.State == State.Land && part > 0.3f) Keep("Landing");
                if (c.State == State.Catch && c.Time > 0.42f) Keep("Hang");
            }
            if (!face)
            {
                // Hanging, and the hand that reaches for where Space would go
                void Hang(string name, int check, Vector2 stick)
                {
                    Fresh(); c.Checkpoint = check; c.Respawn(check); float yaw = c.Yaw; Run(default, 0.8f);
                    Run(new Pad { Stick = stick, Yaw = yaw }, stick.x != 0f ? 0.3f : 0.5f); Keep(name);
                }
                Hang("Reach up", 9, Vector2.up); Hang("Reach left", 10, Vector2.left);
                // A run at the low wall, and a swing on the first rope
                Fresh(); Run(default, 0.2f);
                for (float t = 0f; t < 4f && !shots.ContainsKey("Vault"); t += Climber.Dt)
                {
                    Run(new Pad { Stick = Vector2.up, Yaw = 90f, Jump = c.State == State.Ground && c.Feet.x > -1.5f && c.Feet.x < -0.3f }, Climber.Dt);
                    if (c.State == State.Vault && c.Time > 0.28f) Keep("Vault");
                }
                if (place.Ropes.Count > 0) { Fresh(); c.Hang(place.Ropes[0], new Vector3(3f, 0f, 0f)); Run(default, 0.35f); Keep("Rope"); }
            }

            main.cullingMask = 0; RenderPipelineManager.beginCameraRendering += Only;
            var order = face ? new[] { "Idle", "Idle" } : new[] { "Idle", "Run", "Jump", "Hang", "Reach left", "Reach up", "Leap back", "Climb up", "Vault", "Slide", "Rope", "Landing" };
            int across = face ? 2 : 4, down = face ? 1 : 3;
            for (int i = 0; i < order.Length; i++)
            {
                if (!shots.TryGetValue(order[i], out var shot)) continue;
                var cam = View(root, main, face ? (i == 0 ? "Front" : "Three quarters") : order[i], i, across, down);
                if (!face || i == 0) { var figure = hero.Spawn(root); figure.Pose(shot.pose, shot.tails, 0f); if (!face) own[cam] = figure.Root.gameObject; }
                var s = shot.pose;
                if (face)
                {
                    var head = s.At[Bones.Head] + s.Turn[Bones.Head] * new Vector3(0f, 0.065f, 0.02f); var way = s.Turn[Bones.Head] * Quaternion.Euler(-2f, i == 0 ? 0f : 38f, 0f) * Vector3.forward;
                    cam.fieldOfView = 24f; cam.transform.position = head + way * 0.95f; cam.transform.LookAt(head);
                }
                else
                {
                    // From the side and a little behind, where no stone is in the way
                    var middle = (s.At[Bones.Hips] + s.At[Bones.Neck]) * 0.5f; cam.fieldOfView = 34f;
                    float best = -1f; var from = Vector3.back;
                    foreach (float turn in new[] { -55f, 55f, -90f, 90f, -130f, 130f, -20f, 20f, 180f })
                    {
                        var dir = Quaternion.Euler(8f, shot.yaw + 180f + turn, 0f) * Vector3.forward; dir.y = 0.16f; dir.Normalize();
                        float free = place.World.Ray(middle, dir, 4.2f, out var hit) ? hit.Distance - 0.1f : 4.2f;
                        if (free > best + 0.3f) { best = free; from = dir; }
                        if (free >= 4.1f) break;
                    }
                    cam.transform.position = middle + from * Mathf.Min(3.7f, best); cam.transform.LookAt(middle);
                }
            }
        }

        static void Cord(Transform root, Rope r)
        {
            for (int i = 1; i < r.Points.Length; i++)
            {
                var a = r.Points[i - 1]; var d = r.Points[i] - a; var piece = LevelKit.Visual(root, PrimitiveType.Cylinder, new Color(0.42f, 0.3f, 0.16f)).transform;
                piece.SetPositionAndRotation(a + d * 0.5f, Quaternion.FromToRotation(Vector3.up, d)); piece.localScale = new Vector3(0.045f, d.magnitude * 0.5f, 0.045f);
            }
        }

        public void Labels(float scale)
        {
            // Beside the help panel, not under it
            float left = PanelGUI.LeftInset / Screen.width; var (across, down) = grid;
            foreach (var (name, cam, cell) in views) cam.rect = new Rect(left + (1f - left) * (cell % across) / across, 1f - (cell / across + 1) / (float)down, (1f - left) / across, 1f / down);

            foreach (var (name, cam, _) in views)
            {
                var r = cam.pixelRect; var style = LabSkin.Label(16f, scale, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
                var box = new Rect(r.x + 8f * scale, Screen.height - r.yMax + 8f * scale, 150f * scale, 28f * scale);
                LabSkin.DrawRounded(box, 8f * scale, new Color(0.05f, 0.06f, 0.09f, 0.75f)); GUI.Label(new Rect(box.x + 10f * scale, box.y, box.width, box.height), name, style);
            }
        }
    }
}

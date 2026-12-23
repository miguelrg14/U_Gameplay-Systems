// Miguel Rodríguez Gallego
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using Gameplay.Shared;

namespace Gameplay.Parkour
{
    /// <summary> A courier climbs a ruined monastery to ring its last bell. Holds are found in the stone, not marked by hand </summary>
    [DemoScene("PK_Parkour")]
    public class ParkourDemo : MonoBehaviour
    {
        Place place; List<Ledge> ledges; Graph graph; Climber climber; Pilot pilot = new Pilot(); ShapeBatch shapes; Camera cam;
        Hero wardrobe; Sound sound; bool captured; int reached; float told; Hero.Figure figure; Poser poser; readonly Studio studio = new Studio();
        Transform level; Scenery scenery; readonly Eye eye = new Eye(); Stats stats;
        bool ready, auto = true, mouse, show, lab, still, fixedView, jump, low; int seed = 1; float hard = 0.5f, yaw = 70f, pitch = 14f, distance = 5.2f, owed, idle, took = -1f; Vector3 before;

        static float Arg(string name, float otherwise) { var args = Environment.GetCommandLineArgs(); int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length && float.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : otherwise; }
        static bool Has(string name) => Array.IndexOf(Environment.GetCommandLineArgs(), name) >= 0;

        IEnumerator Start()
        {
            cam = Camera.main; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.55f, 0.62f, 0.75f); cam.nearClipPlane = 0.15f; cam.farClipPlane = 600f; shapes = new ShapeBatch();
            if (Has("-pkLab")) { lab = true; seed = (int)Arg("-pkLab", 1f); }
            captured = Has("-captureScene"); sound = new Sound(gameObject);
            wardrobe = new Hero(); yield return wardrobe.Build(1.6f);
            yield return Load();
            // -pkAt N, -pkLab SEED, -pkPilot SECONDS, -pkGraph (ledges and graph), -pkYaw, -pkPitch, -pkDist, -pkStill: for pictures
            int at = (int)Arg("-pkAt", -1f); if (at >= 0) { climber.Checkpoint = Mathf.Min(at, place.Checks.Count - 1); climber.Respawn(climber.Checkpoint); auto = false; }
            show = Has("-pkGraph"); still = Has("-pkStill");
            for (float t = Arg("-pkPilot", 0f); t > 0f; t -= Climber.Dt) { climber.Step(pilot.Drive(climber, graph, climber.World, Climber.Dt), Climber.Dt); poser.Step(climber, climber.World, Climber.Dt); auto = true; }
            // a still needs the courier standing somewhere
            if (still && !Has("-pkPilot")) for (int i = 0; i < 120; i++) { climber.Step(new Pad { Yaw = climber.Yaw }, Climber.Dt); poser.Step(climber, climber.World, Climber.Dt); }
            if (climber.Rang) took = climber.Clock;
            before = climber.Feet; fixedView = Has("-pkYaw"); yaw = Arg("-pkYaw", 80f); pitch = Arg("-pkPitch", 14f); distance = Arg("-pkDist", 5.2f);
            // -pkStats: frames a second, draw calls and triangles to the log, after letting things settle
            if (Has("-pkStats")) { stats = new Stats(); stats.Ready(); }
            // -pkSheet: a dozen poses, each where the game strikes it. -pkFace: the face, from two sides
            if (Has("-pkSheet") || Has("-pkFace")) studio.Open(wardrobe, place, ledges, graph, cam, Has("-pkFace"));
            if (Has("-pkStride")) studio.Stride(wardrobe, place, graph, cam);
            var path = Array.IndexOf(Environment.GetCommandLineArgs(), "-pkThumb");
            if (path >= 0) StartCoroutine(Thumbnail(Environment.GetCommandLineArgs()[path + 1]));
        }

        /// <summary> -pkThumb FILE: the view alone, small, for the card of the menu </summary>
        IEnumerator Thumbnail(string file)
        {
            yield return new WaitForSeconds(2f);
            var small = new RenderTexture(640, 360, 24) { antiAliasing = 4 }; thumb = true; cam.targetTexture = small;
            yield return null; yield return new WaitForEndOfFrame();
            var flat = RenderTexture.GetTemporary(640, 360, 0); Graphics.Blit(small, flat); RenderTexture.active = flat;
            var picture = new Texture2D(640, 360, TextureFormat.RGB24, false); picture.ReadPixels(new Rect(0f, 0f, 640f, 360f), 0, 0); picture.Apply();
            System.IO.File.WriteAllBytes(file, picture.EncodeToPNG()); Application.Quit();
        }
        bool thumb;

        IEnumerator Load()
        {
            ready = false; place = lab ? Lab.Wall(seed, hard) : Place.Monastery();
            var clock = System.Diagnostics.Stopwatch.StartNew(); graph = new Graph();
            // On a thread of its own where there are threads; the web takes a good share of each frame, since there is nothing else to show
            if (Application.platform != RuntimePlatform.WebGLPlayer)
            {
                var world = place.World; var ropes = place.Ropes; var net = graph;
                var work = System.Threading.Tasks.Task.Run(() => { var found = LedgeFinder.Find(world); var run = net.Build(world, found, ropes, 1e9f); while (run.MoveNext()) { } Compile(); return found; });
                while (!work.IsCompleted) yield return null;
                ledges = work.Result;
            }
            else { ledges = LedgeFinder.Find(place.World); yield return null; yield return graph.Build(place.World, ledges, place.Ropes, 40f); }
            Debug.Log($"Stone read in {clock.ElapsedMilliseconds} ms, ready {Mathf.RoundToInt(Time.realtimeSinceStartup * 1000f)} ms after start");
            if (level != null) Destroy(level.gameObject); level = new GameObject("Level").transform; level.SetParent(transform, false);
            if (scenery == null) scenery = new Scenery();
            scenery.Build(level, place, ledges, !lab); scenery.Sound = sound; eye.Place = place; reached = 0; told = 0f;
            climber = new Climber(place, graph); climber.Said += sound.Hear; pilot = new Pilot(); poser = new Poser(wardrobe.Rig); figure = wardrobe.Spawn(level); before = climber.Feet; eye.Snap(); eye.Yaw = 80f; took = -1f; ready = true;
        }

        /// <summary>
        ///     The desktop player compiles each method the first time it runs, which showed as long frames in the middle of a climb:
        ///     all of ours are compiled beforehand, away from the main thread
        /// </summary>
        static void Compile()
        {
            const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
            foreach (var type in typeof(ParkourDemo).Assembly.GetTypes())
            {
                if (type.ContainsGenericParameters) continue;
                foreach (var method in type.GetMethods(All)) if (!method.IsAbstract && !method.ContainsGenericParameters) method.MethodHandle.GetFunctionPointer();
            }
        }

        void OnDestroy() { studio.Close(); shapes?.Dispose(); wardrobe?.Dispose(); scenery?.Dispose(); sound?.Dispose(); stats?.Dispose(); Mouse(false); }

        void Mouse(bool on) { mouse = on; Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = !on; }

        // ───────────────────────────── Every frame ─────────────────────────────

        void Update()
        {
            if (!ready || studio.Shown) return;
            stats?.Step();
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            if (mouse && Cursor.lockState != CursorLockMode.Locked) Mouse(false); bool click = !captured && LabInput.LeftDown && !LabInput.MouseOverPanel && LabInput.MousePosition.x > PanelGUI.LeftInset;
            if (click) sound.Started = true;
            if (!mouse) { if (click) Mouse(true); }
            else { var d = LabInput.Look * 0.12f; eye.Move(d.x, -d.y); }
            if (!fixedView) yaw = eye.Yaw;

            var stick = new Vector2((LabInput.KeyHeld(Key.D) ? 1f : 0f) - (LabInput.KeyHeld(Key.A) ? 1f : 0f), (LabInput.KeyHeld(Key.W) ? 1f : 0f) - (LabInput.KeyHeld(Key.S) ? 1f : 0f));
            if (LabInput.KeyDown(Key.Space)) jump = true; if (LabInput.KeyDown(Key.C)) low = true;
            if (stick != Vector2.zero || jump || low) { auto = false; idle = 0f; } else idle += dt;
            if (LabInput.KeyDown(Key.P)) { auto = !auto; pilot.Reset(); }
            if (LabInput.KeyDown(Key.R)) Back(); if (LabInput.KeyDown(Key.G)) show = !show;
            if (LabInput.KeyDown(Key.L)) { Switch(!lab, seed); return; } if (LabInput.KeyDown(Key.N)) { Switch(true, seed + 1); return; }

            if (!still)
            {
                owed = Mathf.Min(owed + dt, 12f * Climber.Dt);
                while (owed >= Climber.Dt)
                {
                    owed -= Climber.Dt; before = climber.Feet; stats?.Start();
                    var pad = auto ? pilot.Drive(climber, graph, climber.World, Climber.Dt) : new Pad { Stick = Vector2.ClampMagnitude(stick, 1f), Yaw = yaw, Pitch = pitch, Jump = jump, JumpHeld = LabInput.KeyHeld(Key.Space), Low = low, Walk = LabInput.Shift };
                    jump = low = false; stats?.Mark(0); climber.Step(pad, Climber.Dt); stats?.Mark(1); poser.Step(climber, climber.World, Climber.Dt); stats?.Mark(2);
                    if (climber.Rang && took < 0f) took = climber.Clock;
                }
            }
            sound.Step(climber, dt);
            if (climber.Checkpoint > reached) told = 3f; reached = climber.Checkpoint; told -= dt;
            Show(dt);
        }

        void Switch(bool toLab, int number) { lab = toLab; seed = number; StartCoroutine(Load()); }
        void Back() { climber.Respawn(climber.Checkpoint); pilot.Reset(); }

        void Show(float dt)
        {
            var feet = still ? climber.Feet : Vector3.Lerp(before, climber.Feet, owed / Climber.Dt);
            stats?.Start(); figure.Pose(poser.Out, poser.Threads.Tails, dt); stats?.Mark(3);
            float field = 55f;
            if (fixedView)
            {
                // A camera set by hand, for pictures
                var turn = Quaternion.Euler(pitch, yaw, 0f); var focus = feet + Vector3.up * 1.3f;
                cam.transform.SetPositionAndRotation(focus + turn * Vector3.back * distance, turn); Shader.SetGlobalFloat("_PkFade", 0f);
            }
            else
            {
                var next = climber.State == State.Air && climber.Goal != null ? climber.Goal.Point : climber.Aim != null ? climber.Aim.Point : place.Checks.Count > 0 ? place.Checks[Mathf.Min(climber.Checkpoint + 1, place.Checks.Count - 1)].Feet : feet + climber.Speed;
                // Stills want the camera already where it would settle
                if (still) { eye.Snap(); }
                // Until the courier sets off, the camera looks up at where he is going
                bool start = !lab && climber.Checkpoint == 0 && climber.Clock < 2.5f && climber.Feet.x < -4f;
                eye.Tilt = start ? -9f : float.NaN; if (start) next = place.Bell;
                eye.Step(climber.World, climber, feet, next, Mathf.Max(dt, 1e-3f)); field = eye.Field;
                cam.transform.SetPositionAndRotation(eye.At, eye.Turn);
                Shader.SetGlobalFloat("_PkFade", Mathf.Clamp01((1.3f - (eye.At - eye.Anchor).magnitude) / 0.8f) * 0.85f);
            }
            cam.ResetProjectionMatrix(); cam.fieldOfView = field; var lens = cam.projectionMatrix; if (!thumb) lens.m02 += -(PanelGUI.LeftInset - PanelGUI.ScreenWidth) / Screen.width; cam.projectionMatrix = lens;
            stats?.Mark(4); scenery.Step(place, climber, feet, cam.transform, dt, poser.Out); stats?.Mark(5);
            Debugging();
        }

        // ───────────────────────────── Debug drawing ─────────────────────────────

        void Cross(Vector3 p, float r, Color c) { shapes.Line(p - Vector3.right * r, p + Vector3.right * r, c); shapes.Line(p - Vector3.up * r, p + Vector3.up * r, c); shapes.Line(p - Vector3.forward * r, p + Vector3.forward * r, c); }

        /// <summary> A small ring that faces the camera </summary>
        void Ring(Vector3 at, float r, Color c)
        {
            Vector3 right = cam.transform.right * r, up = cam.transform.up * r, last = at + right;
            for (int i = 1; i <= 20; i++) { float a = i * Mathf.PI / 10f; var p = at + right * Mathf.Cos(a) + up * Mathf.Sin(a); shapes.Line(last, p, c); last = p; }
        }

        void Trace(Arc a, Color c) { var last = a.At(0f); for (int i = 1; i <= 24; i++) { var p = a.At(a.Time * i / 24f); shapes.Line(last + Vector3.up, p + Vector3.up, c); last = p; } }

        void Debugging()
        {
            shapes.Clear();
            var aim = climber.Aim;
            // The ring says where Space would go: only when that matters, on a hold or at the brink
            var brink = climber.Feet + Climber.Look(climber.Yaw, 0f) * 1.1f + Vector3.up * 0.3f;
            if (aim != null && (climber.Hold != null || (climber.State == State.Ground && !climber.World.Ray(brink, Vector3.down, 0.9f, out _)))) Ring(aim.Point, 0.14f, new Color(1f, 0.95f, 0.85f, 0.9f));
            if (show && aim != null && aim.Arc.Time > 0f) Trace(aim.Arc, new Color(1f, 1f, 1f, 0.7f));
            if (show)
            {
                foreach (var l in ledges)
                {
                    if (l.Stone.Gone) continue;
                    for (int i = 1; i < l.Samples.Length; i++)
                    {
                        var s = l.Samples[i]; var colour = !s.Free || s.Low <= LedgeFinder.High ? new Color(0.3f, 0.9f, 1f) : s.Braced ? new Color(0.2f, 1f, 0.35f) : new Color(1f, 0.35f, 0.9f);
                        for (int j = 0; j < 4; j++) { var o = l.Normal * (0.012f + 0.008f * (j / 2)) + Vector3.up * (0.012f + 0.008f * (j % 2)); shapes.Line(l.Samples[i - 1].Edge + o, s.Edge + o, colour); }
                    }
                }
                foreach (var a in graph.Nodes)
                {
                    if (a.Gone || (a.Feet - climber.Feet).sqrMagnitude > 900f) continue;
                    Cross(a.Ledge != null ? a.Grip : a.Feet + Vector3.up * 0.03f, 0.05f, a.Ledge != null ? Color.white : new Color(0.3f, 0.35f, 0.4f));
                    foreach (var e in graph.From[a.Id])
                    {
                        var b = graph.Nodes[e.To]; if (b.Gone || e.Way == Way.Walk) continue;
                        bool flight = e.Way >= Way.LeapUp && e.Way <= Way.DropTo; if (!flight && e.Way != Way.Rope) continue;
                        shapes.Line(a.Ledge != null ? a.Grip : a.Feet, b.Ledge != null ? b.Grip : b.Feet, new Color(1f, 0.75f, 0.2f, 0.16f));
                    }
                }
            }
            if (auto && pilot.Plan != null)
            {
                for (int i = Mathf.Max(1, pilot.Step); i < pilot.Plan.Count; i++)
                {
                    Node a = graph.Nodes[pilot.Plan[i - 1].To], b = graph.Nodes[pilot.Plan[i].To];
                    if (show) shapes.Line((a.Ledge != null ? a.Grip : a.Feet) + Vector3.up * 0.05f, (b.Ledge != null ? b.Grip : b.Feet) + Vector3.up * 0.05f, new Color(1f, 0.2f, 0.15f));
                }
            }
            shapes.Render();
        }

        // ───────────────────────────── Panel ─────────────────────────────

        void OnGUI()
        {
            float scale = OverlayScale.Current; GUI.skin = LabSkin.Get(scale); float cx = (Screen.width + PanelGUI.LeftInset - PanelGUI.ScreenWidth) * 0.5f;
            if (studio.Shown) { studio.Labels(scale); return; }
            PanelGUI.Begin(); PanelGUI.Title("The Last Bell", lab ? "Wall " + seed.ToString(CultureInfo.InvariantCulture) : "The monastery");
            if (!ready)
            {
                PanelGUI.Muted("Reading the stone...");
                var bar = GUILayoutUtility.GetRect(10f, 8f * scale, GUILayout.ExpandWidth(true));
                LabSkin.DrawRounded(bar, 4f * scale, new Color(1f, 1f, 1f, 0.12f));
                bar.width *= Mathf.Clamp(graph != null ? graph.Progress : 0f, 0.03f, 1f); LabSkin.DrawRounded(bar, 4f * scale, new Color(0.95f, 0.66f, 0.25f));
                PanelGUI.End(); return;
            }
            var next = place.Checks[Mathf.Min(climber.Checkpoint + 1, place.Checks.Count - 1)];
            PanelGUI.Header("Climb"); PanelGUI.Value("State", climber.State.ToString()); PanelGUI.Value("Next", next.Name); PanelGUI.Value("Time", climber.Clock.ToString("0", CultureInfo.InvariantCulture) + " s"); PanelGUI.Value("Falls", climber.Falls.ToString(CultureInfo.InvariantCulture));
            auto = PanelGUI.Toggle("Autopilot (P)", auto); climber.Buffered = PanelGUI.Toggle("Forgive early and late presses", climber.Buffered); climber.Coyote = climber.Buffered ? 0.12f : 0f;
            if (PanelGUI.Button("Last checkpoint (R)")) Back();
            PanelGUI.Header("The stone"); PanelGUI.Value("Holds found", ledges.Count.ToString(CultureInfo.InvariantCulture)); PanelGUI.Value("Places in the graph", graph.Nodes.Count.ToString(CultureInfo.InvariantCulture)); show = PanelGUI.Toggle("Show ledges and graph (G)", show);
            PanelGUI.Header("Sound"); sound.Muted = PanelGUI.Toggle("Mute", sound.Muted); sound.Volume = GUILayout.HorizontalSlider(sound.Volume, 0f, 1f);
            PanelGUI.Header("Lab"); if (PanelGUI.Button(lab ? "Back to the monastery (L)" : "A random wall (L)")) Switch(!lab, seed); if (PanelGUI.Button("Another wall (N)")) Switch(true, seed + 1);
            PanelGUI.Value("How hard, next wall", hard.ToString("0.00", CultureInfo.InvariantCulture)); hard = GUILayout.HorizontalSlider(hard, 0f, 1f);
            PanelGUI.End();
            if (told > 0f && !climber.Rang) Line("Checkpoint: " + place.Checks[climber.Checkpoint].Name, cx, Screen.height * 0.12f, scale);
            if (!mouse && !still) Line("Click to look around with the mouse", cx, Screen.height * 0.86f, scale);
            if (climber.Rang) Line("The bell rings. " + took.ToString("0.0", CultureInfo.InvariantCulture) + " s, " + climber.Falls.ToString(CultureInfo.InvariantCulture) + " falls", cx, Screen.height * 0.2f, scale);
            else if (!auto && idle > 20f) Line("Press P and the courier goes on alone", cx, Screen.height * 0.2f, scale);
        }

        static void Line(string text, float x, float y, float scale) { var style = LabSkin.Label(17f, scale, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter); var size = style.CalcSize(new GUIContent(text)); var r = new Rect(x - size.x * 0.5f - 14f * scale, y - 16f * scale, size.x + 28f * scale, 32f * scale); LabSkin.DrawRounded(r, 10f * scale, new Color(0.05f, 0.06f, 0.09f, 0.75f)); GUI.Label(r, text, style); }
    }
}

// Miguel Rodríguez Gallego
using System;
using System.Collections;
using System.Globalization;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Gameplay.Shared;

namespace Gameplay.Cameras
{
    /// <summary> A night market seen by a whole camera system, which shows what it is thinking </summary>
    [DemoScene("CM_Cameras")]
    public class CamerasDemo : MonoBehaviour
    {
        Session session; Scenery scenery; Figure[] figures; Map map; Sound sound; Camera cam; Material paint, ground;
        bool mouse, debug = true, captured, thumb, still; ShapeBatch shadows; int mapWait = 3; float sparks = 9f; Vector3 sparkAt;
        readonly ChartSeries speed = new ChartSeries(new Color(0.4f, 0.85f, 1f), 400), turn = new ChartSeries(new Color(1f, 0.75f, 0.3f), 400);
        readonly ChartSeries[] speedList = new ChartSeries[1], turnList = new ChartSeries[1];
        Shot before; float charted;
        readonly Vector4[] lampAt = new Vector4[6], lampColour = new Vector4[6];
        // -camStats: frames a second and what each frame draws
        ProfilerRecorder draws, triangles; float since; int frames; float worst; bool stats;

        static float Arg(string name, float otherwise) { var args = Environment.GetCommandLineArgs(); int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length && float.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : otherwise; }
        static bool Has(string name) => Array.IndexOf(Environment.GetCommandLineArgs(), name) >= 0;

        IEnumerator Start()
        {
            cam = Camera.main; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.012f, 0.018f, 0.05f); cam.nearClipPlane = 0.08f; cam.farClipPlane = 200f;
            cam.cullingMask &= ~(1 << Map.Layer);
            captured = Has("-captureScene");
            session = new Session(); sound = new Sound(gameObject);
            yield return null;
            var level = new GameObject("Level").transform; level.SetParent(transform, false);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            scenery = new Scenery(session.Scene.Stage, level);
            Debug.Log($"Market built and lit in {clock.ElapsedMilliseconds} ms, {scenery.Triangles} triangles");
            paint = new Material(Resources.Load<Shader>("Cam-Lit")) { hideFlags = HideFlags.DontSave }; paint.SetFloat("_Dynamic", 1f); paint.SetFloat("_Shine", 0.35f);
            var stage = session.Scene.Stage;
            figures = new[]
            {
                new Figure(Look.Courier, stage, paint, transform, "Courier"), new Figure(Look.Friend, stage, paint, transform, "Friend"), new Figure(Look.Cook, stage, paint, transform, "Cook"),
                new Figure(Look.Rival, stage, paint, transform, "Rival"), new Figure(Look.Vendor, stage, paint, transform, "Vendor"),
            };
            map = new Map(transform); shadows = new ShapeBatch(); speedList[0] = speed; turnList[0] = turn;
            Plain(cam); Plain(map.Eye); map.Eye.allowMSAA = false;
            RenderPipelineManager.beginCameraRendering += Before;

            // For pictures: -camAt SECONDS of the autopilot first, -camView N (1 to 9), -camCine, -camSimple, -camNoDebug, -camStill
            session.Scene.Aspect = Aspect();
            for (float t = Arg("-camAt", 0f); t > 0f; t -= 1f / 60f) session.Step(default, 1f / 60f);
            int view = (int)Arg("-camView", 0f); if (view > 0) session.Director.Forced = (Cam)(view - 1);
            if (Has("-camCine")) session.Cinematic = true;
            if (Has("-camSimple")) session.Director.Forced = Cam.Simple;
            if (Has("-camNoDebug")) debug = false;
            still = Has("-camStill");
            if (Has("-camStats")) { stats = true; Application.runInBackground = true; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count"); triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count"); since = Time.realtimeSinceStartup + 2f; }
            var args = Environment.GetCommandLineArgs(); int path = Array.IndexOf(args, "-camThumb");
            if (path >= 0) StartCoroutine(Thumbnail(args[path + 1]));
            // the first picture is already from the camera, not from where the scene left it
            session.Step(default, 1f / 60f); Show(0f);
        }

        /// <summary> -camThumb FILE: the view alone, small, for the card of the menu </summary>
        IEnumerator Thumbnail(string file)
        {
            yield return new WaitForSeconds(1.5f);
            var small = new RenderTexture(640, 360, 24) { antiAliasing = 4 }; thumb = true; cam.targetTexture = small;
            yield return null; yield return new WaitForEndOfFrame();
            var flat = RenderTexture.GetTemporary(640, 360, 0); Graphics.Blit(small, flat); RenderTexture.active = flat;
            var picture = new Texture2D(640, 360, TextureFormat.RGB24, false); picture.ReadPixels(new Rect(0f, 0f, 640f, 360f), 0, 0); picture.Apply();
            System.IO.File.WriteAllBytes(file, picture.EncodeToPNG()); Application.Quit();
        }

        /// <summary> Nothing here needs the copies of depth and colour the project keeps for other demos </summary>
        static void Plain(Camera c)
        {
            c.allowHDR = false; var more = c.GetUniversalAdditionalCameraData();
            more.requiresDepthTexture = false; more.requiresColorTexture = false; more.renderShadows = false; more.renderPostProcessing = false;
        }

        void Before(ScriptableRenderContext context, Camera which) => Shader.SetGlobalFloat("_CamCut", which != cam ? 2.9f : 0f);

        void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering -= Before; Shader.SetGlobalFloat("_CamCut", 0f);
            scenery?.Dispose(); if (figures != null) foreach (var f in figures) f.Dispose(); map?.Dispose(); shadows?.Dispose(); sound?.Dispose();
            if (paint != null) Destroy(paint); if (stats) { draws.Dispose(); triangles.Dispose(); }
            Mouse(false);
        }

        void Mouse(bool on) { mouse = on; Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = !on; }

        static float Aspect() => Mathf.Max(0.9f, (Screen.width - PanelGUI.ScreenWidth - PanelGUI.LeftInset) / Mathf.Max(1f, Screen.height));

        void Update()
        {
            if (map == null) return;
            if (stats) Count();
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            if (mouse && Cursor.lockState != CursorLockMode.Locked) Mouse(false);
            bool click = !captured && LabInput.LeftDown && !LabInput.MouseOverPanel && LabInput.MousePosition.x > PanelGUI.LeftInset && LabInput.MousePosition.y > 50f;
            var pad = new Pad { Run = LabInput.Shift };
            if (click) sound.Started = true;
            if (!mouse) { if (click) Mouse(true); }
            else { var d = LabInput.Look * 0.12f; pad.LookX = d.x; pad.LookY = -d.y; }
            pad.Stick = new Vector2((LabInput.KeyHeld(Key.D) ? 1f : 0f) - (LabInput.KeyHeld(Key.A) ? 1f : 0f), (LabInput.KeyHeld(Key.W) ? 1f : 0f) - (LabInput.KeyHeld(Key.S) ? 1f : 0f));

            var director = session.Director;
            if (pad.Stick != Vector2.zero) session.Cinematic = false;
            if (LabInput.KeyDown(Key.P)) { if (session.Auto) session.Auto = false; else session.Resume(); }
            if (LabInput.KeyDown(Key.C)) { session.Cinematic = !session.Cinematic; director.Cinema.Begin(); }
            if (LabInput.KeyDown(Key.Digit0)) { director.Forced = null; session.Cinematic = false; }
            for (int i = 0; i < 9; i++) if (LabInput.KeyDown(Key.Digit1 + i)) Force((Cam)i);
            if (LabInput.KeyDown(Key.V)) director.Forced = director.Forced == Cam.Simple ? (Cam?)null : Cam.Simple;
            if (LabInput.KeyDown(Key.B)) debug = !debug;
            if (LabInput.KeyDown(Key.K)) { director.Shake.Add(0.8f); sound.Hear(Cue.Drum); }
            if (LabInput.KeyDown(Key.Z)) director.Dolly();
            if (LabInput.KeyDown(Key.R)) session.Restart();

            session.Scene.Aspect = Aspect();
            if (!still)
            {
                // long frames in two or three parts, so walking does not pass through things
                int parts = Mathf.Max(1, Mathf.CeilToInt(dt * 30f));
                for (int i = 0; i < parts; i++)
                {
                    session.Step(pad, dt / parts); pad.LookX = pad.LookY = 0f;
                    if (session.Said != Cue.None) { sound.Hear(session.Said); if (session.Said == Cue.Cracker) { sparks = 0f; sparkAt = session.Rival.Feet + new Vector3(-0.6f, 0.1f, -0.7f); } }
                    if (director.Cut) sound.Cut();
                }
            }
            sound.Walk(new Vector2(session.Hero.Velocity.x, session.Hero.Velocity.z).magnitude, dt);
            Show(dt);
        }

        void Force(Cam which) { session.Cinematic = false; session.Director.Forced = which; }

        void Show(float dt)
        {
            var d = session.Director; var shot = d.Shown; var s = session;
            cam.transform.SetPositionAndRotation(shot.At, shot.Turn);
            cam.ResetProjectionMatrix(); cam.fieldOfView = shot.Field;
            var lens = cam.projectionMatrix; if (!thumb) lens.m02 += -(PanelGUI.LeftInset - PanelGUI.ScreenWidth) / Screen.width; cam.projectionMatrix = lens;

            var talking = d.Live != null && d.Live.Id == Cam.Cine;
            float Talk(int who) => talking && d.Cinema.Speaker == who ? 1f : 0f;
            var vendor = new Actor { Feet = new Vector3(0.2f, 0f, 1.15f), Yaw = 180f };
            figures[0].Step(s.Hero, s.Director.Live != null && d.Live.Id == Cam.Lock ? s.Rival.Head : talking ? s.Cook.Head : s.Hero.Head + Mathq.Ahead(s.Hero.Yaw, 4f) * 3f, 0f, dt);
            figures[1].Step(s.Friend, talking ? s.Cook.Head : s.Hero.Head, Talk(1), dt);
            figures[2].Step(s.Cook, (s.Cook.Feet - s.Hero.Feet).sqrMagnitude < 16f && !talking ? s.Hero.Head : s.Friend.Head, Talk(0), dt);
            figures[3].Step(s.Rival, s.Hero.Head, 0f, dt);
            figures[4].Step(vendor, (vendor.Feet - s.Hero.Feet).sqrMagnitude < 36f ? s.Hero.Head : vendor.Head + Vector3.back * 3f, 0f, dt);
            // the courier's own head is not in the way of his own eyes
            figures[0].Root.gameObject.SetActive((shot.At - s.Hero.Head).sqrMagnitude > 0.3f);

            Lamps(s.Hero.Chest);
            scenery.Step(shot.At, s.Hero.Chest, s.Hero.Head, dt);
            Shadows(dt);
            // the second picture is drawn one frame in four: it costs as much as the first
            bool drawn = debug && (mapWait = (mapWait + 1) % 4) == 0;
            if (drawn) map.Draw(s);
            map.Eye.enabled = drawn;

            // How fast the picture moves and turns
            if (!d.Cut && dt > 1e-4f) { charted += dt; speed.Add(charted, (d.Clean.At - before.At).magnitude / dt); turn.Add(charted, new Vector2(Mathf.DeltaAngle(before.Yaw, d.Clean.Yaw), d.Clean.Pitch - before.Pitch).magnitude / dt); }
            before = d.Clean;
            if (charted > 20f) { charted = 0f; speed.Clear(); turn.Clear(); }
        }

        /// <summary> The six lamps nearest the courier light whoever moves </summary>
        void Lamps(Vector3 near)
        {
            var lamps = scenery.Lamps; int taken = 0;
            float last = -1f;
            for (int k = 0; k < 6; k++)
            {
                int best = -1; float least = float.MaxValue;
                for (int i = 0; i < lamps.Count; i++) { float far = (lamps[i].at - near).sqrMagnitude + i * 1e-4f; if (far > last && far < least) { least = far; best = i; } }
                if (best < 0) break;
                last = least; lampAt[taken] = lamps[best].at; lampColour[taken] = (Vector4)(lamps[best].colour * 1.5f); taken++;
            }
            Shader.SetGlobalVectorArray("_CamLampAt", lampAt); Shader.SetGlobalVectorArray("_CamLampColour", lampColour);
        }

        readonly Vector3[] blob = new Vector3[3];
        void Shadows(float dt)
        {
            shadows.Clear(); var stage = session.Scene.Stage;
            void Blob(Vector3 feet, float r)
            {
                var at = new Vector3(feet.x, stage.Ground(feet.x, feet.z, feet.y) + 0.014f, feet.z); const int Sides = 14;
                for (int ring = 0; ring < 3; ring++)
                    for (int i = 0; i < Sides; i++)
                    {
                        float a = i * Mathf.PI * 2f / Sides, b = (i + 1) * Mathf.PI * 2f / Sides, k = r * (1f - ring * 0.27f);
                        blob[0] = at; blob[1] = at + new Vector3(Mathf.Cos(b) * k, 0f, Mathf.Sin(b) * k); blob[2] = at + new Vector3(Mathf.Cos(a) * k, 0f, Mathf.Sin(a) * k);
                        shadows.ConvexPolygon(blob, new Color(0f, 0f, 0f, 0.2f));
                    }
            }
            Blob(session.Hero.Feet, 0.36f); Blob(session.Friend.Feet, 0.32f); Blob(session.Cook.Feet, 0.45f); Blob(session.Rival.Feet, 0.42f); Blob(new Vector3(0.2f, 0f, 1.15f), 0.4f);
            // a cracker going off at the rival's feet
            sparks += dt;
            if (sparks < 0.55f)
                for (int i = 0; i < 46; i++)
                {
                    float a = i * 2.4f, e = 0.25f + Mathf.Repeat(i * 0.37f, 1.2f), v = 1.5f + Mathf.Repeat(i * 0.71f, 2f);
                    var way = new Vector3(Mathf.Cos(a) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Sin(a) * Mathf.Cos(e)) * v;
                    var p = sparkAt + way * sparks + Vector3.down * (4f * sparks * sparks);
                    shadows.Line(p, p - way * 0.05f, new Color(1f, 0.55f + 0.4f * Mathf.Repeat(i * 0.13f, 1f), 0.25f, 1f - sparks / 0.55f));
                }
            shadows.Render();
        }

        void Count()
        {
            float now = Time.realtimeSinceStartup; if (now < since) return;
            frames++; worst = Mathf.Max(worst, Time.unscaledDeltaTime); if (now - since < 5f) return;
            Debug.Log(string.Format(CultureInfo.InvariantCulture, "CAMSTATS fps {0:0.0} worst {1:0.0} ms, draws {2}, triangles {3}, {4}x{5} on {6}", frames / (now - since), worst * 1000f, draws.LastValue, triangles.LastValue, Screen.width, Screen.height, SystemInfo.graphicsDeviceName));
            since = now; frames = 0; worst = 0f;
        }

        // ───────────────────────────── Over the picture ─────────────────────────────

        static void Fill(Rect r, Color c) { GUI.color = c; GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = Color.white; }
        static void Outline(Rect r, Color c, float thick) { Fill(new Rect(r.x, r.y, r.width, thick), c); Fill(new Rect(r.x, r.yMax - thick, r.width, thick), c); Fill(new Rect(r.x, r.y, thick, r.height), c); Fill(new Rect(r.xMax - thick, r.y, thick, r.height), c); }

        GUIStyle small, bold, big; float styled;
        void Styles(float scale)
        {
            if (small != null && styled == scale) return; styled = scale;
            small = LabSkin.Label(14f, scale, FontStyle.Normal, new Color(0.86f, 0.89f, 0.94f)); small.wordWrap = false;
            bold = LabSkin.Label(17f, scale, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            big = LabSkin.Label(22f, scale, FontStyle.Normal, new Color(1f, 0.94f, 0.8f), TextAnchor.MiddleCenter);
        }

        void Plate(string text, GUIStyle style, float cx, float y, float scale)
        {
            var size = style.CalcSize(new GUIContent(text)); var r = new Rect(cx - size.x * 0.5f - 12f * scale, y, size.x + 24f * scale, size.y + 8f * scale);
            LabSkin.DrawRounded(r, 9f * scale, new Color(0.04f, 0.04f, 0.07f, 0.78f)); GUI.Label(r, text, style);
        }

        static string F(float v, string format = "0.0") => v.ToString(format, CultureInfo.InvariantCulture);

        void OnGUI()
        {
            float scale = OverlayScale.Current; GUI.skin = LabSkin.Get(scale); Styles(scale);
            if (map == null) { Plate("Lighting the market...", bold, Screen.width * 0.5f, Screen.height * 0.45f, scale); return; }
            var d = session.Director; var live = d.Live; if (live == null) return;
            float left = PanelGUI.LeftInset, right = Screen.width - PanelGUI.ScreenWidth, wide = right - left, cx = left + wide * 0.5f, m = 10f * scale;

            // What the lens shows, in screen pixels: the picture is centred between the two panels
            Rect Box(float x0, float x1, float y0, float y1)
            {
                float hw = Screen.height * 0.5f * session.Scene.Aspect, hh = Screen.height * 0.5f, cy = Screen.height * 0.5f;
                return Rect.MinMaxRect(cx + x0 * hw, cy - y1 * hh, cx + x1 * hw, cy - y0 * hh);
            }

            if (d.Letterbox > 0f)
            {
                float bar = Mathf.Max(0f, (Screen.height - wide / Cinema.Ratio) * 0.5f) * Mathq.Ease(d.Letterbox);
                Fill(new Rect(0f, 0f, Screen.width, bar), Color.black); Fill(new Rect(0f, Screen.height - bar, Screen.width, bar), Color.black);
            }
            if (debug && live.Id == Cam.Follow && d.Layers == 1)
            {
                Outline(Box(-Follow.SoftX, Follow.SoftX, -Follow.SoftY, Follow.SoftY), new Color(1f, 0.55f, 0.25f, 0.85f), 2f);
                Outline(Box(-Follow.DeadX, Follow.DeadX, -Follow.DeadY, Follow.DeadY), new Color(0.35f, 1f, 0.55f, 0.85f), 2f);
                GUI.Label(new Rect(Box(-Follow.SoftX, 0f, 0f, Follow.SoftY).x + 6f, Box(0f, 0f, 0f, Follow.SoftY).y + 2f, 160f, 20f * scale), "soft zone", small);
                GUI.Label(new Rect(Box(-Follow.DeadX, 0f, 0f, Follow.DeadY).x + 4f, Box(0f, 0f, 0f, Follow.DeadY).y + 2f, 160f, 20f * scale), "dead zone", small);
            }
            if (debug && live.Id == Cam.Side && d.Layers == 1)
            {
                float t = Mathf.Tan(d.Side.Field * 0.5f * Mathf.Deg2Rad) * d.Side.Back;
                Outline(Box(-SideView.DeadX / (t * session.Scene.Aspect), SideView.DeadX / (t * session.Scene.Aspect), -SideView.DeadY / t - 0.3f, SideView.DeadY / t - 0.3f), new Color(0.35f, 1f, 0.55f, 0.85f), 2f);
            }
            if (live.Id == Cam.Cine)
            {
                if (debug)
                    for (int i = -1; i <= 1; i += 2)
                    {
                        Fill(new Rect(Box(i / 3f, 0f, 0f, 0f).x, Box(0f, 0f, 0f, 0.6f).y, 1f, Box(0f, 0f, -0.6f, 0.6f).height), new Color(1f, 1f, 1f, 0.22f));
                        Fill(new Rect(left, Box(0f, 0f, 0f, i / 3f).y, wide, 1f), new Color(1f, 1f, 1f, 0.22f));
                    }
                var cinema = d.Cinema;
                Plate((cinema.Speaker == 0 ? "Cook:  " : "Friend:  ") + cinema.Line, big, debug ? cx - 120f * scale : cx, Screen.height * 0.8f, scale);
            }

            // Which camera, why, and the blend going on
            Plate(live.Number <= 10 ? live.Name + "  ·  " + d.Why : live.Name, bold, cx, m, scale);
            float y = m + 34f * scale;
            for (int i = 1; i < d.Layers; i++)
            {
                var r = new Rect(cx - 110f * scale, y, 220f * scale, 17f * scale);
                LabSkin.DrawRounded(r, 6f * scale, new Color(0.04f, 0.04f, 0.07f, 0.8f));
                LabSkin.DrawRounded(new Rect(r.x, r.y, r.width * Mathf.Max(0.04f, Mathq.Ease(d.BlendAt(i))), r.height), 6f * scale, new Color(0.95f, 0.66f, 0.25f, 0.9f));
                GUI.Label(new Rect(r.x + 6f * scale, r.y - 1f, r.width, r.height + 4f), d.CameraAt(i - 1).Name + " > " + d.CameraAt(i).Name, small);
                y += 20f * scale;
            }

            if (debug)
            {
                // the map, bottom right; the graphs, bottom left, above the menu buttons
                float mw = Mathf.Min(320f * scale, wide * 0.36f), mh = mw * Map.High / Map.Wide;
                // while filming it is smaller and the graphs give their place to the words
                bool film = live.Id == Cam.Cine; if (film) { mw = 240f * scale; mh = mw * Map.High / Map.Wide; }
                var box = new Rect(right - mw - m, Screen.height - mh - m, mw, mh);
                Fill(new Rect(box.x - 2f, box.y - 2f, box.width + 4f, box.height + 4f), new Color(0.95f, 0.66f, 0.25f, 0.8f));
                GUI.DrawTexture(box, map.Picture);
                GUI.Label(new Rect(box.x + 6f, box.y + 3f, mw, 20f * scale), "every camera, from above", small);
                float gw = Mathf.Min(230f * scale, box.x - left - m * 2f), gh = 62f * scale, gy = Screen.height - 50f * scale - gh * 2f - m;
                if (gw > 100f && !film)
                {
                    Fill(new Rect(left + m - 3f, gy - 3f, gw + 6f, gh * 2f + 10f), new Color(0.03f, 0.03f, 0.06f, 0.72f));
                    LineChart.Draw(new Rect(left + m, gy, gw, gh), speedList, 0f, 8f, "0", "camera speed, m/s");
                    LineChart.Draw(new Rect(left + m, gy + gh + 4f, gw, gh), turnList, 0f, 200f, "0", "turning, deg/s");
                }
                if (live.Id == Cam.Cine) Shots(d.Cinema, left + m, y + 4f * scale, scale);
                if (live.Id == Cam.Fixed) for (int i = 0; i < 3; i++) Plate("fixed camera " + (i + 1) + ": " + F(d.Fixed.Score[i]) + (i == d.Fixed.Now ? "  on" : ""), small, left + 100f * scale, y + i * 26f * scale, scale);
            }
            Panel(scale);
            if (!mouse && !still && !captured && session.Auto && !debug) Plate("Click to look around with the mouse, WASD to walk", small, cx, Screen.height - 34f * scale, scale);
        }

        /// <summary> The candidates of the last choice, with what each one scored </summary>
        void Shots(Cinema c, float x, float y, float scale)
        {
            float w = 370f * scale, row = 19f * scale;
            LabSkin.DrawRounded(new Rect(x, y, w, row * (Cinema.Kept + 2) + 8f * scale), 8f * scale, new Color(0.04f, 0.04f, 0.07f, 0.8f));
            void Row(int i, string a, string b, string e, string f, string g, string h, string j, Color colour)
            {
                var old = small.normal.textColor; small.normal.textColor = colour; float at = y + 4f * scale + row * i;
                GUI.Label(new Rect(x + 8f * scale, at, b.Length == 0 ? w : 152f * scale, row), a, small);
                string[] cells = { b, e, f, g, h, j };
                for (int k = 0; k < cells.Length; k++) GUI.Label(new Rect(x + (162f + 34f * k) * scale, at, 40f, row), cells[k], small);
                small.normal.textColor = old;
            }
            Row(0, c.Tried + " shots tried", "seen", "3rds", "head", "look", "new", "total", new Color(0.55f, 0.8f, 1f));
            for (int i = 0; i < Cinema.Kept; i++)
            {
                var s = c.Best[i]; string name = s.Size + (s.Size == Size.Two ? "" : s.Of == 0 ? ", cook" : ", friend");
                Row(i + 1, name, F(s.Seen), F(s.Thirds), F(s.Head), F(s.Look), F(s.Fresh, "0"), F(s.Total), i == 0 ? new Color(1f, 0.82f, 0.35f) : new Color(0.75f, 0.78f, 0.85f));
            }
            var best = c.Best[0];
            Row(Cinema.Kept + 1, c.Moving ? "crossing the line, moving" : best.Fits > 1f ? "chosen: what the line asks" : "chosen: best that fits", "", "", "", "", "", "", new Color(0.6f, 0.95f, 0.65f));
        }

        static readonly string[] Names = { "1 Third", "2 Follow", "3 Group", "4 Lock", "5 Crane", "6 Fixed", "7 First", "8 Top", "9 Side" };

        void Panel(float scale)
        {
            var d = session.Director; var ideas = session.Scene.Ideas;
            PanelGUI.Begin(); PanelGUI.Title("Night market", "virtual cameras");
            PanelGUI.Header("Camera");
            int now = d.Forced.HasValue && (int)d.Forced.Value < 9 ? (int)d.Forced.Value : -1;
            for (int row = 0; row < 3; row++)
            {
                GUILayout.BeginHorizontal();
                for (int i = row * 3; i < row * 3 + 3; i++)
                {
                    GUI.color = d.Live.Id == (Cam)i ? new Color(1f, 0.8f, 0.4f) : Color.white;
                    if (GUILayout.Button(Names[i])) { if (now == i) d.Forced = null; else Force((Cam)i); }
                }
                GUI.color = Color.white; GUILayout.EndHorizontal();
            }
            if (PanelGUI.Button(d.Forced.HasValue && !session.Cinematic ? "Let the director choose (0)" : "The director chooses (0)")) { d.Forced = null; session.Cinematic = false; }
            bool film = PanelGUI.Toggle("Cinematic (C)", session.Cinematic); if (film != session.Cinematic) { session.Cinematic = film; d.Cinema.Begin(); }
            bool auto = PanelGUI.Toggle("Autopilot (P)", session.Auto); if (auto != session.Auto) { if (auto) session.Resume(); else session.Auto = false; }
            PanelGUI.Header("One idea off at a time");
            ideas.Damping = PanelGUI.Toggle("Damping", ideas.Damping);
            ideas.LookAhead = PanelGUI.Toggle("Look ahead (follow)", ideas.LookAhead);
            ideas.Whiskers = PanelGUI.Toggle("Whiskers (third person)", ideas.Whiskers);
            ideas.SlowReturn = PanelGUI.Toggle("Slow way back out", ideas.SlowReturn);
            ideas.FairBlends = PanelGUI.Toggle("Fair blends", ideas.FairBlends);
            bool simple = d.Forced == Cam.Simple, asked = PanelGUI.Toggle("Simple camera instead (V)", simple); if (asked != simple) { d.Forced = asked ? Cam.Simple : (Cam?)null; session.Cinematic = false; }
            PanelGUI.Header("Effects");
            d.Shake.Strength = PanelGUI.Slider("Shake strength", d.Shake.Strength, 0f, 2f);
            GUILayout.BeginHorizontal(); if (PanelGUI.Button("Shake (K)")) { d.Shake.Add(0.8f); sound.Hear(Cue.Drum); } if (PanelGUI.Button("Dolly zoom (Z)")) d.Dolly(); GUILayout.EndHorizontal();
            debug = PanelGUI.Toggle("Show what it thinks (B)", debug); sound.Muted = PanelGUI.Toggle("Mute", sound.Muted);
            PanelGUI.End();
        }
    }
}

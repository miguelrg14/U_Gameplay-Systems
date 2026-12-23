// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Gameplay.Shared;

namespace Gameplay.Portals
{
    /// <summary> A cupboard with four rooms inside that do not fit in it. Doors change size, turn what is down and can be put by hand </summary>
    [DemoScene("PO_Portals")]
    public class PortalsDemo : MonoBehaviour
    {
        House house; Bake bake; Eyes eyes; Body me; readonly List<Body> balls = new List<Body>(); Camera cam; bool mouse, still; float yaw, pitch, owed, walked, step, flash, blink; Quaternion frame = Quaternion.identity, tilt = Quaternion.identity; Vector3 slide; bool jump; string told = ""; float toldFor;
        readonly HashSet<int> got = new HashSet<int>(); Mesh ball, star; int crossed; Vector3 safe; static readonly Color Skin = new Color(0.85f, 0.62f, 0.36f), Joint = new Color(0.45f, 0.27f, 0.14f);

        static float Arg(string name, float otherwise) { var args = Environment.GetCommandLineArgs(); int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length && float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : otherwise; }

        void Awake()
        {
            house = new House(); bake = new Bake(house); eyes = new Eyes(house, bake); me = new Body(house, false); ball = Sphere(); star = Pointed(); cam = Camera.main; cam.cullingMask = 1; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; Begin();
            // -poHall N, -poX, -poY, -poZ (from the start of the hall), -poYaw, -poPitch, -poSize, -poDepth, -poTint, -poCut 0, -poBalls N, -poPut 1 (two doors in the workshop), -poStill: for pictures
            int hall = (int)Arg("-poHall", 0f); if (hall > 0) Visit(hall); me.At += new Vector3(Arg("-poX", 0f), Arg("-poY", 0f), Arg("-poZ", 0f)); me.Size = Arg("-poSize", 1f); if (me.Size != 1f) me.At -= me.Up * (Body.Eye * (1f - me.Size)); yaw = Arg("-poYaw", yaw); pitch = Arg("-poPitch", pitch); eyes.Depth = (int)Arg("-poDepth", 8f); eyes.Tinted = Arg("-poTint", 0f) > 0f; eyes.Cutting = Arg("-poCut", 1f) > 0f; still = Array.IndexOf(Environment.GetCommandLineArgs(), "-poStill") >= 0;
            if (Arg("-poPut", 0f) > 0f) { house.Put(0, new Vector3(398f, 1.6f, -4.6f), new Vector3(0.1f, -1f, 0.02f)); house.Put(1, new Vector3(400f, 3f, 0f), new Vector3(5.6f, 4.2f, -8f)); }
            for (int i = 0; i < (int)Arg("-poBalls", 0f); i++) { Throw(); balls[balls.Count - 1].At += new Vector3(i * 0.4f - 0.6f, 0.3f * i, 0f); }
        }

        void OnDestroy() { bake.Dispose(); eyes.Dispose(); Destroy(ball); Destroy(star); Mouse(false); }

        void Begin() { me.At = house.Start; me.Speed = Vector3.zero; me.Up = Vector3.up; me.Size = 1f; frame = tilt = Quaternion.identity; slide = Vector3.zero; yaw = 0f; pitch = 4f; safe = me.At; }

        /// <summary> In front of the door that comes from the cupboard </summary>
        void Visit(int hall) { Begin(); if (hall == 0) return; foreach (var d in house.Doors) if (d.Hall == 0 && d.Open && d.Other.Hall == hall && d.Name != "Way back") { me.At = d.Other.At + d.Other.Out * 0.9f + Vector3.up * 0.4f; yaw = Mathf.Atan2(d.Other.Out.x, d.Other.Out.z) * Mathf.Rad2Deg; safe = me.At; } }

        void Mouse(bool on) { mouse = on; Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = !on; }

        // ───────────────────────────── Every frame ─────────────────────────────

        Quaternion View => tilt * frame * Quaternion.Euler(pitch, yaw, 0f); Vector3 Eye => me.At + slide;

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f); bake.Work(9f); Hands(); if (!still) Live(dt);
            float back = Mathf.Exp(-dt * 7f); tilt = Quaternion.Slerp(Quaternion.identity, tilt, back); slide *= back; toldFor -= dt; flash = Mathf.Max(0f, flash - dt * 2f); blink = Mathf.Max(0f, blink - dt * 3f); Show();
        }

        void Hands()
        {
            if (mouse && Cursor.lockState != CursorLockMode.Locked) Mouse(false); bool click = LabInput.LeftDown && !LabInput.MouseOverPanel && LabInput.MousePosition.x > PanelGUI.LeftInset;
            if (!mouse) { if (click) Mouse(true); } else { var d = LabInput.MouseDelta * 0.11f; yaw += d.x; pitch = Mathf.Clamp(pitch - d.y, -89f, 89f); if (LabInput.LeftDown) Put(0); if (LabInput.RightDown) Put(1); }
            if (LabInput.KeyDown(Key.Space)) jump = true; if (LabInput.KeyDown(Key.F)) Throw(); if (LabInput.KeyDown(Key.R)) Begin(); if (LabInput.KeyDown(Key.Q)) house.TakeBack(); if (LabInput.KeyDown(Key.T)) eyes.Tinted = !eyes.Tinted; for (int i = 0; i < 5; i++) if (LabInput.KeyDown(Key.Digit1 + i)) Visit(i);
        }

        void Put(int which) { if (house.Put(which, Eye, View * Vector3.forward)) flash = 1f; else blink = 1f; }

        void Throw()
        {
            var dir = View * Vector3.forward; var b = new Body(house, true) { Size = me.Size, Up = me.Up, Color = Color.HSVToRGB(UnityEngine.Random.value, 0.65f, 0.95f) }; b.At = Eye + dir * (0.05f * me.Size); b.Speed = me.Speed + dir * (8f * me.Size); balls.Add(b); if (balls.Count > 14) balls.RemoveAt(0);
        }

        void Live(float dt)
        {
            var f = Vector3.ProjectOnPlane(View * Vector3.forward, me.Up); if (f.sqrMagnitude < 0.01f) f = Vector3.ProjectOnPlane(View * Vector3.up * -Mathf.Sign(pitch) * -1f, me.Up); f.Normalize(); var r = Vector3.Cross(me.Up, f); float x = (LabInput.KeyHeld(Key.D) || LabInput.KeyHeld(Key.RightArrow) ? 1f : 0f) - (LabInput.KeyHeld(Key.A) || LabInput.KeyHeld(Key.LeftArrow) ? 1f : 0f), z = (LabInput.KeyHeld(Key.W) || LabInput.KeyHeld(Key.UpArrow) ? 1f : 0f) - (LabInput.KeyHeld(Key.S) || LabInput.KeyHeld(Key.DownArrow) ? 1f : 0f); float run = LabInput.Shift ? 1.5f : 1f;
            owed = Mathf.Min(owed + dt, 0.1f);
            while (owed >= Body.Dt)
            {
                owed -= Body.Dt; var want = Vector3.ClampMagnitude(f * z + r * x, 1f) * run; var old = me.At; var view = View; var d = me.Step(want, jump); jump = false;
                if (d != null) { Turned(d, view); var q = d.Rotation; f = q * f; r = q * r; f = Vector3.ProjectOnPlane(f, me.Up).normalized; r = Vector3.Cross(me.Up, f); crossed++; }
                for (int i = 0; i < balls.Count; i++) { balls[i].Step(Vector3.zero, false); if ((balls[i].At - me.At).sqrMagnitude < 9f && balls[i].Speed.magnitude < 7f * balls[i].Size) Body.Bump(balls[i], me); for (int j = i + 1; j < balls.Count; j++) if ((balls[i].At - balls[j].At).sqrMagnitude < 1f) Body.Bump(balls[i], balls[j]); }
                var flat = Vector3.ProjectOnPlane(me.Speed, me.Up).magnitude / me.Size; if (me.Grounded) { walked += flat * Body.Dt; step = Mathf.MoveTowards(step, Mathf.Clamp01(flat / 3f), Body.Dt * 6f); } else step = Mathf.MoveTowards(step, 0f, Body.Dt * 3f);
            }
            int hall = house.HallOf(me.At); if (hall < 0) { me.At = safe; me.Speed = Vector3.zero; } else if (me.Grounded) safe = me.At; balls.RemoveAll(b => house.HallOf(b.At) < 0);
            for (int i = 0; i < house.Stars.Count; i++) { var s = house.Stars[i]; if (got.Contains(i) || hall != s.Hall) continue; bool near = false; foreach (float h in new[] { 0f, 0.5f, 1f, 1.4f }) near |= (me.At - me.Up * (h * me.Size) - s.At).magnitude < 0.55f * me.Size + s.Size; if (near) { got.Add(i); flash = 1f; Tell(got.Count == house.Stars.Count ? "All four. The cupboard has no more secrets." : $"{got.Count} of {house.Stars.Count} stars"); } }
        }

        void Tell(string text) { told = text; toldFor = 4f; }

        /// <summary> What is seen must not jump: the turn and the push that the body needs to stand up again are taken away little by little </summary>
        void Turned(Door d, Quaternion before)
        {
            var now = d.Rotation * before; var up = frame * Vector3.up; frame = d.Turns ? Quaternion.FromToRotation(d.Rotation * up, me.Up) * d.Rotation * frame : frame; slide = d.Rotation * slide * d.Scale;
            var f = Quaternion.Inverse(frame) * (now * Vector3.forward); if (new Vector2(f.x, f.z).magnitude < 0.05f) f = Quaternion.Inverse(frame) * (now * (f.y > 0f ? Vector3.down : Vector3.up)) * 0.05f + f; yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg; pitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(f.normalized.y, -1f, 1f)) * Mathf.Rad2Deg, -89f, 89f); tilt = now * Quaternion.Inverse(frame * Quaternion.Euler(pitch, yaw, 0f));
        }

        // ───────────────────────────── Drawing ─────────────────────────────

        Door Halfway(Vector3 at, float r) { foreach (var d in house.Doors) { if (!d.Open) continue; var q = d.Local(at); if (Mathf.Abs(q.z) < r && d.Within(q.x, q.y)) return d; } return null; }

        void Show()
        {
            eyes.Begin(); float time = Time.time;
            foreach (var b in balls) { int h = house.HallOf(b.At); eyes.Add(h, ball, Matrix4x4.TRS(b.At, b.Rot, Vector3.one * b.Radius), b.Color.linear, 0f, Halfway(b.At, b.Radius), false); eyes.Shade(h, b.At, b.Radius); }
            for (int i = 0; i < house.Stars.Count; i++) { var s = house.Stars[i]; if (!got.Contains(i)) eyes.Add(s.Hall, star, Matrix4x4.TRS(s.At + Vector3.up * (Mathf.Sin(time * 2f + i) * 0.12f * s.Size), Quaternion.Euler(0f, time * 70f, 0f), Vector3.one * s.Size), new Color(1f, 0.62f, 0.08f), 0.35f, null, false); }
            Doll(); var eye = Eye; float size = me.Size; float w = Screen.width, tall = Screen.height; var lens = Matrix4x4.Perspective(72f, w / tall, 0.02f * size, 6000f * Mathf.Max(size, 0.1f)); lens.m02 += -(PanelGUI.LeftInset - PanelGUI.ScreenWidth) / w; float bob = Mathf.Sin(walked * 4.4f) * 0.025f * step * size;
            eyes.Look(cam, eye + me.Up * bob, View, size, house.HallOf(me.At), lens);
        }

        /// <summary> An artist's wooden mannequin: only seen through doors </summary>
        void Doll()
        {
            int hall = house.HallOf(me.At); float s = me.Size; var up = me.Up; var foot = me.At - up * (Body.Eye * s); var f = Vector3.ProjectOnPlane(View * Vector3.forward, up); f = f.sqrMagnitude < 1e-3f ? frame * Vector3.forward : f.normalized; var r = Vector3.Cross(up, f); float a = walked * 2.2f, k = step * 0.42f, air = me.Grounded ? 0f : 0.25f;
            Vector3 P(float x, float y, float z) => foot + (r * x + up * y + f * z) * s; Door way(Vector3 at) => Halfway(at, 0.3f * s);
            void Part(Vector3 p, Vector3 q, float w, float d, Color c) { var m = (p + q) * 0.5f; var y = q - p; eyes.Add(hall, ball, Matrix4x4.TRS(m, Quaternion.LookRotation(Vector3.ProjectOnPlane(f, y).normalized, y), new Vector3(w * s, y.magnitude * 0.5f, d * s)), c.linear, 0f, way(m), true); }
            Part(P(0f, 1.4f, 0.02f), P(0f, 1.74f, 0.02f), 0.105f, 0.125f, Skin); Part(P(0f, 1.28f, 0f), P(0f, 1.46f, 0f), 0.05f, 0.05f, Joint); Part(P(0f, 0.98f, 0f), P(0f, 1.42f, 0f), 0.19f, 0.12f, Skin); Part(P(0f, 0.86f, 0f), P(0f, 1.06f, 0f), 0.12f, 0.1f, Joint); Part(P(0f, 0.76f, 0f), P(0f, 0.98f, 0f), 0.165f, 0.12f, Skin);
            for (int e = -1; e <= 1; e += 2)
            {
                float w = Mathf.Sin(a * 2f) * e * k + air * e, bend = Mathf.Max(0f, Mathf.Cos(a * 2f) * e) * k * 1.3f + air; var hip = P(e * 0.095f, 0.83f, 0f); var knee = hip + (-up * Mathf.Cos(w) + f * Mathf.Sin(w)) * (0.4f * s); var heel = knee + (-up * Mathf.Cos(w - bend) + f * Mathf.Sin(w - bend)) * (0.4f * s); Part(hip, knee, 0.075f, 0.08f, Skin); Part(knee, heel, 0.055f, 0.06f, Skin); Part(knee - f * (0.05f * s), knee + f * (0.05f * s), 0.05f, 0.05f, Joint); Part(heel - f * (0.07f * s), heel + f * (0.16f * s), 0.045f, 0.05f, Joint);
                float g = -Mathf.Sin(a * 2f) * e * k * 0.8f; var shoulder = P(e * 0.22f, 1.35f, 0f); var elbow = shoulder + (-up * Mathf.Cos(g) + f * Mathf.Sin(g) + r * (e * 0.16f)) * (0.29f * s); var hand = elbow + (-up * Mathf.Cos(g + 0.35f) + f * Mathf.Sin(g + 0.35f)) * (0.27f * s); Part(shoulder, elbow, 0.05f, 0.055f, Skin); Part(elbow, hand, 0.042f, 0.045f, Skin); Part(shoulder - r * (0.05f * s), shoulder + r * (0.05f * s), 0.06f, 0.06f, Joint); Part(hand - up * (0.1f * s), hand + up * (0.02f * s), 0.035f, 0.05f, Joint);
            }
            eyes.Shade(hall, P(0f, 0.25f, 0f), 0.24f * s); eyes.Shade(hall, P(0f, 1f, 0f), 0.24f * s);
        }

        static Mesh Sphere() { var m = new Mesh { hideFlags = HideFlags.HideAndDontSave }; var v = new List<Vector3>(); var t = new List<int>(); const int a = 20, b = 14; for (int j = 0; j <= b; j++) for (int i = 0; i <= a; i++) { float p = i * Mathf.PI * 2f / a, q = j * Mathf.PI / b; v.Add(new Vector3(Mathf.Sin(q) * Mathf.Cos(p), Mathf.Cos(q), Mathf.Sin(q) * Mathf.Sin(p))); if (i < a && j < b) { int k = j * (a + 1) + i; t.AddRange(new[] { k, k + 1, k + a + 1, k + 1, k + a + 2, k + a + 1 }); } } m.SetVertices(v); m.SetNormals(v); m.SetTriangles(t, 0); return m; }
        static Mesh Pointed() { var m = new Mesh { hideFlags = HideFlags.HideAndDontSave }; var v = new List<Vector3>(); var t = new List<int>(); for (int s = -1; s <= 1; s += 2) for (int i = 0; i < 10; i++) { Vector3 P(int k) { float a = k * Mathf.PI / 5f + Mathf.PI / 2f, r = k % 2 == 0 ? 1f : 0.46f; return new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f); } int n = v.Count; v.Add(new Vector3(0f, 0f, 0.3f * s)); v.Add(P(i)); v.Add(P(i + 1)); t.AddRange(s > 0 ? new[] { n, n + 1, n + 2 } : new[] { n, n + 2, n + 1 }); } m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); return m; }

        // ───────────────────────────── Panel ─────────────────────────────

        void OnGUI()
        {
            float scale = OverlayScale.Current; GUI.skin = LabSkin.Get(scale); float cx = (Screen.width + PanelGUI.LeftInset - PanelGUI.ScreenWidth) * 0.5f, cy = Screen.height * 0.5f;
            if (Event.current.type == EventType.Repaint) { float r = (3f + flash * 6f) * scale; LabSkin.DrawRounded(new Rect(cx - r, cy - r, r * 2f, r * 2f), r, Color.Lerp(new Color(1f, 1f, 1f, 0.75f), new Color(1f, 0.25f, 0.2f, 0.9f), blink)); }
            if (!mouse && !still) Line("Click to look around with the mouse", cx, Screen.height * 0.8f, scale, 1f); if (toldFor > 0f) Line(told, cx, Screen.height * 0.24f, scale, Mathf.Clamp01(toldFor)); int hall = house.HallOf(me.At);
            PanelGUI.Begin(); PanelGUI.Title("The cupboard", hall < 0 ? "" : house.Halls[hall].Name); PanelGUI.Muted("Four rooms inside a cupboard of two metres. Everything that goes through a door keeps its speed, and takes the size of the other side.");
            PanelGUI.Header("Stars"); for (int i = 0; i < house.Stars.Count; i++) PanelGUI.Value(house.Halls[house.Stars[i].Hall].Name, got.Contains(i) ? "found" : "–", got.Contains(i) ? new Color(1f, 0.75f, 0.3f) : (Color?)null); if (hall >= 0) for (int i = 0; i < house.Stars.Count; i++) if (house.Stars[i].Hall == hall && !got.Contains(i)) PanelGUI.Muted(house.Stars[i].Hint);
            PanelGUI.Header("Go to"); string[] names = { "Hall (1)", "Nave (2)", "Lane (3)" }, more = { "Cube (4)", "Shop (5)" }; int a = PanelGUI.Toolbar(hall >= 0 && hall < 3 ? hall : -1, names), b = PanelGUI.Toolbar(hall >= 3 ? hall - 3 : -1, more); if (a >= 0 && a != hall) Visit(a); else if (b >= 0 && b + 3 != hall) Visit(b + 3);
            PanelGUI.Header("You"); PanelGUI.Value("Tall", me.Size >= 0.6f ? $"{me.Size * 1.75f:0.00} m" : $"{me.Size * 175f:0.0} cm"); PanelGUI.Value("Speed", $"{me.Speed.magnitude / me.Size:0.0} m/s"); PanelGUI.Value("Doors crossed", crossed.ToString()); if (PanelGUI.Button("Throw a ball (F)")) Throw(); if (PanelGUI.Button("Back to the start (R)")) Begin(); if (house.Hand[0] != null || house.Hand[1] != null) if (PanelGUI.Button("Take my doors away (Q)")) house.TakeBack();
            PanelGUI.Header("How it is drawn"); eyes.Depth = PanelGUI.IntSlider("Doors inside doors", eyes.Depth, 0, Eyes.Deepest); eyes.Tinted = PanelGUI.Toggle("A colour for each level (T)", eyes.Tinted); eyes.Cutting = PanelGUI.Toggle("Cut what is behind the other door", eyes.Cutting); PanelGUI.Value("Views in this picture", eyes.Views.ToString()); PanelGUI.Value("Meshes drawn", eyes.Draws.ToString()); if (!bake.Done) PanelGUI.Muted("The light is still being worked out…"); PanelGUI.End();
        }

        static void Line(string text, float x, float y, float scale, float alpha) { var style = LabSkin.Label(17f, scale, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter); var size = style.CalcSize(new GUIContent(text)); var r = new Rect(x - size.x * 0.5f - 14f * scale, y - 16f * scale, size.x + 28f * scale, 32f * scale); GUI.color = new Color(1f, 1f, 1f, alpha); LabSkin.DrawRounded(r, 10f * scale, new Color(0.05f, 0.06f, 0.09f, 0.75f * alpha)); GUI.Label(r, text, style); GUI.color = Color.white; }
    }
}

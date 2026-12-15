// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using Gameplay.Shared;

namespace Gameplay.Bezier
{
    /// <summary> An editable 3D Bézier track: even spacing by arc length, a road laid on rotation-minimising frames, and carts </summary>
    [DemoScene("BZ_BezierPaths")]
    public class BezierPathsDemo : MonoBehaviour
    {
        enum FrameKind { RotationMinimising, Frenet }

        BezierPath path;
        ArcLength arc;
        Camera cam;
        OrbitCamera orbit;
        ShapeBatch shapes;

        // Settings
        float spacing = 1.5f, roadWidth = 2.4f, speed = 8f;
        int cartCount = 4;
        bool showEven = true, showNaive = true, showComb = false, showRoad = true, showNaiveCart = true, showHandles = true;
        FrameKind frameKind = FrameKind.RotationMinimising;

        // Cached geometry, rebuilt when the path or the settings change
        int builtVersion = -1;
        float builtSpacing, builtWidth;
        FrameKind builtFrames;
        readonly List<float> evenParameters = new List<float>();
        readonly List<Frame> frames = new List<Frame>();
        float loopTwist, evenSpread, naiveSpread;
        Mesh road;
        Material roadMaterial;

        // Carts
        float travelled, naiveT;
        readonly List<Transform> carts = new List<Transform>();
        Transform naiveCart;
        float naiveSpeedMin, naiveSpeedMax;

        // Picking
        int dragAnchor = -1;
        int dragHandle; // 0 anchor, −1 in handle, +1 out handle
        float dragHeight;
        int hoverAnchor = -1, hoverHandle;

        void Awake()
        {
            cam = Camera.main;
            if (cam != null)
            {
                if (!cam.TryGetComponent(out orbit)) orbit = cam.gameObject.AddComponent<OrbitCamera>();
                orbit.Target = new Vector3(-1f, 1.5f, 1.5f);
                orbit.Distance = 46f;
                orbit.Pitch = 48f;
                orbit.Yaw = 15f;
                orbit.MaxDistance = 120f;
                cam.backgroundColor = new Color32(24, 28, 36, 255);
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.orthographic = false;
                cam.fieldOfView = 50f;
                cam.farClipPlane = 400f;
            }
            shapes = new ShapeBatch();
            LevelKit.Block(new GameObject("Ground").transform, "Ground", new Vector3(0f, -0.5f, 0f), new Vector3(70f, 1f, 70f), new Color(0.42f, 0.45f, 0.5f));

            // A closed track that climbs and dips, with one tight bend and one long straight
            path = new BezierPath(new[]
            {
                new Vector3(-14f, 0.5f, -8f), new Vector3(0f, 0.5f, -11f), new Vector3(14f, 2f, -8f), new Vector3(16f, 5f, 2f),
                new Vector3(8f, 3f, 6f), new Vector3(4f, 1.5f, 12f), new Vector3(-6f, 4f, 11f), new Vector3(-16f, 2f, 4f),
            }, closed: true);
            arc = new ArcLength(path);
            road = new Mesh { name = "Road" };
            road.MarkDynamic();
            roadMaterial = LevelKit.Material(new Color(0.3f, 0.32f, 0.36f));

            for (int i = 0; i < 8; i++)
            {
                var cart = LevelKit.Visual(null, PrimitiveType.Cube, Color.HSVToRGB(0.08f + 0.1f * i, 0.65f, 0.95f)).transform;
                cart.localScale = new Vector3(1.1f, 0.6f, 1.8f);
                carts.Add(cart);
            }
            naiveCart = LevelKit.Visual(null, PrimitiveType.Cube, new Color(0.9f, 0.25f, 0.3f)).transform;
            naiveCart.localScale = new Vector3(1.1f, 0.6f, 1.8f);

            var args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-bzFrenet") >= 0) frameKind = FrameKind.Frenet;
            if (Array.IndexOf(args, "-bzComb") >= 0) showComb = true;
        }

        void OnDestroy()
        {
            shapes?.Dispose();
            if (road != null) Destroy(road);
        }

        // ------------------------------------------------------------------ geometry

        void Rebuild()
        {
            builtVersion = path.Version;
            builtSpacing = spacing;
            builtWidth = roadWidth;
            builtFrames = frameKind;

            arc.EvenlySpaced(spacing, evenParameters);
            loopTwist = PathFrames.RotationMinimising(path, evenParameters, Vector3.up, frames);
            if (frameKind == FrameKind.Frenet)
                for (int i = 0; i < frames.Count; i++)
                {
                    var f = PathFrames.Frenet(path, evenParameters[i]);
                    // On a straight bit Frenet has no normal: keep the last one, as a naive implementation would
                    if (f.Normal == Vector3.zero) f = i > 0 ? frames[i - 1] : frames[i];
                    else
                    {
                        // Lay the road on the binormal (the plane of the bend), which is what Frenet gives
                        (f.Normal, f.Binormal) = (f.Binormal, -f.Normal);
                    }
                    f.Position = path.Point(evenParameters[i]);
                    frames[i] = f;
                }

            // Spacing quality: largest over smallest gap along the curve, even against equal-parameter steps
            evenSpread = Spread(evenParameters);
            var naive = new List<float>();
            for (int i = 0; i < evenParameters.Count; i++) naive.Add(path.SegmentCount * i / (float)evenParameters.Count);
            naiveSpread = Spread(naive);

            BuildRoad();

            // The naive cart: t advances at a constant rate; its real speed is |B′(t)| times that rate
            naiveSpeedMin = float.MaxValue;
            naiveSpeedMax = 0f;
            float rate = speed * path.SegmentCount / Mathf.Max(arc.Length, 1e-3f);
            for (int i = 0; i < 400; i++)
            {
                float s = path.Derivative(path.SegmentCount * i / 400f).magnitude * rate;
                naiveSpeedMin = Mathf.Min(naiveSpeedMin, s);
                naiveSpeedMax = Mathf.Max(naiveSpeedMax, s);
            }
        }

        float Spread(List<float> parameters)
        {
            float min = float.MaxValue, max = 0f;
            for (int i = 1; i < parameters.Count; i++)
            {
                float gap = arc.DistanceAt(parameters[i]) - arc.DistanceAt(parameters[i - 1]);
                min = Mathf.Min(min, gap);
                max = Mathf.Max(max, gap);
            }
            return min > 1e-6f ? max / min : float.PositiveInfinity;
        }

        readonly List<Vector3> vertices = new List<Vector3>(), normals = new List<Vector3>();
        readonly List<int> triangles = new List<int>();

        void BuildRoad()
        {
            vertices.Clear();
            normals.Clear();
            triangles.Clear();
            int n = frames.Count, rows = path.Closed ? n + 1 : n;
            for (int i = 0; i < rows; i++)
            {
                var f = frames[i % n];
                Vector3 side = f.Binormal * (roadWidth / 2f), lift = f.Normal * 0.08f;
                vertices.Add(f.Position + lift - side);
                vertices.Add(f.Position + lift + side);
                normals.Add(f.Normal);
                normals.Add(f.Normal);
                if (i == 0) continue;
                int a = (i - 1) * 2;
                triangles.Add(a); triangles.Add(a + 2); triangles.Add(a + 1);
                triangles.Add(a + 1); triangles.Add(a + 2); triangles.Add(a + 3);
                // Same strip seen from below, so a road twisted upside down still shows
                triangles.Add(a); triangles.Add(a + 1); triangles.Add(a + 2);
                triangles.Add(a + 1); triangles.Add(a + 3); triangles.Add(a + 2);
            }
            road.Clear();
            road.SetVertices(vertices);
            road.SetNormals(normals);
            road.SetTriangles(triangles, 0);
            road.RecalculateBounds();
        }

        // ------------------------------------------------------------------ editing

        bool Project(Vector3 world, out Vector2 screen)
        {
            Vector3 s = cam.WorldToScreenPoint(world);
            screen = s;
            return s.z > 0f;
        }

        void Pick()
        {
            hoverAnchor = -1;
            float best = 16f * PanelGUI.Scale;
            Vector2 mouse = LabInput.MousePosition;
            for (int i = 0; i < path.Anchors.Count; i++)
            {
                var a = path.Anchors[i];
                Try(a.Position, i, 0);
                if (showHandles && path.Mode != HandleMode.Auto)
                {
                    if (a.In != Vector3.zero) Try(a.Position + a.In, i, -1);
                    if (a.Out != Vector3.zero) Try(a.Position + a.Out, i, 1);
                }
            }

            void Try(Vector3 world, int anchor, int handle)
            {
                if (!Project(world, out var screen)) return;
                float d = Vector2.Distance(screen, mouse);
                if (d < best)
                {
                    best = d;
                    hoverAnchor = anchor;
                    hoverHandle = handle;
                }
            }
        }

        /// <summary> Mouse ray against a horizontal plane at <paramref name="height"/> </summary>
        bool MouseOnPlane(float height, out Vector3 point)
        {
            var ray = cam.ScreenPointToRay(LabInput.MousePosition);
            var plane = new Plane(Vector3.up, new Vector3(0f, height, 0f));
            point = default;
            if (!plane.Raycast(ray, out float enter)) return false;
            point = ray.GetPoint(enter);
            return true;
        }

        Vector3 PointOf(int anchor, int handle)
        {
            var a = path.Anchors[anchor];
            return a.Position + (handle < 0 ? a.In : handle > 0 ? a.Out : Vector3.zero);
        }

        void Edit()
        {
            if (cam == null) return;
            bool overPanel = LabInput.MouseOverPanel;
            if (dragAnchor < 0) Pick();

            if (LabInput.LeftDown && !overPanel)
            {
                bool ctrl = LabInput.KeyHeld(Key.LeftCtrl) || LabInput.KeyHeld(Key.RightCtrl);
                if (hoverAnchor >= 0 && ctrl && hoverHandle == 0) path.RemoveAnchor(hoverAnchor);
                else if (hoverAnchor >= 0)
                {
                    dragAnchor = hoverAnchor;
                    dragHandle = hoverHandle;
                    dragHeight = PointOf(dragAnchor, dragHandle).y;
                }
                else if (LabInput.Shift && MouseOnPlane(1f, out var p)) path.AddAnchor(p);
            }
            if (LabInput.LeftUp) dragAnchor = -1;

            if (dragAnchor >= 0 && LabInput.LeftHeld)
            {
                Vector3 target;
                if (LabInput.Shift)
                {
                    // Shift: drag up and down instead of across
                    Vector3 current = PointOf(dragAnchor, dragHandle);
                    float metresPerPixel = 2f * orbit.Distance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / Screen.height;
                    target = current + Vector3.up * (LabInput.MouseDelta.y * metresPerPixel);
                    target.y = Mathf.Clamp(target.y, 0.2f, 15f);
                    dragHeight = target.y;
                }
                else if (!MouseOnPlane(dragHeight, out target)) return;

                if (dragHandle == 0) path.MoveAnchor(dragAnchor, target);
                else path.MoveHandle(dragAnchor, dragHandle > 0, target - path.Anchors[dragAnchor].Position);
            }
        }

        // ------------------------------------------------------------------ frame

        void Update()
        {
            Edit();
            if (path.Version != builtVersion || spacing != builtSpacing || roadWidth != builtWidth || frameKind != builtFrames) Rebuild();

            float length = arc.Length;
            travelled = Mathf.Repeat(travelled + speed * Time.deltaTime, length);
            naiveT = Mathf.Repeat(naiveT + speed * path.SegmentCount / length * Time.deltaTime, path.SegmentCount);

            for (int i = 0; i < carts.Count; i++)
            {
                bool active = i < cartCount;
                carts[i].gameObject.SetActive(active);
                if (!active) continue;
                float t = arc.ParameterAt(travelled + i * length / cartCount);
                PlaceCart(carts[i], t);
            }
            naiveCart.gameObject.SetActive(showNaiveCart);
            if (showNaiveCart) PlaceCart(naiveCart, naiveT, 0.65f);
        }

        void PlaceCart(Transform cart, float t, float extraLift = 0f)
        {
            // The frame at the nearest road sample, so carts bank with the road whichever frames it uses
            float distance = arc.DistanceAt(t);
            int index = frames.Count == 0 ? 0 : Mathf.RoundToInt(distance / arc.Length * frames.Count) % frames.Count;
            Vector3 tangent = path.Derivative(t).normalized;
            Vector3 normal = frames.Count > 0 ? Vector3.ProjectOnPlane(frames[index].Normal, tangent).normalized : Vector3.up;
            if (normal == Vector3.zero) normal = Vector3.up;
            cart.SetPositionAndRotation(path.Point(t) + normal * (0.4f + extraLift), Quaternion.LookRotation(tangent, normal));
        }

        void LateUpdate()
        {
            if (showRoad && road != null)
                Graphics.RenderMesh(new RenderParams(roadMaterial) { shadowCastingMode = ShadowCastingMode.Off }, road, 0, Matrix4x4.identity);

            shapes.Clear();
            // The curve itself
            var line = new List<Vector3>(path.SegmentCount * 24 + 1);
            for (int i = 0; i <= path.SegmentCount * 24; i++) line.Add(path.Point(i / 24f) + Vector3.up * 0.15f);
            shapes.Polyline(line, new Color(1f, 1f, 1f, 0.85f));

            if (showEven)
                foreach (var f in frames)
                    Tick(f.Position + f.Normal * 0.2f, f.Binormal, 0.9f, new Color(0.35f, 0.9f, 0.6f));
            if (showNaive)
                for (int i = 0; i < evenParameters.Count; i++)
                {
                    float t = path.SegmentCount * i / (float)evenParameters.Count;
                    Vector3 p = path.Point(t), up = Vector3.up;
                    shapes.Line(p + up * 0.2f, p + up * 1.1f, new Color(1f, 0.4f, 0.4f, 0.9f));
                }
            if (showComb)
            {
                // Curvature comb: a tooth toward the centre of each bend, as long as the curvature
                var comb = new List<Vector3>();
                for (int i = 0; i <= path.SegmentCount * 40; i++)
                {
                    float t = i / 40f;
                    var f = PathFrames.Frenet(path, Mathf.Min(t, path.SegmentCount - 1e-4f));
                    Vector3 tip = f.Position - f.Normal * (path.Curvature(Mathf.Min(t, path.SegmentCount - 1e-4f)) * 15f);
                    shapes.Line(f.Position, tip, new Color(0.5f, 0.75f, 1f, 0.5f));
                    comb.Add(tip);
                }
                shapes.Polyline(comb, new Color(0.5f, 0.75f, 1f, 0.9f));
            }

            // Anchors and handles
            for (int i = 0; i < path.Anchors.Count; i++)
            {
                var a = path.Anchors[i];
                bool hot = i == hoverAnchor || i == dragAnchor;
                Marker(a.Position, 1f, hot && (dragAnchor >= 0 ? dragHandle == 0 : hoverHandle == 0) ? Color.yellow : Color.white);
                shapes.Line(a.Position, new Vector3(a.Position.x, 0f, a.Position.z), new Color(1f, 1f, 1f, 0.25f));
                if (showHandles && path.Mode != HandleMode.Auto)
                {
                    var handle = new Color(0.4f, 0.8f, 1f);
                    if (a.In != Vector3.zero)
                    {
                        shapes.Line(a.Position, a.Position + a.In, handle);
                        Marker(a.Position + a.In, 0.6f, hot && hoverHandle < 0 ? Color.yellow : handle);
                    }
                    if (a.Out != Vector3.zero)
                    {
                        shapes.Line(a.Position, a.Position + a.Out, handle);
                        Marker(a.Position + a.Out, 0.6f, hot && hoverHandle > 0 ? Color.yellow : handle);
                    }
                }
            }
            shapes.Render();
        }

        void Tick(Vector3 at, Vector3 across, float size, Color color) => shapes.Line(at - across * size / 2f, at + across * size / 2f, color);

        /// <summary> A small 3D cross that reads from any angle </summary>
        void Marker(Vector3 at, float size, Color color)
        {
            float h = size / 2f;
            shapes.Line(at - Vector3.right * h, at + Vector3.right * h, color);
            shapes.Line(at - Vector3.up * h, at + Vector3.up * h, color);
            shapes.Line(at - Vector3.forward * h, at + Vector3.forward * h, color);
            var ring = new List<Vector3>(17);
            Vector3 right = cam != null ? cam.transform.right : Vector3.right, up = cam != null ? cam.transform.up : Vector3.up;
            for (int s = 0; s <= 16; s++)
            {
                float angle = s / 16f * Mathf.PI * 2f;
                ring.Add(at + (right * Mathf.Cos(angle) + up * Mathf.Sin(angle)) * h);
            }
            shapes.Polyline(ring, color);
        }

        // ------------------------------------------------------------------ UI

        void OnGUI()
        {
            PanelGUI.Begin();
            PanelGUI.Title("Bézier Paths", "Arc length, even spacing and frames that do not twist");

            PanelGUI.Header("Path");
            var mode = PanelGUI.Toolbar(path.Mode, new[] { "Free", "Aligned", "Auto" });
            if (mode != path.Mode) path.SetMode(mode);
            bool closed = PanelGUI.Toggle("Closed loop", path.Closed);
            if (closed != path.Closed) path.SetClosed(closed);
            if (path.Mode == HandleMode.Auto)
            {
                float tension = PanelGUI.Slider("Auto handle length", path.AutoTension, 0.1f, 0.6f);
                if (!Mathf.Approximately(tension, path.AutoTension))
                {
                    path.AutoTension = tension;
                    path.SetMode(HandleMode.Auto);
                }
            }
            else showHandles = PanelGUI.Toggle("Show handles", showHandles);
            PanelGUI.Value("Anchors · segments", $"{path.Anchors.Count} · {path.SegmentCount}");
            PanelGUI.Value("Length", $"{arc.Length:0.00} m");

            PanelGUI.Header("Spacing");
            spacing = PanelGUI.Slider("Spacing", spacing, 0.4f, 4f, "0.00 m");
            showEven = PanelGUI.Toggle("Even by arc length (green)", showEven);
            showNaive = PanelGUI.Toggle("Even in t (red)", showNaive);
            PanelGUI.Value("Largest / smallest gap, arc", $"{evenSpread:0.000}");
            PanelGUI.Value("Largest / smallest gap, t", $"{naiveSpread:0.00}", new Color(1f, 0.55f, 0.5f));

            PanelGUI.Header("Road");
            showRoad = PanelGUI.Toggle("Road", showRoad);
            frameKind = PanelGUI.Toolbar(frameKind, new[] { "Rotation-minimising", "Frenet" });
            roadWidth = PanelGUI.Slider("Width", roadWidth, 0.5f, 5f, "0.0 m");
            if (path.Closed) PanelGUI.Value("Loop twist spread out", $"{loopTwist:0.0}°");
            showComb = PanelGUI.Toggle("Curvature comb", showComb);

            PanelGUI.Header("Carts");
            cartCount = PanelGUI.IntSlider("Carts", cartCount, 0, 8);
            speed = PanelGUI.Slider("Speed", speed, 0f, 25f, "0.0 m/s");
            showNaiveCart = PanelGUI.Toggle("Red cart: t at a constant rate", showNaiveCart);
            if (showNaiveCart) PanelGUI.Value("Red cart speed", $"{naiveSpeedMin:0.0} – {naiveSpeedMax:0.0} m/s", new Color(1f, 0.55f, 0.5f));
            PanelGUI.End();
        }
    }
}

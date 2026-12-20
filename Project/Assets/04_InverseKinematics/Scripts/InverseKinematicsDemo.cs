// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using Gameplay.Shared;

namespace Gameplay.InverseKinematics
{
    /// <summary> FABRIK and CCD reaching for the same target side by side, and a four-legged walker placing its feet </summary>
    [DemoScene("IK_InverseKinematics")]
    public class InverseKinematicsDemo : MonoBehaviour
    {
        static readonly Vector2 FabrikBase = new Vector2(-8f, 1.5f), CcdBase = new Vector2(4f, 1.5f);
        const float Separation = 12f; // the CCD arm sees the same target shifted by this

        Chain fabrik, ccd;
        int bones = 6;
        float limit = 180f, tolerance = 0.01f;
        int maxIterations = 20;
        bool followMouse, warmStart = true;
        Vector2 target = new Vector2(-6f, 5f);
        SolveResult fabrikResult, ccdResult;
        double fabrikMicros, ccdMicros;
        readonly ChartSeries fabrikIterations = new ChartSeries(new Color32(96, 190, 235, 255), 300);
        readonly ChartSeries ccdIterations = new ChartSeries(new Color32(240, 150, 90, 255), 300);
        float clock;

        Walker walker;
        float walkerSpeed = 2.2f;

        ShapeBatch shapes;
        Camera2D camera2D;
        Camera cam;

        void Awake()
        {
            shapes = new ShapeBatch();
            cam = Camera.main;
            if (cam != null)
            {
                if (!cam.TryGetComponent(out camera2D)) camera2D = cam.gameObject.AddComponent<Camera2D>();
                camera2D.View = new Rect(-15f, -11f, 30f, 23f);
                cam.backgroundColor = new Color32(18, 20, 27, 255);
            }
            BuildChains();
            walker = new Walker(Terrain, -14f);
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-ikLimits") >= 0) limit = 40f;
        }

        void OnDestroy() => shapes?.Dispose();

        void BuildChains()
        {
            var lengths = new List<float>();
            for (int i = 0; i < bones; i++) lengths.Add(5.6f / bones * (1.15f - 0.3f * i / Mathf.Max(1, bones - 1)));
            fabrik = new Chain(FabrikBase, lengths, Vector2.up);
            ccd = new Chain(CcdBase, lengths, Vector2.up);
        }

        /// <summary> Rolling ground for the walker, with a steeper hill now and then </summary>
        static float Terrain(float x) =>
            -8.2f + 0.7f * Mathf.Sin(x * 0.45f) + 0.35f * Mathf.Sin(x * 1.3f + 1f) + 1.1f * Mathf.Exp(-Mathf.Pow((Mathf.Repeat(x + 6f, 26f) - 13f) / 2.2f, 2f));

        void Update()
        {
            clock += Time.deltaTime;
            followMouse = LabInput.LeftHeld && !LabInput.MouseOverPanel;
            if (followMouse && cam != null)
            {
                Vector2 m = cam.ScreenToWorldPoint(LabInput.MousePosition);
                // The mouse can drive either arm: measured against the arm on its side
                target = m.x > -2f ? m - Vector2.right * Separation : m;
            }
            else if (!followMouse)
            {
                // A figure of eight that brushes the edge of the reach at its top
                float t = clock * 0.6f;
                target = FabrikBase + new Vector2(3.8f * Mathf.Sin(t), 2.5f + 2.5f * Mathf.Sin(2f * t));
            }

            fabrik.AngleLimit = ccd.AngleLimit = limit;
            if (!warmStart) ResetPose();
            var watch = Stopwatch.StartNew();
            fabrikResult = Fabrik.Solve(fabrik, target, tolerance, maxIterations);
            fabrikMicros = watch.Elapsed.TotalMilliseconds * 1000.0;
            watch.Restart();
            ccdResult = Ccd.Solve(ccd, target + Vector2.right * Separation, tolerance, maxIterations);
            ccdMicros = watch.Elapsed.TotalMilliseconds * 1000.0;
            fabrikIterations.Add(clock, fabrikResult.Iterations);
            ccdIterations.Add(clock, ccdResult.Iterations);

            walker.Speed = walkerSpeed;
            walker.Step(Mathf.Min(Time.deltaTime, 1f / 30f));
            if (walker.BodyX > 15f) walker = new Walker(Terrain, -15f) { Speed = walkerSpeed, StepTrigger = walker.StepTrigger, StepHeight = walker.StepHeight };
        }

        /// <summary> Straight up, so each solve starts from scratch instead of from the last answer </summary>
        void ResetPose()
        {
            foreach (var chain in new[] { fabrik, ccd })
                for (int i = 1; i < chain.Joints.Count; i++) chain.Joints[i] = chain.Joints[i - 1] + Vector2.up * chain.Lengths[i - 1];
        }

        // ------------------------------------------------------------------ drawing

        readonly List<Vector3> line = new List<Vector3>();

        void DrawChain(Chain chain, Vector2 goal, Color color, SolveResult result)
        {
            // Reach circle
            shapes.Circle(chain.Base, chain.Reach, new Color(1f, 1f, 1f, 0.08f), 96);
            for (int i = 0; i < chain.Bones; i++)
                shapes.ThickLine(chain.Joints[i], chain.Joints[i + 1], 0.22f * (1f - 0.5f * i / chain.Bones), color);
            for (int i = 0; i <= chain.Bones; i++) shapes.Disc(chain.Joints[i], i == 0 ? 0.28f : 0.14f, Color.white);
            // Target
            var targetColor = result.Reached ? new Color(0.4f, 0.95f, 0.6f) : new Color(1f, 0.4f, 0.35f);
            shapes.Circle(goal, 0.35f, targetColor);
            shapes.Line(goal + new Vector2(-0.5f, 0f), goal + new Vector2(0.5f, 0f), targetColor);
            shapes.Line(goal + new Vector2(0f, -0.5f), goal + new Vector2(0f, 0.5f), targetColor);
        }

        void LateUpdate()
        {
            shapes.Clear();
            DrawChain(fabrik, target, new Color(0.38f, 0.75f, 0.95f), fabrikResult);
            DrawChain(ccd, target + Vector2.right * Separation, new Color(0.95f, 0.6f, 0.35f), ccdResult);

            // Ground
            line.Clear();
            for (float x = -16f; x <= 16f; x += 0.2f) line.Add(new Vector3(x, Terrain(x)));
            shapes.ThickPolyline(line, 0.08f, new Color(0.55f, 0.6f, 0.7f));

            // Walker: body, legs (far pair dimmer), feet
            Vector2 c = new Vector2(walker.BodyX, walker.BodyY);
            Vector2 half = Chain.Rotate(Vector2.right * walker.BodyLength / 2f, walker.BodyAngle);
            for (int pass = 0; pass < 2; pass++)
                foreach (var leg in walker.Legs)
                {
                    bool far = leg.Group == 1;
                    if (far != (pass == 0)) continue;
                    var color = far ? new Color(0.45f, 0.6f, 0.5f) : new Color(0.55f, 0.9f, 0.65f);
                    shapes.ThickLine(leg.Hip, leg.Knee, 0.2f, color);
                    shapes.ThickLine(leg.Knee, leg.Foot, 0.16f, color);
                    shapes.Disc(leg.Knee, 0.12f, color);
                    shapes.Disc(leg.Foot, 0.14f, leg.Planted ? Color.white : new Color(1f, 0.85f, 0.3f));
                    if (!leg.Planted) shapes.Line(leg.StepTo + Vector2.down * 0.05f, leg.StepTo + Vector2.up * 0.35f, new Color(1f, 0.85f, 0.3f, 0.7f));
                }
            shapes.ThickLine(c - half, c + half, 0.6f, new Color(0.85f, 0.88f, 0.92f));
            shapes.Disc(c + half * 1.12f + Chain.Rotate(Vector2.up * 0.25f, walker.BodyAngle), 0.3f, new Color(0.85f, 0.88f, 0.92f));
            shapes.Render();
        }

        // ------------------------------------------------------------------ UI

        void OnGUI()
        {
            PanelGUI.Begin();
            PanelGUI.Title("Inverse Kinematics", "FABRIK against CCD, and feet that find the ground");

            PanelGUI.Header("Arms");
            int newBones = PanelGUI.IntSlider("Bones", bones, 2, 12);
            if (newBones != bones)
            {
                bones = newBones;
                BuildChains();
            }
            limit = PanelGUI.Slider("Joint limit", limit, 10f, 180f, "0°");
            tolerance = PanelGUI.LogSlider("Tolerance", tolerance, 0.0005f, 0.1f, "0.0000 m");
            maxIterations = PanelGUI.IntSlider("Most iterations", maxIterations, 1, 60);
            warmStart = PanelGUI.Toggle("Start from the last pose", warmStart);
            PanelGUI.Muted(followMouse ? "Following the mouse" : "Target on a loop (hold the left button to drag it)");

            PanelGUI.Header("This frame");
            PanelGUI.Value("FABRIK iterations · error", $"{fabrikResult.Iterations} · {fabrikResult.Error * 1000f:0.0} mm", new Color(0.45f, 0.8f, 1f));
            PanelGUI.Value("CCD iterations · error", $"{ccdResult.Iterations} · {ccdResult.Error * 1000f:0.0} mm", new Color(1f, 0.65f, 0.4f));
            PanelGUI.Value("Time FABRIK · CCD", $"{fabrikMicros:0} · {ccdMicros:0} µs");
            LineChart.Draw(PanelGUI.Reserve(70), new[] { fabrikIterations, ccdIterations }, 0f, maxIterations, "0", caption: "iterations per frame: FABRIK blue, CCD orange");

            PanelGUI.Header("Walker");
            walkerSpeed = PanelGUI.Slider("Speed", walkerSpeed, 0.2f, 5f, "0.0 m/s");
            walker.StepTrigger = PanelGUI.Slider("Step when the foot is off by", walker.StepTrigger, 0.2f, 1.2f, "0.00 m");
            walker.StepHeight = PanelGUI.Slider("Step height", walker.StepHeight, 0f, 1f, "0.00 m");
            int steps = 0;
            foreach (var leg in walker.Legs) steps += leg.Steps;
            PanelGUI.Value("Feet down · steps taken", $"{walker.PlantedCount} · {steps}");
            PanelGUI.End();
        }
    }
}

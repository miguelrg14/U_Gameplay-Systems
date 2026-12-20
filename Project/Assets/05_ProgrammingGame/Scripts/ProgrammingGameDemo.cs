// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;
using Gameplay.Shared;

namespace Gameplay.ProgrammingGame
{
    /// <summary> Write a program in a tiny language, watch a robot run it on a grid </summary>
    [DemoScene("PG_ProgrammingGame")]
    public class ProgrammingGameDemo : MonoBehaviour
    {
        int levelIndex;
        readonly string[] code = new string[RobotWorld.Levels.Length];
        RobotWorld world;
        VirtualMachine vm;
        string compileError;
        Program compiled;
        bool running;
        float speed = 6f; // actions per second
        float untilNextAction;
        int bestActions = -1;

        // Smooth robot pose between grid squares
        Vector2 shownPosition;
        float shownAngle;
        float bump;

        ShapeBatch shapes;
        Camera2D camera2D;
        Camera cam;
        Font mono;
        GUIStyle editor, status;
        Rect editorRect;

        void Awake()
        {
            shapes = new ShapeBatch();
            cam = Camera.main;
            if (cam != null)
            {
                if (!cam.TryGetComponent(out camera2D)) camera2D = cam.gameObject.AddComponent<Camera2D>();
                cam.backgroundColor = new Color32(18, 20, 27, 255);
            }
            for (int i = 0; i < code.Length; i++) code[i] = RobotWorld.Levels[i].Starter.Replace("\r", "");
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-pgLevel");
            if (at >= 0 && at + 1 < args.Length && int.TryParse(args[at + 1], out int chosen)) levelIndex = Mathf.Clamp(chosen - 1, 0, code.Length - 1);
            LoadLevel();
            if (Array.IndexOf(args, "-pgRun") >= 0) Start_();
        }

        void OnDestroy() => shapes?.Dispose();

        void LoadLevel()
        {
            world = new RobotWorld(RobotWorld.Levels[levelIndex].Map);
            world.Acted += a => { if (a == "bump") bump = 1f; };
            vm = null;
            running = false;
            compileError = null;
            shownPosition = new Vector2(world.X, world.Y);
            shownAngle = FacingAngle(world.Facing);
            if (camera2D != null)
            {
                // Camera2D fits this into the space between the two panels
                camera2D.View = new Rect(-1f, -1f, world.Width + 1f, world.Height + 1f);
            }
        }

        static float FacingAngle(int facing) => 90f - facing * 90f;

        void Start_()
        {
            LoadLevel();
            try
            {
                compiled = Compiler.Compile(code[levelIndex]);
                vm = new VirtualMachine(compiled, world);
                running = true;
                untilNextAction = 0f;
            }
            catch (ScriptError error)
            {
                compileError = error.ToString();
            }
        }

        void Update()
        {
            if (running && vm != null)
            {
                untilNextAction -= Time.deltaTime;
                // Several actions a frame at high speed; thinking (no action) is capped per frame so loops cannot hang
                int guard = 0;
                while (untilNextAction <= 0f && running && guard++ < 50)
                {
                    var state = vm.Run(20000);
                    if (state == MachineState.Paused) untilNextAction += 1f / speed;
                    else if (state != MachineState.Running) running = false;
                    else break; // still thinking: carry on next frame
                }
                if (!running && world.Solved && (bestActions < 0 || world.Actions < bestActions)) bestActions = world.Actions;
            }

            float k = 1f - Mathf.Exp(-Time.deltaTime * speed * 3f);
            shownPosition = Vector2.Lerp(shownPosition, new Vector2(world.X, world.Y), k);
            shownAngle = Mathf.LerpAngle(shownAngle, FacingAngle(world.Facing), k);
            bump = Mathf.Max(0f, bump - Time.deltaTime * 4f);
        }

        // ------------------------------------------------------------------ drawing

        readonly List<Vector3> polygon = new List<Vector3>();

        /// <summary> Colours as seen; the vertex colours of a linear project must be linear to look the same </summary>
        static Color Lin(Color c) => QualitySettings.activeColorSpace == ColorSpace.Linear ? new Color(c.linear.r, c.linear.g, c.linear.b, c.a) : c;

        void LateUpdate()
        {
            shapes.Clear();
            var wall = Lin(new Color(0.36f, 0.4f, 0.52f));
            var floor = Lin(new Color(0.12f, 0.135f, 0.18f));
            var seam = Lin(new Color(0.16f, 0.18f, 0.24f));
            for (int x = 0; x < world.Width; x++)
                for (int y = 0; y < world.Height; y++)
                {
                    var cell = new Rect(x - 0.5f, y - 0.5f, 1f, 1f);
                    shapes.FillRect(cell, world.Wall(x, y) ? wall : seam);
                    if (!world.Wall(x, y)) shapes.FillRect(new Rect(cell.x + 0.03f, cell.y + 0.03f, 0.94f, 0.94f), floor);
                    if (world.HasGem(x, y))
                    {
                        polygon.Clear();
                        for (int i = 0; i < 4; i++)
                        {
                            float a = i * Mathf.PI / 2f;
                            polygon.Add(new Vector3(x + Mathf.Cos(a) * 0.26f, y + Mathf.Sin(a) * 0.32f));
                        }
                        shapes.ConvexPolygon(polygon, Lin(new Color(0.45f, 0.85f, 1f)));
                    }
                }
            // Exit
            var exit = new Vector2(world.Exit.x, world.Exit.y);
            shapes.Disc(exit, 0.4f, Lin(new Color(0.45f, 0.95f, 0.6f)));
            shapes.Disc(exit, 0.28f, floor);
            shapes.Disc(exit, 0.16f, Lin(new Color(0.45f, 0.95f, 0.6f)));

            // Robot: a body and an arrow, shaken a little after a bump
            Vector2 p = shownPosition + (bump > 0f ? UnityEngine.Random.insideUnitCircle * 0.06f * bump : Vector2.zero);
            Vector2 forward = new Vector2(Mathf.Cos(shownAngle * Mathf.Deg2Rad), Mathf.Sin(shownAngle * Mathf.Deg2Rad));
            Vector2 side = new Vector2(-forward.y, forward.x);
            var body = Lin(Color.Lerp(new Color(1f, 0.75f, 0.3f), new Color(1f, 0.35f, 0.3f), bump));
            shapes.Disc(p, 0.36f, body);
            polygon.Clear();
            polygon.Add(p + forward * 0.32f);
            polygon.Add(p - forward * 0.1f + side * 0.18f);
            polygon.Add(p - forward * 0.1f - side * 0.18f);
            shapes.ConvexPolygon(polygon, Lin(new Color(0.15f, 0.12f, 0.1f)));
            shapes.Render();
        }

        // ------------------------------------------------------------------ UI

        void OnGUI()
        {
            if (mono == null)
            {
                mono = Font.CreateDynamicFontFromOSFont(new[] { "Consolas", "Cascadia Mono", "Courier New" }, 14);
                editor = new GUIStyle(GUI.skin.textArea) { font = mono, wordWrap = false, richText = false };
                status = new GUIStyle(GUI.skin.label) { font = mono, wordWrap = true };
            }
            editor.fontSize = Mathf.RoundToInt(13 * PanelGUI.Scale);
            status.fontSize = Mathf.RoundToInt(12 * PanelGUI.Scale);

            // Clicking anywhere but the editor gives the keyboard back to the shortcuts
            var e = Event.current;
            if (e.type == EventType.MouseDown && !editorRect.Contains(e.mousePosition)) GUIUtility.keyboardControl = 0;
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape && GUIUtility.keyboardControl != 0)
            {
                GUIUtility.keyboardControl = 0;
                e.Use();
            }

            PanelGUI.Begin();
            PanelGUI.Title("Robot Program", "Write code, run it, watch it move");
            var level = RobotWorld.Levels[levelIndex];
            int chosen = PanelGUI.Toolbar(levelIndex, Array.ConvertAll(RobotWorld.Levels, l => l.Name));
            if (chosen != levelIndex)
            {
                levelIndex = chosen;
                bestActions = -1;
                LoadLevel();
            }
            PanelGUI.Muted(level.Goal);

            var area = PanelGUI.Reserve(300);
            editorRect = area;
            GUI.enabled = !running;
            code[levelIndex] = GUI.TextArea(area, code[levelIndex], editor);
            GUI.enabled = true;

            if (PanelGUI.Button(running ? "Stop" : "Run")) { if (running) running = false; else Start_(); }
            if (PanelGUI.Button("Reset the level")) LoadLevel();
            if (PanelGUI.Button("Restore the starter program"))
            {
                code[levelIndex] = level.Starter.Replace("\r", "");
                LoadLevel();
            }
            speed = PanelGUI.LogSlider("Speed", speed, 1f, 60f, "0 actions/s");

            PanelGUI.Header("Run");
            string state = compileError != null ? "Does not compile"
                : vm == null ? "Not started"
                : vm.State == MachineState.Failed ? "Stopped by an error"
                : world.Solved ? "Solved!"
                : !running && vm.State == MachineState.Finished ? "Ended, not solved"
                : running ? "Running" : "Stopped";
            PanelGUI.Value("State", state, world.Solved ? new Color(0.45f, 0.95f, 0.6f) : (Color?)null);
            if (vm != null && running) PanelGUI.Value("Line", $"{vm.CurrentLine}: {LineText(vm.CurrentLine)}");
            PanelGUI.Value("Actions · bumps", $"{world.Actions} · {world.Bumps}");
            PanelGUI.Value("Gems", $"{world.TotalGems - world.GemsLeft} / {world.TotalGems}");
            if (vm != null) PanelGUI.Value("Instructions run", $"{vm.Executed:N0}  (program: {compiled.InstructionCount})");
            if (bestActions >= 0) PanelGUI.Value("Best solution", $"{bestActions} actions");
            string message = compileError ?? vm?.Error?.ToString();
            if (message != null)
            {
                status.normal.textColor = new Color(1f, 0.5f, 0.45f);
                GUILayout.Label(message, status);
            }
            status.normal.textColor = new Color(0.8f, 0.85f, 0.9f);
            for (int i = Mathf.Max(0, world.Output.Count - 3); i < world.Output.Count; i++) GUILayout.Label("> " + world.Output[i], status);
            PanelGUI.End();
        }

        string LineText(int line)
        {
            var lines = code[levelIndex].Split('\n');
            return line >= 1 && line <= lines.Length ? lines[line - 1].Trim() : "";
        }
    }
}

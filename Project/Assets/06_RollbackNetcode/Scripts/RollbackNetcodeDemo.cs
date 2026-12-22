// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Gameplay.Shared;

namespace Gameplay.RollbackNetcode
{
    /// <summary> The same match on two machines, one above the other, with the packets flying between them </summary>
    [DemoScene("RB_RollbackNetcode")]
    public class RollbackNetcodeDemo : MonoBehaviour
    {
        enum Who { Bots, PlayA, PlayB, Both }

        // The shapes take linear colours and the text of the panel is drawn darker than asked: each gets its own version
        static readonly Color ColorA = Shape(70, 165, 240), ColorB = Shape(245, 135, 60), BallColor = Shape(240, 243, 250);
        static readonly Color InTime = Shape(70, 84, 112), Pending = Shape(240, 205, 90), Right = Shape(95, 205, 150), Wrong = Shape(240, 85, 85);

        static Color Shape(byte r, byte g, byte b) => ((Color)new Color32(r, g, b, 255)).linear;
        static Color OnText(Color shape) => shape.gamma.gamma;

        static readonly Vector2[] Centers = { new Vector2(0f, 5.3f), new Vector2(0f, -5.3f) };
        static readonly string[] NetworkNames = { "LAN", "Fibre", "Wi-Fi", "Far" };
        static readonly Vector3[] Networks = { new Vector3(2f, 1f, 0f), new Vector3(25f, 3f, 0.01f), new Vector3(60f, 20f, 0.05f), new Vector3(140f, 30f, 0.1f) };
        const int Shown = 120;

        /// <summary> A ring or a disc that fades: hits, goals and guesses that turned out wrong </summary>
        struct Mark
        {
            public Vector2 Position;
            public float Radius, Growth, Age, Life;
            public Color Color;
        }

        /// <summary> What is only drawing, for each machine </summary>
        sealed class View
        {
            public readonly Vector2[] Offsets = new Vector2[3];
            public readonly List<Vector3> Trail = new List<Vector3>();
            public readonly List<Mark> Marks = new List<Mark>();
            public readonly int[] Depths = new int[Machine.Memory];
            public readonly int[] DepthTicks = new int[Machine.Memory];
            public readonly Queue<bool> Beats = new Queue<bool>();
            public int Moved, Rollbacks, Score;
            public Vector2 BallVelocity;
            public float Flash;
        }

        Match match;
        View[] views;
        readonly Bot[] bots = new Bot[2];
        readonly bool[] dash = new bool[2];
        int seed = 1, network = 2;
        Who who = Who.Bots;
        Strategy strategy = Strategy.Rollback;
        int inputDelay = 2, maxGuess = 12;
        float latency = 60f, jitter = 20f, loss = 0.05f, speed = 1f;
        bool smooth = true, ghosts = true, keepInStep = true;

        ShapeBatch shapes;
        Camera cam;

        void Awake()
        {
            shapes = new ShapeBatch();
            cam = Camera.main;
            if (cam != null)
            {
                if (!cam.TryGetComponent(out Camera2D camera2D)) camera2D = cam.gameObject.AddComponent<Camera2D>();
                camera2D.View = new Rect(-9.6f, -11.6f, 19.2f, 23.2f);
                cam.backgroundColor = new Color32(14, 16, 23, 255);
            }
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-rbStrategy");
            if (at >= 0 && at + 1 < args.Length && int.TryParse(args[at + 1], out int chosen)) strategy = (Strategy)chosen;
            Restart();
        }

        void OnDestroy() => shapes?.Dispose();

        void Restart()
        {
            // The second machine starts a little late, as it would: keeping in step takes care of it
            match = new Match(++seed, 70);
            views = new[] { new View(), new View() };
            for (int i = 0; i < 2; i++)
            {
                bots[i] = new Bot(seed * 2 + i);
                match.Players[i] = Decide;
            }
            match.Beaten = OnBeat;
            Apply();
        }

        void Apply()
        {
            match.Wire.Latency = latency;
            match.Wire.Jitter = jitter;
            match.Wire.Loss = loss;
            foreach (var machine in match.Machines)
            {
                machine.Strategy = strategy;
                machine.InputDelay = inputDelay;
                machine.MaxGuess = maxGuess;
                machine.KeepInStep = keepInStep;
            }
        }

        bool Human(int player) => who == Who.Both || who == (player == 0 ? Who.PlayA : Who.PlayB);

        Buttons Decide(Machine machine)
        {
            int player = machine.Player;
            if (!Human(player)) return bots[player].Think(machine);
            bool letters = who != Who.Both || player == 0, arrows = who != Who.Both || player == 1;
            var pressed = Buttons.None;
            if (letters && LabInput.KeyHeld(Key.A) || arrows && LabInput.KeyHeld(Key.LeftArrow)) pressed |= Buttons.Left;
            if (letters && LabInput.KeyHeld(Key.D) || arrows && LabInput.KeyHeld(Key.RightArrow)) pressed |= Buttons.Right;
            if (letters && LabInput.KeyHeld(Key.S) || arrows && LabInput.KeyHeld(Key.DownArrow)) pressed |= Buttons.Down;
            if (letters && LabInput.KeyHeld(Key.W) || arrows && LabInput.KeyHeld(Key.UpArrow)) pressed |= Buttons.Up;
            if (dash[player]) pressed |= Buttons.Dash;
            dash[player] = false;
            return pressed;
        }

        void Update()
        {
            if (LabInput.KeyDown(Key.R)) Restart();
            if (who == Who.Bots && (LabInput.KeyDown(Key.W) || LabInput.KeyDown(Key.A) || LabInput.KeyDown(Key.S) || LabInput.KeyDown(Key.D))) who = Who.PlayA;
            // A tap can fall between two ticks: it is kept until one takes it
            bool space = LabInput.KeyDown(Key.Space), enter = LabInput.KeyDown(Key.Enter) || LabInput.KeyDown(Key.RightCtrl);
            dash[0] |= who == Who.PlayA ? space || enter : who == Who.Both && space;
            dash[1] |= who == Who.PlayB ? space || enter : who == Who.Both && enter;

            Apply();
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            match.Advance(dt * speed * 1000.0);
            foreach (var view in views)
            {
                for (int i = 0; i < 3; i++) view.Offsets[i] *= Mathf.Exp(-14f * dt * speed);
                view.Flash = Mathf.Max(0f, view.Flash - dt * 4f);
                for (int i = view.Marks.Count - 1; i >= 0; i--)
                {
                    var mark = view.Marks[i];
                    mark.Age += dt * Mathf.Max(0.3f, speed);
                    if (mark.Age > mark.Life) view.Marks.RemoveAt(i);
                    else view.Marks[i] = mark;
                }
            }
        }

        void OnBeat(Machine machine, bool moved)
        {
            var view = views[machine.Player];
            view.Beats.Enqueue(moved);
            if (moved) view.Moved++;
            if (view.Beats.Count > 120 && view.Beats.Dequeue()) view.Moved--;

            var state = machine.State;
            if (machine.Rollbacks != view.Rollbacks)
            {
                view.Rollbacks = machine.Rollbacks;
                int slot = state.Tick % Machine.Memory;
                view.Depths[slot] = machine.LastRollback;
                view.DepthTicks[slot] = state.Tick;
                var bodies = new[] { state.A, state.B, state.Ball };
                for (int i = 0; i < 3; i++)
                {
                    var jump = machine.Jumps[i];
                    if (smooth) view.Offsets[i] += jump;
                    machine.Jumps[i] = Vector2.zero;
                    if (jump.magnitude < 0.12f) continue;
                    view.Flash = 1f;
                    view.Marks.Add(new Mark { Position = bodies[i].Position.ToVector2() + jump, Radius = RadiusOf(i), Life = 0.45f, Color = Wrong });
                }
            }
            if (!moved) return;

            var ball = state.Ball.Position.ToVector2();
            var velocity = state.Ball.Velocity.ToVector2();
            if ((velocity - view.BallVelocity).magnitude > 0.1f && state.Pause == 0)
                view.Marks.Add(new Mark { Position = ball, Radius = 0.4f, Growth = 1.8f, Life = 0.35f, Color = Color.white });
            view.BallVelocity = velocity;
            int score = state.ScoreA + state.ScoreB;
            if (score > view.Score)
                view.Marks.Add(new Mark { Position = ball, Radius = 0.5f, Growth = 3.5f, Life = 0.8f, Color = ball.x > 0 ? ColorA : ColorB });
            view.Score = score;
            if (view.Trail.Count > 0 && ((Vector2)view.Trail[view.Trail.Count - 1] - ball).magnitude > 2f) view.Trail.Clear();
            view.Trail.Add(ball);
            if (view.Trail.Count > 24) view.Trail.RemoveAt(0);
        }

        static float RadiusOf(int body) => (body == 2 ? DiscGame.BallRadius : DiscGame.PlayerRadius).ToFloat();

        // ------------------------------------------------------------------ drawing

        void LateUpdate()
        {
            shapes.Clear();
            for (int i = 0; i < 2; i++)
            {
                DrawArena(i);
                DrawTimeline(i);
            }
            DrawPackets();
            shapes.Render();
        }

        static Vector2 Between(in Body from, in Body to, float t)
        {
            Vector2 a = from.Position.ToVector2(), b = to.Position.ToVector2();
            return (b - a).sqrMagnitude > 1f ? b : Vector2.Lerp(a, b, t);
        }

        void DrawArena(int index)
        {
            var machine = match.Machines[index];
            var view = views[index];
            Vector2 center = Centers[index];
            var own = index == 0 ? ColorA : ColorB;
            float w = DiscGame.HalfWidth.ToFloat(), h = DiscGame.HalfHeight.ToFloat(), g = DiscGame.HalfGoal.ToFloat();

            // Ground, with the half of each player tinted
            shapes.FillRect(new Rect(center.x - w, center.y - h, w, 2f * h), new Color(0.085f, 0.115f, 0.165f).linear);
            shapes.FillRect(new Rect(center.x, center.y - h, w, 2f * h), new Color(0.15f, 0.11f, 0.095f).linear);
            shapes.FillRect(new Rect(center.x - w - 1.2f, center.y - g, 1.2f, 2f * g), new Color(0.12f, 0.22f, 0.33f).linear);
            shapes.FillRect(new Rect(center.x + w, center.y - g, 1.2f, 2f * g), new Color(0.34f, 0.2f, 0.12f).linear);
            var faint = new Color(1f, 1f, 1f, 0.09f);
            shapes.ThickLine(center + new Vector2(0f, -h), center + new Vector2(0f, h), 0.06f, faint);
            shapes.Circle(center, 1.6f, faint, 64);

            var edge = Color.Lerp(new Color(0.42f, 0.48f, 0.6f).linear, Wrong, view.Flash);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = w * side;
                shapes.ThickLine(center + new Vector2(-w, h * side), center + new Vector2(w, h * side), 0.09f, edge);
                shapes.ThickLine(center + new Vector2(x, -h), center + new Vector2(x, -g), 0.09f, edge);
                shapes.ThickLine(center + new Vector2(x, g), center + new Vector2(x, h), 0.09f, edge);
                shapes.ThickLine(center + new Vector2(x, -g), center + new Vector2(x + 1.2f * side, -g), 0.06f, edge * 0.7f);
                shapes.ThickLine(center + new Vector2(x, g), center + new Vector2(x + 1.2f * side, g), 0.06f, edge * 0.7f);
                shapes.ThickLine(center + new Vector2(x + 1.2f * side, -g), center + new Vector2(x + 1.2f * side, g), 0.06f, edge * 0.7f);
            }

            for (int i = 1; i < view.Trail.Count; i++)
            {
                float k = (float)i / view.Trail.Count;
                shapes.ThickLine(center + (Vector2)view.Trail[i - 1], center + (Vector2)view.Trail[i], 0.55f * k, new Color(0.8f, 0.88f, 1f, 0.16f * k));
            }

            GameState from = machine.Previous, to = machine.State;
            float t = match.Fraction(index);
            Vector2 a = center + Between(from.A, to.A, t) + view.Offsets[0], b = center + Between(from.B, to.B, t) + view.Offsets[1];
            Vector2 ball = center + Between(from.Ball, to.Ball, t) + view.Offsets[2];
            DrawDisc(a, to.A, ColorA, to.CooldownA, machine.Player == 0);
            DrawDisc(b, to.B, ColorB, to.CooldownB, machine.Player == 1);
            shapes.Disc(ball + new Vector2(0.06f, -0.09f), RadiusOf(2), new Color(0f, 0f, 0f, 0.35f));
            shapes.Disc(ball, RadiusOf(2), to.Pause > 0 && to.Tick > DiscGame.PauseAfterGoal ? BallColor * 0.6f : BallColor);
            shapes.Disc(ball + new Vector2(-0.1f, 0.12f), 0.12f, Color.white);

            // Where the other player has its own disc right now: what this machine can't know yet
            if (ghosts)
            {
                var other = match.Machines[1 - index].State;
                var truth = center + (index == 0 ? other.B : other.A).Position.ToVector2();
                var color = index == 0 ? ColorB : ColorA;
                color.a = 0.75f;
                shapes.Circle(truth, RadiusOf(0), color, 40);
                shapes.Circle(truth, RadiusOf(0) + 0.04f, color, 40);
            }

            foreach (var mark in view.Marks)
            {
                float k = mark.Age / mark.Life;
                var color = mark.Color;
                color.a = (1f - k) * 0.8f;
                float radius = mark.Radius + mark.Growth * mark.Age;
                for (int ring = 0; ring < 3; ring++) shapes.Circle(center + mark.Position, radius + ring * 0.035f, color, 40);
            }

            bool waiting = view.Beats.Count > 30 && !Moving(view);
            if (waiting) shapes.FillRect(new Rect(center.x - w, center.y - h, 2f * w, 2f * h), new Color(0.02f, 0.03f, 0.05f, 0.3f));
            shapes.FillRect(new Rect(center.x - w, center.y + (index == 0 ? h + 0.12f : -h - 0.2f), 2f * w, 0.08f), own);
        }

        static bool Moving(View view)
        {
            bool last = true;
            foreach (bool beat in view.Beats) last = beat;
            return last;
        }

        void DrawDisc(Vector2 at, in Body body, Color color, int cooldown, bool own)
        {
            float radius = RadiusOf(0);
            var velocity = body.Velocity.ToVector2();
            if (velocity.magnitude > 0.2f)
                for (int i = 4; i >= 1; i--) shapes.Disc(at - velocity * (i * 1.6f), radius * (1f - i * 0.12f), new Color(color.r, color.g, color.b, 0.07f));
            shapes.Disc(at + new Vector2(0.08f, -0.12f), radius, new Color(0f, 0f, 0f, 0.35f), 40);
            shapes.Disc(at, radius, color, 40);
            shapes.Disc(at, radius * 0.72f, Color.Lerp(color, Color.black, 0.35f), 40);
            shapes.Disc(at, radius * 0.72f * (1f - cooldown / (float)DiscGame.DashCooldown), Color.Lerp(color, Color.white, own ? 0.75f : 0.3f), 40);
        }

        /// <summary> One column per tick: what it knew of the other's input when it played it, and how far each correction went back </summary>
        void DrawTimeline(int index)
        {
            var machine = match.Machines[index];
            var view = views[index];
            float bottom = index == 0 ? 9.75f : -11.4f, width = 16f / Shown;
            shapes.FillRect(new Rect(-8f, bottom, 16f, 0.34f), new Color(1f, 1f, 1f, 0.04f));
            for (int i = 0; i < Shown; i++)
            {
                int tick = machine.State.Tick - Shown + i;
                var fate = machine.FateOf(tick);
                if (fate == Fate.Empty) continue;
                float x = -8f + i * width;
                var color = fate == Fate.KnownInTime ? InTime : fate == Fate.Guessed ? Pending : fate == Fate.GuessedRight ? Right : Wrong;
                shapes.FillRect(new Rect(x, bottom, width * 0.8f, 0.34f), color);
                int slot = tick % Machine.Memory;
                if (view.DepthTicks[slot] == tick && view.Depths[slot] > 0)
                {
                    int depth = view.Depths[slot];
                    shapes.FillRect(new Rect(x, bottom + 0.42f, width * 0.8f, 0.1f * depth), Wrong);
                    shapes.FillRect(new Rect(x - depth * width, bottom + 0.42f, depth * width, 0.06f), new Color(Wrong.r, Wrong.g, Wrong.b, 0.55f));
                }
            }
        }

        void DrawPackets()
        {
            float from = Centers[0].y - 4.15f, to = Centers[1].y + 4.15f;
            for (int lane = -1; lane <= 1; lane += 2)
                for (int edge = -1; edge <= 1; edge += 2)
                    shapes.Line(new Vector3(lane * 5f + edge * 1.7f, from), new Vector3(lane * 5f + edge * 1.7f, to), new Color(1f, 1f, 1f, 0.07f));
            foreach (var packet in match.Wire.Flying)
            {
                float t = Mathf.Clamp01((float)((match.Wire.Now - packet.SentAt) / Math.Max(1.0, packet.ArrivesAt - packet.SentAt)));
                float spread = Mathf.Repeat((float)(packet.SentAt * 0.0371), 1f) * 2.6f - 1.3f;
                var color = packet.From == 0 ? ColorA : ColorB;
                float x = (packet.From == 0 ? -5f : 5f) + spread;
                if (packet.Lost && t > 0.45f)
                {
                    float gone = Mathf.Clamp01((t - 0.45f) / 0.5f);
                    t = 0.45f;
                    color = new Color(Wrong.r, Wrong.g, Wrong.b, 1f - gone);
                    float y0 = Mathf.Lerp(packet.From == 0 ? from : to, packet.From == 0 ? to : from, t), r = 0.13f + gone * 0.1f;
                    shapes.ThickLine(new Vector2(x - r, y0 - r), new Vector2(x + r, y0 + r), 0.05f, color);
                    shapes.ThickLine(new Vector2(x - r, y0 + r), new Vector2(x + r, y0 - r), 0.05f, color);
                    continue;
                }
                float y = Mathf.Lerp(packet.From == 0 ? from : to, packet.From == 0 ? to : from, t);
                // Longer when it repeats more inputs that have not been acknowledged
                float length = 0.1f + 0.022f * packet.Inputs.Length;
                shapes.FillRect(new Rect(x - 0.07f, y - length / 2f, 0.14f, length), color);
            }
        }

        // ------------------------------------------------------------------ UI

        void Label(Vector2 world, float width, string text, float size, Color color, TextAnchor anchor)
        {
            if (cam == null) return;
            float scale = OverlayScale.Current;
            Vector3 p = cam.WorldToScreenPoint(world);
            float w = width * scale, h = 30f * scale;
            float x = anchor == TextAnchor.MiddleLeft ? p.x : anchor == TextAnchor.MiddleRight ? p.x - w : p.x - w / 2f;
            GUI.Label(new Rect(x, Screen.height - p.y - h / 2f, w, h), text, LabSkin.Label(size, scale, FontStyle.Bold, color, anchor));
        }

        void OnGUI()
        {
            for (int i = 0; i < 2; i++)
            {
                var state = match.Machines[i].State;
                float y = Centers[i].y + 3.45f;
                Label(new Vector2(0f, i == 0 ? 0.75f : -0.75f), 200f, i == 0 ? "A's computer" : "B's computer", 15f, OnText(i == 0 ? ColorA : ColorB), TextAnchor.MiddleCenter);
                Label(new Vector2(0f, y), 200f, $"{state.ScoreA} : {state.ScoreB}", 22f, new Color(1f, 1f, 1f, 0.75f), TextAnchor.MiddleCenter);
                int desync = match.Machines[i].DesyncAt;
                if (desync >= 0) Label(new Vector2(7.7f, y), 340f, $"Different games since tick {desync}", 13f, OnText(Wrong), TextAnchor.MiddleRight);
            }
            Label(Vector2.zero, 260f, $"{latency:0} ± {jitter:0} ms", 14f, LabSkin.MutedText.gamma, TextAnchor.MiddleCenter);

            PanelGUI.Begin();
            PanelGUI.Title("Rollback Netcode", "Two computers, one match, and a network that is always late");

            PanelGUI.Header("When the other's input isn't here yet");
            strategy = PanelGUI.Toolbar(strategy, new[] { "Wait", "Guess", "Rollback" });
            PanelGUI.Muted(strategy == Strategy.Wait ? "Lockstep: no tick is played without both inputs. Always right, and it stutters."
                : strategy == Strategy.GuessOnly ? "Plays on with a guess and never corrects it: soon they are two different games."
                : "Plays on with a guess; if it was wrong, goes back to that tick and plays it all again.");
            inputDelay = PanelGUI.IntSlider("Input delay (ticks)", inputDelay, 0, 10);
            if (strategy != Strategy.Wait) maxGuess = PanelGUI.IntSlider("Most ticks guessed", maxGuess, 1, 30);

            PanelGUI.Header("Network");
            int chosen = PanelGUI.Toolbar(network, NetworkNames);
            if (chosen != network && chosen >= 0)
            {
                network = chosen;
                latency = Networks[chosen].x;
                jitter = Networks[chosen].y;
                loss = Networks[chosen].z;
            }
            latency = PanelGUI.Slider("Latency, each way", latency, 0f, 250f, "0 ms");
            jitter = PanelGUI.Slider("Varies by", jitter, 0f, 100f, "± 0 ms");
            loss = PanelGUI.Slider("Lost packets", loss, 0f, 0.5f, "0 %");
            if (network >= 0 && (latency != Networks[network].x || jitter != Networks[network].y || loss != Networks[network].z)) network = -1;

            PanelGUI.Header("Results: A · B");
            Machine a = match.Machines[0], b = match.Machines[1];
            PanelGUI.Value("Game speed", $"{SpeedOf(0):0} % · {SpeedOf(1):0} %", Mathf.Min(SpeedOf(0), SpeedOf(1)) < 97f ? OnText(Wrong) : OnText(Right));
            PanelGUI.Value("Your own input takes", $"{inputDelay * 1000f / DiscGame.TicksPerSecond:0} ms");
            PanelGUI.Value("Guesses right", $"{Share(a):0.0} % · {Share(b):0.0} %");
            PanelGUI.Value("Rollbacks", $"{a.Rollbacks} · {b.Rollbacks}");
            PanelGUI.Value("Ticks replayed · deepest", $"{a.TicksReplayed + b.TicksReplayed} · {Mathf.Max(a.DeepestRollback, b.DeepestRollback)}");
            PanelGUI.Value("Ping measured", $"{a.Ping:0} ms");
            float seconds = Mathf.Max(0.1f, (float)match.Wire.Now / 1000f);
            PanelGUI.Value("Sent by each", $"{match.Wire.Bytes * 8f / seconds / 2000f:0.0} kbit/s");
            bool same = a.DesyncAt < 0 && b.DesyncAt < 0;
            PanelGUI.Value("Same game on both", same ? "yes" : "no", OnText(same ? Right : Wrong));

            PanelGUI.Header("Play");
            who = PanelGUI.Toolbar(who, new[] { "Bots", "A", "B", "Two" });
            PanelGUI.Muted(who == Who.Both ? "A: WASD and Space · B: arrows and Enter" : "WASD or arrows: push · Space: dash");
            speed = PanelGUI.Slider("Time", speed, 0.05f, 1f, "0 %");
            smooth = PanelGUI.Toggle("Smooth the corrections", smooth);
            ghosts = PanelGUI.Toggle("Outline: where the other really is", ghosts);
            keepInStep = PanelGUI.Toggle("The one ahead slows down", keepInStep);
            if (PanelGUI.Button("Restart (R)")) Restart();
            PanelGUI.Muted("Strips: the other's input for each tick was here in time (grey), is still a guess (yellow), was guessed right (green) or wrong (red). Red bars: how far it went back.");
            PanelGUI.End();
        }

        float SpeedOf(int machine) => views[machine].Beats.Count == 0 ? 100f : 100f * views[machine].Moved / views[machine].Beats.Count;

        static float Share(Machine m) => m.GuessesRight + m.GuessesWrong == 0 ? 100f : 100f * m.GuessesRight / (m.GuessesRight + m.GuessesWrong);
    }
}

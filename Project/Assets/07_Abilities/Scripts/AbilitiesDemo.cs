// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using Gameplay.Shared;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Gameplay.Abilities
{
    /// <summary> A fight in an arena where everything anyone does is an ability and everything that happens to them is an effect </summary>
    [DemoScene("AB_Abilities")]
    public class AbilitiesDemo : MonoBehaviour
    {
        static Color Shape(byte r, byte g, byte b, byte a = 255) => ((Color)new Color32(r, g, b, a)).linear;

        static readonly Color Floor = Shape(24, 27, 37), Grid = Shape(44, 50, 68), Border = Shape(70, 80, 108), Back = Shape(10, 11, 16);
        static readonly Color HeroColor = Shape(90, 185, 245), GruntColor = Shape(215, 95, 85), ShamanColor = Shape(190, 110, 225), BruteColor = Shape(225, 140, 60);
        static readonly Color Fire = Shape(255, 140, 45), Water = Shape(70, 140, 235), Ice = Shape(165, 225, 250), Spark = Shape(255, 240, 130), Good = Shape(110, 220, 140), Gold = Shape(250, 205, 90);

        static readonly Key[] Keys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Space };
        static readonly string[] KeyNames = { "1 / LMB", "2", "3", "4", "5", "Space" };

        struct Floating
        {
            public Vector2 At;
            public string Text;
            public float Age;
            public Color Color;
            public int Size;
        }

        struct Flash
        {
            public Event Event;
            public float Age;
        }

        Battle battle;
        Trial trial;
        int seed = 1;
        bool alone = true, paused;
        float speed = 1, clock, overFor;
        readonly List<Floating> texts = new List<Floating>();
        readonly List<Flash> flashes = new List<Flash>();
        readonly Vector3[] bolt = new Vector3[9];
        ShapeBatch shapes;
        Camera cam;
        GUIStyle floating, slotName, slotKey;
        string refused;
        float refusedFor;

        void Awake()
        {
            shapes = new ShapeBatch();
            cam = Camera.main;
            if (cam != null)
            {
                if (!cam.TryGetComponent(out Camera2D camera2D)) camera2D = cam.gameObject.AddComponent<Camera2D>();
                camera2D.View = new Rect(-14.6f, -14.6f, 29.2f, 25.8f);
                camera2D.AllowPan = false;
                cam.backgroundColor = new Color32(12, 13, 19, 255);
            }
            Restart();
            var args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-abTrial") >= 0) trial = new Trial(40);
            // For pictures: straight to the first time in a wave when so many effects are on at once
            int at = Array.IndexOf(args, "-abUntil");
            if (at < 0 || at + 2 >= args.Length || !int.TryParse(args[at + 1], out int wave) || !int.TryParse(args[at + 2], out int busy)) return;
            for (int on = 0; on < busy && !battle.Over;)
            {
                var (x, y) = Minds.Hero(battle);
                battle.Step(x, y);
                Collect();
                for (int i = flashes.Count - 1; i >= 0; i--)
                {
                    var f = flashes[i];
                    f.Age += Battle.Dt;
                    flashes[i] = f;
                    if (f.Age > 0.45f) flashes.RemoveAt(i);
                }
                on = 0;
                if (battle.Wave < wave) continue;
                foreach (var a in battle.Actors)
                    if (a.Tags.Has(Kit.Frozen) || a.Tags.Has(Kit.Stunned)) on++;
            }
            for (int i = 0; i < texts.Count; i++)
                if (i < texts.Count - 14) texts.RemoveAt(i--);
            speed = 0.02f;
        }

        void OnDestroy() => shapes?.Dispose();

        void Restart()
        {
            battle = new Battle(seed++);
            texts.Clear();
            flashes.Clear();
            clock = overFor = 0;
        }

        Vector2 Aim()
        {
            var p = cam.ScreenToWorldPoint(LabInput.MousePosition);
            return new Vector2(p.x, p.y);
        }

        void Update()
        {
            if (LabInput.KeyDown(Key.R)) Restart();
            if (LabInput.KeyDown(Key.P)) paused = !paused;
            var move = new Vector2((LabInput.KeyHeld(Key.D) ? 1 : 0) - (LabInput.KeyHeld(Key.A) ? 1 : 0), (LabInput.KeyHeld(Key.W) ? 1 : 0) - (LabInput.KeyHeld(Key.S) ? 1 : 0));
            bool click = LabInput.LeftHeld && !LabInput.MouseOverPanel;
            bool pressed = false;
            foreach (var key in Keys) pressed |= LabInput.KeyDown(key);
            if (alone && (move != Vector2.zero || pressed)) alone = false;

            if (!paused && !battle.Over)
            {
                if (!alone) Play(click);
                clock += Mathf.Min(Time.deltaTime, 0.05f) * speed;
                for (; clock >= Battle.Dt && !battle.Over; clock -= Battle.Dt)
                {
                    if (alone)
                    {
                        var (x, y) = Minds.Hero(battle);
                        battle.Step(x, y);
                    }
                    else battle.Step(move.x, move.y);
                    Collect();
                }
            }
            if (battle.Over && (overFor += Time.deltaTime) > 3 && alone) Restart();

            // The rehearsals go on a slice a frame, so the page keeps drawing where there is only one thread
            if (trial != null && !trial.Done)
            {
                float until = Time.realtimeSinceStartup + 0.008f;
                while (Time.realtimeSinceStartup < until && !trial.Done) trial.Go(200);
            }
            float dt = paused ? 0 : Time.deltaTime * speed;
            for (int i = texts.Count - 1; i >= 0; i--)
            {
                var t = texts[i];
                t.Age += dt;
                if (t.Age > 0.9f) texts.RemoveAt(i);
                else texts[i] = t;
            }
            for (int i = flashes.Count - 1; i >= 0; i--)
            {
                var f = flashes[i];
                f.Age += dt;
                if (f.Age > 0.45f) flashes.RemoveAt(i);
                else flashes[i] = f;
            }
            refusedFor -= Time.deltaTime;
            Draw();
        }

        void Play(bool click)
        {
            var aim = Aim();
            for (int slot = 0; slot < battle.Hero.Abilities.Length; slot++)
            {
                bool down = LabInput.KeyDown(Keys[slot]), held = slot == 0 && (click || LabInput.KeyHeld(Keys[0]));
                if (!down && !held) continue;
                var why = battle.Use(battle.Hero, slot, aim.x, aim.y);
                if (!down || why == Refusal.None) continue;
                refused = why switch { Refusal.NoMana => "Not enough mana", Refusal.NotReady => "Not ready yet", Refusal.Busy => "Busy casting", _ => "Cannot do that now" };
                refusedFor = 1.2f;
            }
        }

        void Collect()
        {
            foreach (var e in battle.Events)
            {
                var at = new Vector2(e.X, e.Y);
                switch (e.Note)
                {
                    case Note.Damage:
                        Say(at, Mathf.CeilToInt(e.Amount).ToString(), e.Team == 0 ? new Color(1, 0.35f, 0.3f) : Color.white, e.Amount > 20 ? 24 : e.Amount > 6 ? 18 : 14);
                        break;
                    case Note.Heal:
                        Say(at, "+" + Mathf.CeilToInt(e.Amount), new Color(0.45f, 0.95f, 0.55f), 15);
                        break;
                    case Note.Status:
                    case Note.Cut:
                        Say(at + Vector2.up * 0.7f, e.Text, new Color(1, 0.88f, 0.5f), 15);
                        break;
                    default:
                        flashes.Add(new Flash { Event = e });
                        break;
                }
            }
            battle.Events.Clear();
        }

        void Say(Vector2 at, string text, Color color, int size)
        {
            if (texts.Count > 80) texts.RemoveAt(0);
            texts.Add(new Floating { At = at + new Vector2(UnityEngine.Random.Range(-0.35f, 0.35f), 0.5f), Text = text, Color = color, Size = size });
        }

        static Color ColorOf(Ability a) =>
            a == Kit.FireBolt ? Fire : a == Kit.Downpour ? Water : a == Kit.FrostNova ? Ice : a == Kit.Lightning ? Spark : a == Kit.Mend ? Good : a == Kit.Hex ? ShamanColor : a == Kit.Slam ? BruteColor : a == Kit.WarCry ? Gold : HeroColor;

        static Color Faded(Color c, float a)
        {
            c.a = a;
            return c;
        }

        void Draw()
        {
            shapes.Clear();
            const float w = Battle.HalfWidth + 0.6f, h = Battle.HalfHeight + 0.6f;
            shapes.FillRect(new Rect(-w, -h, w * 2, h * 2), Floor);
            for (int x = -14; x <= 14; x += 2) shapes.Line(new Vector3(x, -h), new Vector3(x, h), Grid);
            for (int y = -10; y <= 10; y += 2) shapes.Line(new Vector3(-w, y), new Vector3(w, y), Grid);
            shapes.Rect(new Rect(-w, -h, w * 2, h * 2), Border);

            foreach (var f in flashes)
            {
                float t = f.Age / 0.45f;
                var at = new Vector3(f.Event.X, f.Event.Y);
                if (f.Event.Note == Note.Burst)
                {
                    var c = ColorOf(f.Event.Ability);
                    shapes.Disc(at, f.Event.Amount * Mathf.Min(1, 0.4f + t * 2.5f), Faded(c, 0.4f * (1 - t)), 48);
                    shapes.Circle(at, f.Event.Amount * Mathf.Min(1, 0.4f + t * 2.5f), Faded(c, 1 - t), 48);
                }
                else if (f.Event.Note == Note.Death)
                    for (int i = 0; i < 9; i++)
                    {
                        float a = i * 0.698f + f.Event.X;
                        shapes.Disc(at + new Vector3(Mathf.Cos(a), Mathf.Sin(a)) * (f.Event.Amount * (0.4f + 2.2f * t)), 0.17f * (1 - t), Faded(GruntColor, 1 - t), 8);
                    }
            }

            // Where something is about to fall: the only warning there is, and enough to step out of the way
            foreach (var a in battle.Actors)
            {
                if (!a.Alive || a.Casting == null) continue;
                float done = 1 - Mathf.Clamp01(a.CastLeft / Mathf.Max(0.01f, a.Casting.CastTime));
                var c = ColorOf(a.Casting);
                if (a.Casting.Reach == Reach.Area)
                {
                    var at = new Vector3(a.AimX, a.AimY);
                    shapes.Disc(at, a.Casting.Radius, Faded(c, 0.14f), 48);
                    shapes.Disc(at, a.Casting.Radius * done, Faded(c, 0.22f), 48);
                    shapes.Circle(at, a.Casting.Radius, c, 48);
                }
                else shapes.Circle(new Vector3(a.X, a.Y), a.Size + 0.15f + 0.4f * (1 - done), c, 24);
            }

            foreach (var a in battle.Actors)
                if (a.Alive) DrawActor(a);

            foreach (var s in battle.Shots)
            {
                var c = ColorOf(s.Ability);
                Vector3 at = new Vector3(s.X, s.Y), back = new Vector3(s.VX, s.VY).normalized;
                for (int i = 5; i >= 0; i--) shapes.Disc(at - back * (i * 0.2f), 0.26f - i * 0.036f, Faded(c, 0.95f - i * 0.15f), 12);
            }

            foreach (var f in flashes)
            {
                if (f.Event.Note != Note.Bolt) continue;
                Vector3 a = new Vector3(f.Event.X, f.Event.Y), b = new Vector3(f.Event.ToX, f.Event.ToY), side = Vector3.Cross(b - a, Vector3.forward).normalized;
                bool jagged = f.Event.Ability.Reach == Reach.Chain;
                for (int i = 0; i < bolt.Length; i++)
                {
                    float t = i / (bolt.Length - 1f), off = jagged && i > 0 && i < bolt.Length - 1 ? (Mathf.PerlinNoise(i * 3.7f + f.Event.X, Mathf.Floor(f.Age * 25) * 5.3f) - 0.5f) * 1.6f : 0;
                    bolt[i] = Vector3.Lerp(a, b, t) + side * off;
                }
                var c = Faded(ColorOf(f.Event.Ability), 1 - f.Age / 0.45f);
                shapes.ThickPolyline(bolt, 0.3f, Faded(c, c.a * 0.3f));
                shapes.ThickPolyline(bolt, 0.1f, c);
            }
            shapes.Render();
        }

        void DrawActor(Actor a)
        {
            var at = new Vector3(a.X, a.Y);
            var face = new Vector3(a.FaceX, a.FaceY);
            var side = new Vector3(-a.FaceY, a.FaceX);
            var body = a.Role switch { Role.Hero => HeroColor, Role.Grunt => GruntColor, Role.Shaman => ShamanColor, _ => BruteColor };
            shapes.Disc(at + new Vector3(0.08f, -0.12f), a.Size * 1.05f, new Color(0, 0, 0, 0.35f), 24);
            if (a.Tags.Has(Kit.Wet)) shapes.Disc(at, a.Size * 1.4f, Faded(Water, 0.4f), 24);
            if (a.Effects.Exists(e => e.Effect == Kit.Fury)) shapes.Circle(at, a.Size * (1.5f + 0.12f * Mathf.Sin(Time.time * 12)), Gold, 24);
            if (a.Tags.Has(Kit.Untouchable)) body = Faded(body, 0.45f);
            shapes.Disc(at, a.Size, body * 0.55f + new Color(0, 0, 0, body.a), 28);
            shapes.Disc(at, a.Size * 0.82f, body, 28);
            // Two eyes are enough to see where each one looks
            shapes.Disc(at + face * (a.Size * 0.45f) + side * (a.Size * 0.3f), a.Size * 0.16f, Back, 10);
            shapes.Disc(at + face * (a.Size * 0.45f) - side * (a.Size * 0.3f), a.Size * 0.16f, Back, 10);
            if (a.Tags.Has(Kit.Cold)) shapes.Disc(at, a.Size, Faded(Ice, 0.35f), 24);
            if (a.Tags.Has(Kit.Frozen))
            {
                shapes.Disc(at, a.Size * 1.3f, Faded(Ice, 0.6f), 6);
                shapes.Circle(at, a.Size * 1.3f, Color.white, 6);
            }
            foreach (var e in a.Effects)
            {
                if (e.Effect != Kit.Burn) continue;
                for (int i = 0; i < e.Stacks * 2; i++)
                {
                    float t = Mathf.Repeat(Time.time * 1.7f + i * 0.37f, 1), x = Mathf.Sin(i * 2.4f) * a.Size * 0.7f;
                    shapes.Disc(at + new Vector3(x, t * 0.9f), 0.17f * (1 - t), Color.Lerp(Spark, Fire, t), 8);
                }
            }
            if (a.Tags.Has(Kit.Stunned))
                for (int i = 0; i < 3; i++)
                {
                    float t = Time.time * 5 + i * 2.094f;
                    shapes.Disc(at + new Vector3(Mathf.Cos(t) * a.Size, a.Size + 0.25f + Mathf.Sin(t) * 0.12f), 0.09f, Spark, 8);
                }
            float share = a.Health / a[Stat.MaxHealth], wide = a.Size * 2.2f, top = a.Y + a.Size + 0.45f;
            if (share < 1 || a == battle.Hero)
            {
                shapes.FillRect(new Rect(a.X - wide / 2, top, wide, 0.16f), Back);
                shapes.FillRect(new Rect(a.X - wide / 2, top, wide * share, 0.16f), a.Team == 0 ? Good : GruntColor);
            }
        }

        void OnGUI()
        {
            float scale = OverlayScale.Current;
            GUI.depth = 10;
            floating ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = false };
            slotName ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerCenter, wordWrap = true };
            slotKey ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperLeft };
            foreach (var t in texts)
            {
                var p = cam.WorldToScreenPoint(t.At + Vector2.up * (t.Age * 1.3f));
                Label(new Vector2(p.x, Screen.height - p.y), t.Text, Mathf.RoundToInt(t.Size * scale), Faded(t.Color, 1 - t.Age * t.Age));
            }
            DrawSlots(scale);
            if (battle.Over)
            {
                var p = cam.WorldToScreenPoint(new Vector3(0, 2));
                Label(new Vector2(p.x, Screen.height - p.y), battle.Won ? "All waves beaten" : $"Fell in wave {battle.Wave}", Mathf.RoundToInt(40 * scale), Color.white);
            }
            GUI.depth = 0;
            Panel();
        }

        void Label(Vector2 at, string text, int size, Color color)
        {
            floating.fontSize = Mathf.Max(8, size);
            var r = new Rect(at.x - 300, at.y - 40, 600, 80);
            floating.normal.textColor = new Color(0, 0, 0, color.a * 0.8f);
            GUI.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), text, floating);
            floating.normal.textColor = color;
            GUI.Label(r, text, floating);
        }

        void DrawSlots(float scale)
        {
            var hero = battle.Hero;
            float side = 86 * scale, gap = 8 * scale, width = 6 * side + 5 * gap;
            var foot = cam.WorldToScreenPoint(new Vector3(0, -Battle.HalfHeight - 0.9f));
            float x = foot.x - width / 2, y = Mathf.Min(Screen.height - foot.y, Screen.height - side - 24 * scale);
            Bar(new Rect(x, y, width, 7 * scale), hero.Mana / hero[Stat.MaxMana], new Color(0.35f, 0.55f, 1));
            y += 12 * scale;
            slotName.fontSize = Mathf.RoundToInt(13 * scale);
            slotKey.fontSize = Mathf.RoundToInt(12 * scale);
            slotName.normal.textColor = Color.white;
            slotKey.normal.textColor = new Color(0.75f, 0.8f, 0.9f);
            for (int i = 0; i < hero.Abilities.Length; i++)
            {
                var ability = hero.Abilities[i];
                var r = new Rect(x + i * (side + gap), y, side, side);
                bool can = hero.Mana >= ability.Cost && !hero.Tags.HasAny(ability.BlockedBy);
                var c = ColorOf(ability).gamma;
                Fill(r, can ? new Color(c.r * 0.42f, c.g * 0.42f, c.b * 0.42f, 0.95f) : new Color(0.13f, 0.14f, 0.18f, 0.95f));
                Fill(new Rect(r.x, r.y, r.width, 3 * scale), c);
                if (ability.Cooldown > 0) Fill(new Rect(r.x, r.y, r.width, r.height * hero.Cooldowns[i] / ability.Cooldown), new Color(0, 0, 0, 0.6f));
                GUI.Label(new Rect(r.x + 5 * scale, r.y + 5 * scale, r.width, 22 * scale), KeyNames[i], slotKey);
                GUI.Label(new Rect(r.x, r.y, r.width, r.height - 5 * scale), ability.Name, slotName);
            }
            if (refusedFor > 0) Label(new Vector2(foot.x, y - 32 * scale), refused, Mathf.RoundToInt(17 * scale), new Color(1, 0.7f, 0.5f));
        }

        static void Bar(Rect r, float share, Color c)
        {
            Fill(r, new Color(0.1f, 0.11f, 0.15f));
            Fill(new Rect(r.x, r.y, r.width * Mathf.Clamp01(share), r.height), c);
        }

        static void Fill(Rect r, Color c)
        {
            var before = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = before;
        }

        void Panel()
        {
            var hero = battle.Hero;
            PanelGUI.Begin();
            PanelGUI.Title("Abilities and Effects", "Rules made of data");
            alone = PanelGUI.Toggle("The computer plays the hero", alone);
            speed = PanelGUI.Slider("Speed", speed, 0.1f, 2, "0.0 x");
            PanelGUI.Value("Wave", $"{battle.Wave} of {battle.Waves}  ·  {battle.Enemies} left");
            PanelGUI.Value("Health", $"{hero.Health:0} / {hero[Stat.MaxHealth]:0}");

            PanelGUI.Header("Attributes: base, then now");
            Attribute(hero, Stat.Attack, "Attack");
            Attribute(hero, Stat.Armour, "Armour");
            Attribute(hero, Stat.Speed, "Speed");

            PanelGUI.Header("Effects on the hero");
            int shown = 0;
            foreach (var e in hero.Effects)
            {
                PanelGUI.Value(e.Effect.Name + (e.Stacks > 1 ? $" ×{e.Stacks}" : ""), $"{e.Left:0.0} s");
                shown++;
            }
            for (; shown < 2; shown++) PanelGUI.Muted("–");
            PanelGUI.Value("Tags", hero.Tags.Held.Count == 0 ? "none" : string.Join(", ", hero.Tags.Held));

            PanelGUI.Header("What each ability is worth");
            if (trial == null)
            {
                PanelGUI.Muted("Plays 280 whole fights unseen: with every ability, then without each one.");
                if (PanelGUI.Button("Rehearse")) trial = new Trial(40);
            }
            else
            {
                foreach (var row in trial.Rows)
                    PanelGUI.Value(row.Without, row.Fights == 0 ? "–" : $"{100f * row.Wins / row.Fights:0} % won  ·  {row.Waves / row.Fights:0.0} waves");
                if (!trial.Done) PanelGUI.Muted($"Playing: {trial.Share:0 %}");
                else if (PanelGUI.Button("Rehearse again")) trial = new Trial(40);
            }
            PanelGUI.End();
        }

        static void Attribute(Actor a, Stat stat, string name)
        {
            float from = a.Base[(int)stat], now = a[stat];
            PanelGUI.Value(name, $"{from:0.#}   {now:0.#}", now > from + 0.01f ? new Color(0.5f, 0.95f, 0.6f) : now < from - 0.01f ? new Color(1, 0.5f, 0.45f) : (Color?)null);
        }
    }
}

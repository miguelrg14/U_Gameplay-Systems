// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using Gameplay.Shared;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Gameplay.Skills
{
    /// <summary> The skills of a role-playing hero as constellations, over the road where they are earned </summary>
    [DemoScene("SK_Skills")]
    public class SkillsDemo : MonoBehaviour
    {
        static Color C(byte r, byte g, byte b, byte a = 255) => ((Color)new Color32(r, g, b, a)).linear;
        static Color Faded(Color c, float a) { c.a = a; return c; }

        static readonly Color[] Family = { C(240, 120, 90), C(120, 215, 150), C(130, 150, 255) };
        static readonly Color White = C(245, 247, 255), Dim = C(95, 105, 135), Gold = C(255, 214, 110), Dark = C(9, 10, 17), Blood = C(225, 80, 80), Mana = C(85, 130, 250), Leaf = C(95, 205, 120);
        static readonly string[] MeetNames = { "Wolves", "A bandit", "The restless dead", "A guard", "A locked chest", "Wild herbs", "A forge", "A camp" };
        static readonly string[] WayNames = { "Blade", "Bow", "Fire", "Sneak past", "Pick the lock", "Brew", "Work the forge", "Rest", "Walk on" };
        static readonly When[] Situations = { When.Always, When.Unseen, When.Hurt };
        static readonly Stat[] Shown = { Stat.Blade, Stat.Bow, Stat.Fire, Stat.Armour, Stat.Block, Stat.Crit, Stat.Sneak, Stat.Lock, Stat.Heal, Stat.Potion, Stat.Price, Stat.Learning, Stat.SpellCost };
        static readonly string[] ShownNames = { "Blade damage", "Bow damage", "Fire damage", "Armour", "Block", "Critical", "Going unseen", "Opening locks", "Healing", "Potions", "Prices", "Learning", "Spell cost" };

        // Where things are: nine small skies on top, the big one below them, and the road at the foot
        const float Left = -14.2f, Wide = 28.4f, TileY = 10.1f, TileH = 3.4f, SkyY = -4.2f, SkyH = 13.6f, Ground = -10.2f, RoadTop = -4.9f, RoadFoot = -12.4f, HeroX = -5.5f;

        struct Floating { public Vector2 At; public string Text; public float Age; public Color Color; public int Size; }
        struct Spark { public Vector2 At, Speed; public float Age; public Color Color; }

        Hero hero;
        Road road;
        Walker walker;
        Calling calling = Calling.Everything;
        bool alone = true;
        float speed = 2f, clock, walked, nextNews, swing, struck, turned = 1f;
        int seed = 1, situation, explained;
        Skill selected = Skill.Blades;
        Perk hover;
        string code = "", codeSays = "", refused = "";
        float refusedFor;
        readonly List<Floating> texts = new List<Floating>();
        readonly List<Spark> sparks = new List<Spark>();
        readonly float[] lit = new float[Stars.All.Count];
        readonly Vector3[] quad = new Vector3[4];
        readonly Vector3[] many = new Vector3[24];
        ShapeBatch shapes;
        Camera cam;
        GUIStyle label, button;

        void Awake()
        {
            shapes = new ShapeBatch();
            cam = Camera.main;
            if (cam != null)
            {
                if (!cam.TryGetComponent(out Camera2D camera2D)) camera2D = cam.gameObject.AddComponent<Camera2D>();
                camera2D.View = new Rect(-14.6f, -12.8f, 29.2f, 26.8f);
                camera2D.AllowPan = false;
                cam.backgroundColor = new Color32(9, 10, 17, 255);
            }
            // -skCalling N -skMinutes M -skShow SKILL: for pictures
            var args = Environment.GetCommandLineArgs();
            calling = (Calling)Mathf.Clamp(Number(args, "-skCalling", (int)calling), 0, 4);
            Restart();
            int minutes = Number(args, "-skMinutes", 0);
            for (int i = 0; i < minutes * 1200; i++) { walker.Think(road); road.Step(0.05f); road.Moments.Clear(); hero.News.Clear(); }
            selected = (Skill)Mathf.Clamp(Number(args, "-skShow", (int)selected), 0, Stars.Skills - 1);
            for (int i = 0; i < lit.Length; i++) lit[i] = hero.Ranks[i];
        }

        static int Number(string[] args, string flag, int otherwise)
        {
            int at = Array.IndexOf(args, flag);
            return at >= 0 && at + 1 < args.Length && int.TryParse(args[at + 1], out int n) ? n : otherwise;
        }

        void OnDestroy() => shapes?.Dispose();

        void Restart(Hero from = null)
        {
            hero = from ?? new Hero();
            road = new Road(hero, seed++);
            walker = new Walker(calling);
            texts.Clear();
            sparks.Clear();
            walked = 0f;
        }

        // ───────────────────────────── Where the stars are ─────────────────────────────

        static Rect Tile(int s) => new Rect(Left + s * (Wide / Stars.Skills) + 0.08f, TileY, Wide / Stars.Skills - 0.16f, TileH);
        static Vector2 InSky(Perk p) => new Vector2(p.X * 9.6f, SkyY + 1.7f + p.Y * (SkyH - 3.5f));
        static Vector2 InTile(Perk p, Rect r) => new Vector2(r.center.x + p.X * r.width * 0.4f, r.y + 0.95f + p.Y * (r.height - 1.25f));

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            Vector2 mouse = cam.ScreenToWorldPoint(LabInput.MousePosition);
            bool free = !LabInput.MouseOverPanel;
            hover = null;
            if (free)
            {
                float near = 0.9f;
                foreach (var p in Stars.Of(selected))
                {
                    float d = Vector2.Distance(InSky(p), mouse);
                    if (d < near) { near = d; hover = p; }
                }
                if (LabInput.LeftDown)
                    for (int s = 0; s < Stars.Skills; s++) if (Tile(s).Contains(mouse)) Select((Skill)s);
                if (hover != null && LabInput.LeftDown)
                {
                    var why = hero.Check(hover);
                    if (hero.Take(hover)) { alone = false; Burst(InSky(hover), ColorOf(hover.Skill), 26); }
                    else Refuse(why switch { Refusal.NoPoints => "No stars to spend: gain a level", Refusal.Skill => $"Needs {hover.Skill} {hover.Needs[hero.Ranks[hover.Id]]}", Refusal.Path => "Light a star next to it first", _ => "Already at its brightest" });
                }
                else if (hover != null && LabInput.RightDown)
                {
                    if (hero.GiveBack(hover)) alone = false;
                    else if (hero.Ranks[hover.Id] > 0) Refuse("Other stars hang from this one");
                }
            }
            if (LabInput.KeyDown(Key.LeftArrow)) Select((Skill)(((int)selected + Stars.Skills - 1) % Stars.Skills));
            if (LabInput.KeyDown(Key.RightArrow)) Select((Skill)(((int)selected + 1) % Stars.Skills));
            if (LabInput.KeyDown(Key.R)) Restart();
            var ways = Road.Ways(road.Meet);
            for (int i = 0; i < ways.Length; i++) if (LabInput.KeyDown(Key.Digit1 + i)) Go(ways[i]);

            clock += dt * speed;
            for (; clock >= 1f / 60f; clock -= 1f / 60f)
            {
                if (alone) walker.Think(road);
                road.Step(1f / 60f);
                if (road.Ended) walked += 1f / 60f * 14f;
                Listen();
            }
            for (int i = 0; i < lit.Length; i++) lit[i] = Mathf.MoveTowards(lit[i], hero.Ranks[i], dt * 3f);
            swing = Mathf.MoveTowards(swing, 0f, dt * 4f * Mathf.Max(1f, speed * 0.6f));
            struck = Mathf.MoveTowards(struck, 0f, dt * 4f);
            turned = Mathf.MoveTowards(turned, 1f, dt * 2.5f);
            refusedFor -= dt;
            nextNews -= dt;
            for (int i = texts.Count - 1; i >= 0; i--)
            {
                var t = texts[i];
                t.Age += dt * Mathf.Max(1f, speed * 0.5f);
                if (t.Age > 1.1f) texts.RemoveAt(i);
                else texts[i] = t;
            }
            for (int i = sparks.Count - 1; i >= 0; i--)
            {
                var s = sparks[i];
                s.Age += dt;
                s.At += s.Speed * dt;
                s.Speed *= 1f - 2f * dt;
                if (s.Age > 1f) sparks.RemoveAt(i);
                else sparks[i] = s;
            }
            Draw();
        }

        void Select(Skill s)
        {
            if (s == selected) return;
            selected = s;
            turned = 0f;
        }

        void Go(Way way)
        {
            alone = false;
            road.Choose(way);
        }

        void Refuse(string why)
        {
            refused = why;
            refusedFor = 1.8f;
        }

        static Color ColorOf(Skill s) => Family[(int)s / 3];

        void Listen()
        {
            foreach (var m in road.Moments)
            {
                bool bad = m.Text.StartsWith("−") || m.Text == "Beaten" || m.Text == "Seen!";
                if (!m.OnHero) swing = 1f;
                if (m.Text.StartsWith("−")) struck = 1f;
                if (texts.Count > 40) texts.RemoveAt(0);
                texts.Add(new Floating { At = new Vector2((m.OnHero ? HeroX : 5.5f) + UnityEngine.Random.Range(-1.1f, 1.1f), Ground + 3.1f + UnityEngine.Random.value), Text = m.Text, Size = m.Text.EndsWith("!") ? 26 : 19, Color = bad ? new Color(1f, 0.5f, 0.45f) : m.Skill.HasValue ? ColorOf(m.Skill.Value).gamma : new Color(1f, 0.87f, 0.5f) });
            }
            road.Moments.Clear();
            foreach (string n in hero.News)
            {
                bool level = n.StartsWith("Level");
                if (level) Burst(new Vector2(HeroX, Ground + 1.5f), Gold, 40);
                else if (Enum.TryParse(n.Split(' ')[0], out Skill s)) Burst(Tile((int)s).center, ColorOf(s), 8);
                if (level || speed < 3f && nextNews <= 0f)
                {
                    nextNews = 0.5f;
                    texts.Add(new Floating { At = new Vector2(HeroX, Ground + 5.1f), Text = n, Size = level ? 30 : 20, Color = level ? new Color(1f, 0.85f, 0.4f) : Color.white });
                }
            }
            hero.News.Clear();
        }

        void Burst(Vector2 at, Color c, int count)
        {
            if (sparks.Count > 300) return;
            for (int i = 0; i < count; i++) sparks.Add(new Spark { At = at, Speed = UnityEngine.Random.insideUnitCircle * 6f, Color = c });
        }

        // ───────────────────────────── Drawing ─────────────────────────────

        void Draw()
        {
            shapes.Clear();
            DrawSky();
            for (int s = 0; s < Stars.Skills; s++) DrawTile(s);
            DrawRoad();
            foreach (var s in sparks) shapes.Disc(s.At, 0.13f * (1f - s.Age), Faded(s.Color, 1f - s.Age), 8);
            shapes.Render();
        }

        void DrawSky()
        {
            var c = ColorOf(selected);
            float t = Time.time;
            // Clouds of light, then small stars that nobody can reach
            for (int i = 0; i < 9; i++)
            {
                float a = i * 2.4f + (int)selected * 1.3f;
                var at = new Vector2(Mathf.Cos(a) * (2f + i * 0.8f), SkyY + SkyH * 0.5f + Mathf.Sin(a * 1.7f) * 3.6f);
                for (int k = 14; k > 0; k--) shapes.Disc(at, k * (0.25f + 0.02f * i), Faded(Color.Lerp(c, C(40, 45, 120), i % 3 * 0.4f), 0.0035f), 36);
            }
            for (int i = 0; i < 230; i++)
            {
                float x = Mathf.Repeat(Mathf.Sin(i * 127.1f) * 43758.5f, 1f), y = Mathf.Repeat(Mathf.Sin(i * 311.7f) * 24634.6f, 1f), b = Mathf.Repeat(i * 0.618f, 1f);
                shapes.Disc(new Vector2(Left + x * Wide, SkyY + 0.2f + y * (SkyH - 0.4f)), 0.025f + 0.035f * b, Faded(White, (0.12f + 0.35f * b) * (0.7f + 0.3f * Mathf.Sin(t * (1f + b * 2f) + i))), 6);
            }
            float grow = Mathf.SmoothStep(0f, 1f, turned);
            foreach (var p in Stars.Of(selected))
                foreach (var f in p.From)
                {
                    Vector2 a = InSky(f), b = Vector2.Lerp(a, InSky(p), grow), way = (b - a).normalized * 0.5f;
                    bool both = hero.Ranks[p.Id] > 0 && hero.Ranks[f.Id] > 0, next = hero.Ranks[f.Id] > 0;
                    if (both) shapes.ThickLine(a + way, b - way, 0.22f, Faded(c, 0.25f));
                    shapes.ThickLine(a + way, b - way, both ? 0.08f : 0.04f, Faded(both ? White : c, both ? 0.9f : next ? 0.5f : 0.22f));
                    if (both) shapes.Disc(Vector2.Lerp(a + way, b - way, Mathf.Repeat(t * 0.35f + p.Id * 0.3f, 1f)), 0.1f, White, 8);
                }
            foreach (var p in Stars.Of(selected))
            {
                var at = InSky(p);
                float share = lit[p.Id] / p.Ranks, size = 0.34f + 0.2f * share + (p == hover ? 0.08f : 0f);
                bool can = hero.Check(p) == Refusal.None;
                Star(at, size * grow, share, c, can, p.Id);
                // One mark for each rank
                if (p.Ranks > 1)
                    for (int r = 0; r < p.Ranks; r++)
                    {
                        float a = Mathf.PI * 0.5f - (r - (p.Ranks - 1) * 0.5f) * 0.42f;
                        shapes.Disc(at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.98f, 0.085f, r < hero.Ranks[p.Id] ? Gold : Faded(Dim, 0.6f), 8);
                    }
            }
        }

        void Star(Vector2 at, float size, float share, Color c, bool can, int id)
        {
            float beat = 1f + 0.06f * Mathf.Sin(Time.time * 2.3f + id);
            if (share > 0f)
            {
                for (int k = 5; k > 0; k--) shapes.Disc(at, size * k * 0.62f * beat, Faded(c, 0.05f + 0.05f * share), 24);
                Rays(at, size * (1.6f + 1.5f * share) * beat, Faded(Color.Lerp(c, White, 0.5f), 0.85f), 0.13f * size);
                shapes.Disc(at, size * 0.62f, Color.Lerp(c, White, 0.35f + 0.5f * share), 20);
                shapes.Disc(at, size * 0.36f, White, 16);
                return;
            }
            shapes.Disc(at, size * 0.62f, Dark, 20);
            shapes.Circle(at, size * 0.62f, can ? Gold : Faded(c, 0.55f), 20);
            shapes.Disc(at, size * 0.25f, can ? Gold : Faded(c, 0.5f), 12);
            if (can) shapes.Circle(at, size * (0.9f + 0.5f * Mathf.Repeat(Time.time * 0.8f, 1f)), Faded(Gold, 1f - Mathf.Repeat(Time.time * 0.8f, 1f)), 24);
        }

        void Rays(Vector2 at, float length, Color c, float width)
        {
            Shape(c, at + new Vector2(0f, length), at + new Vector2(width, 0f), at - new Vector2(0f, length), at - new Vector2(width, 0f));
            Shape(c, at + new Vector2(length, 0f), at + new Vector2(0f, width), at - new Vector2(length, 0f), at - new Vector2(0f, width));
        }

        void Shape(Color c, Vector2 a, Vector2 b, Vector2 d, Vector2 e)
        {
            quad[0] = a; quad[1] = b; quad[2] = d; quad[3] = e;
            shapes.ConvexPolygon(quad, c);
        }

        void DrawTile(int s)
        {
            var r = Tile(s);
            var c = ColorOf((Skill)s);
            bool mine = s == (int)selected;
            shapes.FillRect(r, mine ? Faded(c, 0.16f) : C(17, 19, 30));
            if (mine) shapes.Rect(r, c);
            foreach (var p in Stars.Of((Skill)s))
            {
                foreach (var f in p.From) shapes.Line(InTile(f, r), InTile(p, r), Faded(c, hero.Ranks[p.Id] > 0 ? 0.9f : 0.25f));
                bool on = hero.Ranks[p.Id] > 0;
                shapes.Disc(InTile(p, r), on ? 0.12f : 0.06f, on ? White : hero.Check(p) == Refusal.None ? Gold : Faded(c, 0.6f), 8);
            }
            float need = Hero.NeedOf(hero.Skills[s]), share = hero.Skills[s] >= Hero.TopSkill ? 1f : hero.SkillXp[s] / need;
            shapes.FillRect(new Rect(r.x, r.y, r.width, 0.12f), Faded(c, 0.2f));
            shapes.FillRect(new Rect(r.x, r.y, r.width * share, 0.12f), c);
        }

        // ───────────────────────────── The road ─────────────────────────────

        void DrawRoad()
        {
            float day = 0.5f + 0.5f * Mathf.Cos(road.Miles * 0.35f);
            Color top = Color.Lerp(C(22, 26, 58), C(58, 88, 140), day), low = Color.Lerp(C(92, 58, 88), C(172, 182, 188), day);
            for (int i = 0; i < 14; i++) shapes.FillRect(new Rect(Left, Mathf.Lerp(RoadTop, Ground, (i + 1) / 14f), Wide, (RoadTop - Ground) / 14f + 0.01f), Color.Lerp(top, low, i / 13f));
            shapes.Disc(new Vector2(8.5f, RoadTop - 1.5f), 0.6f, Color.Lerp(C(225, 230, 250), C(255, 236, 180), day), 24);
            Hills(0.12f, 2.1f, 1.3f, Color.Lerp(C(48, 44, 82), C(104, 128, 158), day), 7.3f);
            Hills(0.3f, 1.1f, 1.1f, Color.Lerp(C(34, 36, 62), C(68, 100, 104), day), 3.1f);
            var grass = Color.Lerp(C(22, 34, 40), C(62, 96, 62), day);
            // Trees behind the road
            for (int i = 0; i < 12; i++)
            {
                float x = Left + Mathf.Repeat(i * 2.63f + Mathf.Sin(i * 5.1f) * 0.8f - walked * 0.6f, Wide), h = 1.5f + 0.5f * Mathf.Sin(i * 2.9f);
                if (x < Left + 0.8f || x > Left + Wide - 0.8f) continue;
                shapes.FillRect(new Rect(x - 0.08f, Ground, 0.16f, h * 0.4f), C(48, 36, 34));
                for (int k = 0; k < 3; k++) Shape(Color.Lerp(grass, Dark, 0.35f - 0.1f * k), new Vector2(x - 0.62f + k * 0.13f, Ground + h * (0.28f + k * 0.24f)), new Vector2(x, Ground + h * (0.72f + k * 0.22f)), new Vector2(x + 0.62f - k * 0.13f, Ground + h * (0.28f + k * 0.24f)), new Vector2(x, Ground + h * (0.28f + k * 0.24f)));
            }
            shapes.FillRect(new Rect(Left, RoadFoot, Wide, Ground - RoadFoot), grass);
            shapes.FillRect(new Rect(Left, Ground - 1.05f, Wide, 0.85f), Color.Lerp(C(58, 50, 52), C(150, 128, 98), day));
            for (int i = 0; i < 22; i++)
            {
                float x = Left + Mathf.Repeat(i * 1.31f - walked, Wide);
                shapes.Disc(new Vector2(x, Ground - 0.4f - 0.45f * Mathf.Repeat(i * 0.37f, 1f)), 0.07f, Color.Lerp(C(40, 36, 40), C(116, 98, 76), day), 6);
            }

            // What is met comes in from the right while walking, and what was dealt with is left behind
            float gone = road.Ended ? Mathf.Clamp01(road.Clock) : 0f, foeX = 5.5f - gone * 14f, come = road.Ended ? 0f : 1f - Mathf.Clamp01(road.Clock / 0.4f);
            foeX += come * 9f;
            if (foeX > Left + 1.5f && foeX < Left + Wide - 1.8f) DrawMeet(new Vector2(foeX, Ground - 0.5f), road.Ended && road.Fight && road.Foe <= 0f);
            bool walking = road.Ended || come > 0f;
            float lunge = road.Doing == Way.Blade && road.Fight && !road.Ended ? 6.8f : 0f;
            reach = Mathf.MoveTowards(reach, lunge, Time.deltaTime * 22f * Mathf.Max(1f, speed * 0.5f));
            DrawHero(new Vector2(HeroX + reach, Ground - 0.5f), walking);
            if (swing > 0f && road.Fight && !road.Ended && road.Doing != Way.Blade && road.Doing != Way.Sneak)
            {
                float u = 1f - swing;
                Vector2 from = new Vector2(HeroX + 1f, Ground + 1.1f), to = new Vector2(5.2f, Ground + 0.7f), at = Vector2.Lerp(from, to, u) + new Vector2(0f, Mathf.Sin(u * Mathf.PI) * 0.9f);
                if (road.Doing == Way.Fire) for (int k = 5; k >= 0; k--) shapes.Disc(at - new Vector2(k * 0.28f, 0f), 0.36f - k * 0.05f, Faded(Color.Lerp(C(255, 235, 150), C(250, 90, 40), k / 5f), 1f - k * 0.15f), 14);
                else { shapes.ThickLine(at - new Vector2(1f, 0f), at, 0.07f, C(225, 205, 160)); shapes.Disc(at, 0.12f, White, 8); }
            }

            // How the hero and the other one are doing
            float life = hero.Value(Stat.Life);
            Bar(new Vector2(HeroX + reach, Ground + 2.65f), 2.4f, road.Life / life, Blood, 0.2f);
            Bar(new Vector2(HeroX + reach, Ground + 2.4f), 2.4f, road.Stamina / hero.Value(Stat.Stamina), Leaf, 0.12f);
            Bar(new Vector2(HeroX + reach, Ground + 2.24f), 2.4f, road.Mana / hero.Value(Stat.Mana), Mana, 0.12f);
            if (road.Fight && !road.Ended && come <= 0f) Bar(new Vector2(5.5f, Ground + 2.5f), 2.4f, road.Foe / road.FoeMost, Blood, 0.2f);
            shapes.Rect(new Rect(Left, RoadFoot, Wide, RoadTop - RoadFoot), C(60, 68, 96));
        }

        float reach;

        void Hills(float follow, float height, float rough, Color c, float key)
        {
            const int Steps = 48;
            float before = 0f;
            for (int i = 0; i <= Steps; i++)
            {
                float x = Left + Wide * i / Steps, w = (x + walked * follow) * 0.35f + key;
                float h = height * (0.55f + 0.3f * Mathf.Sin(w) + 0.15f * rough * Mathf.Sin(w * 2.7f + key));
                if (i > 0)
                {
                    float px = Left + Wide * (i - 1) / Steps;
                    Shape(c, new Vector2(px, Ground), new Vector2(px, Ground + before), new Vector2(x, Ground + h), new Vector2(x, Ground));
                }
                before = h;
            }
        }

        void Bar(Vector2 at, float width, float share, Color c, float height)
        {
            shapes.FillRect(new Rect(at.x - width / 2f, at.y, width, height), Dark);
            shapes.FillRect(new Rect(at.x - width / 2f, at.y, width * Mathf.Clamp01(share), height), c);
        }

        void DrawHero(Vector2 foot, bool walking)
        {
            float step = walking ? Mathf.Sin(walked * 1.8f) : 0f, bob = walking ? Mathf.Abs(step) * 0.08f : 0.03f * Mathf.Sin(Time.time * 2f);
            bool low = road.Doing == Way.Sneak && !road.Ended;
            float h = low ? 0.72f : 1f;
            Color cloak = Color.Lerp(ColorOf(Best()), Dark, 0.35f), skin = C(228, 180, 146), body = struck > 0f ? Color.Lerp(cloak, Blood, struck) : cloak;
            if (low) body = Faded(body, 0.6f);
            shapes.Disc(foot + new Vector2(0f, -0.03f), 0.1f, Dark, 8);
            shapes.ThickLine(foot + new Vector2(step * 0.35f, 0f), foot + new Vector2(0f, 0.75f * h), 0.2f, C(52, 48, 62));
            shapes.ThickLine(foot + new Vector2(-step * 0.35f, 0f), foot + new Vector2(0f, 0.75f * h), 0.2f, C(70, 64, 80));
            Shape(body, foot + new Vector2(-0.55f - 0.12f * Mathf.Abs(step), 0.42f), foot + new Vector2(-0.24f, 1.55f * h + bob), foot + new Vector2(0.24f, 1.55f * h + bob), foot + new Vector2(0.38f, 0.5f));
            var head = foot + new Vector2(0.05f, 1.82f * h + bob);
            shapes.Disc(head, 0.29f, body, 18);
            shapes.Disc(head + new Vector2(0.08f, -0.02f), 0.2f, skin, 16);
            // In the hand, whatever they are using
            float turn = Mathf.Lerp(-0.4f, 1.1f, Mathf.Sin(swing * Mathf.PI));
            Vector2 hand = foot + new Vector2(0.5f + 0.2f * swing, 1.05f * h + bob), up = new Vector2(Mathf.Sin(turn), Mathf.Cos(turn));
            shapes.ThickLine(foot + new Vector2(0.1f, 1.35f * h + bob), hand, 0.15f, skin);
            var way = road.Doing;
            if (way == Way.Bow)
            {
                for (int i = 0; i < 9; i++) many[i] = hand + new Vector2(0.38f * Mathf.Cos((i - 4) * 0.28f) - 0.2f, 0.85f * Mathf.Sin((i - 4) * 0.28f));
                for (int i = 0; i < 8; i++) shapes.ThickLine(many[i], many[i + 1], 0.07f, C(170, 118, 66));
                shapes.Line(many[0], many[8], White);
            }
            else if (way == Way.Fire) { shapes.Disc(hand, 0.24f + 0.05f * Mathf.Sin(Time.time * 17f), C(250, 110, 40), 14); shapes.Disc(hand, 0.13f, C(255, 235, 160), 10); }
            else if (way == Way.Forge) { shapes.ThickLine(hand - up * 0.2f, hand + up * 0.7f, 0.09f, C(150, 105, 65)); shapes.ThickLine(hand + up * 0.7f - Side(up) * 0.25f, hand + up * 0.7f + Side(up) * 0.25f, 0.24f, C(150, 156, 170)); }
            else
            {
                shapes.ThickLine(hand + up * 0.1f, hand + up * 1.15f, 0.11f, C(212, 220, 235));
                shapes.ThickLine(hand + up * 0.12f - Side(up) * 0.2f, hand + up * 0.12f + Side(up) * 0.2f, 0.08f, Gold);
            }
            if (hero.Skills[(int)Skill.Shields] >= 25)
            {
                var at = foot + new Vector2(-0.28f, 1.02f * h + bob);
                shapes.Disc(at, 0.36f, C(120, 84, 58), 18);
                shapes.Disc(at, 0.13f, C(190, 196, 210), 12);
            }
        }

        static Vector2 Side(Vector2 v) => new Vector2(v.y, -v.x);

        Skill Best()
        {
            int best = 0;
            for (int s = 1; s < Stars.Skills; s++) if (hero.Skills[s] > hero.Skills[best]) best = s;
            return (Skill)best;
        }

        void DrawMeet(Vector2 foot, bool fallen)
        {
            float t = Time.time, hurt = road.Ended ? 0f : swing * 0.12f;
            foot.x += hurt;
            switch (road.Meet)
            {
                case Meet.Wolves:
                    for (int i = 0; i < 2; i++)
                    {
                        var at = foot + new Vector2(i * 1.25f - 0.3f, i * 0.12f);
                        Color fur = i == 0 ? C(112, 116, 132) : C(82, 84, 98);
                        float y = fallen ? 0.16f : 0.55f + 0.03f * Mathf.Sin(t * 4f + i);
                        if (!fallen) for (int k = 0; k < 4; k++) shapes.ThickLine(at + new Vector2(-0.45f + k * 0.3f, 0f), at + new Vector2(-0.4f + k * 0.27f, y), 0.11f, Color.Lerp(fur, Dark, 0.3f));
                        shapes.ThickLine(at + new Vector2(-0.5f, y), at + new Vector2(0.5f, y), 0.42f, fur);
                        shapes.ThickLine(at + new Vector2(0.5f, y), at + new Vector2(0.95f, y + 0.3f), 0.13f, fur);
                        shapes.Disc(at + new Vector2(-0.62f, y + 0.2f), 0.25f, fur, 14);
                        shapes.ThickLine(at + new Vector2(-0.7f, y + 0.14f), at + new Vector2(-1f, y + 0.08f), 0.16f, fur);
                        Shape(fur, at + new Vector2(-0.68f, y + 0.36f), at + new Vector2(-0.6f, y + 0.66f), at + new Vector2(-0.45f, y + 0.38f), at + new Vector2(-0.55f, y + 0.3f));
                        if (!fallen) shapes.Disc(at + new Vector2(-0.72f, y + 0.25f), 0.045f, Gold, 6);
                    }
                    break;
                case Meet.Chest:
                {
                    bool open = road.Ended && road.Doing == Way.Open;
                    shapes.FillRect(new Rect(foot.x - 0.8f, foot.y, 1.6f, 0.75f), C(126, 82, 48));
                    if (open) shapes.Disc(foot + new Vector2(0f, 0.8f), 0.5f, Gold, 16);
                    shapes.FillRect(new Rect(foot.x - 0.85f, foot.y + (open ? 1.2f : 0.75f), 1.7f, 0.38f), C(150, 100, 58));
                    shapes.FillRect(new Rect(foot.x - 0.85f, foot.y + 0.66f, 1.7f, 0.1f), C(200, 170, 90));
                    shapes.FillRect(new Rect(foot.x - 0.15f, foot.y + 0.5f, 0.3f, 0.36f), Gold);
                    shapes.Disc(foot + new Vector2(0f, 0.7f), 0.06f, Dark, 8);
                    break;
                }
                case Meet.Herbs:
                    for (int i = 0; i < 7; i++)
                    {
                        float x = (i - 3) * 0.27f, h = 0.5f + 0.35f * Mathf.Sin(i * 2.2f + 1f), lean = 0.08f * Mathf.Sin(t * 1.5f + i);
                        shapes.ThickLine(foot + new Vector2(x, 0f), foot + new Vector2(x + lean, 0.5f + h), 0.07f, C(74, 150, 82));
                        shapes.Disc(foot + new Vector2(x + lean, 0.55f + h), 0.14f, i % 3 == 0 ? C(235, 130, 175) : i % 3 == 1 ? C(250, 220, 120) : C(160, 140, 245), 10);
                    }
                    break;
                case Meet.Forge:
                    shapes.FillRect(new Rect(foot.x + 0.7f, foot.y, 1.2f, 1.7f), C(92, 88, 98));
                    shapes.FillRect(new Rect(foot.x + 1.1f, foot.y + 1.7f, 0.45f, 0.9f), C(74, 70, 80));
                    shapes.Disc(foot + new Vector2(1.3f, 0.55f), 0.4f + 0.03f * Mathf.Sin(t * 13f), C(250, 120, 45), 18);
                    shapes.Disc(foot + new Vector2(1.3f, 0.45f), 0.22f, C(255, 228, 140), 14);
                    shapes.FillRect(new Rect(foot.x - 0.35f, foot.y, 0.5f, 0.5f), C(62, 64, 74));
                    shapes.FillRect(new Rect(foot.x - 0.8f, foot.y + 0.5f, 1.3f, 0.32f), C(128, 134, 150));
                    break;
                case Meet.Camp:
                    Shape(C(168, 122, 84), foot + new Vector2(0.2f, 0f), foot + new Vector2(1.3f, 1.7f), foot + new Vector2(2.4f, 0f), foot + new Vector2(1.3f, 0f));
                    Shape(C(58, 44, 46), foot + new Vector2(1f, 0f), foot + new Vector2(1.3f, 1.2f), foot + new Vector2(1.6f, 0f), foot + new Vector2(1.3f, 0f));
                    shapes.ThickLine(foot + new Vector2(-1.1f, 0.05f), foot + new Vector2(-0.3f, 0.2f), 0.13f, C(96, 66, 46));
                    shapes.ThickLine(foot + new Vector2(-1.1f, 0.2f), foot + new Vector2(-0.3f, 0.05f), 0.13f, C(80, 54, 40));
                    for (int i = 0; i < 6; i++)
                    {
                        float u = Mathf.Repeat(t * 1.3f + i * 0.17f, 1f);
                        shapes.Disc(foot + new Vector2(-0.7f + Mathf.Sin(i * 2.6f) * 0.2f * (1f - u), 0.2f + u * 0.95f), 0.24f * (1f - u), Color.Lerp(C(255, 226, 130), C(240, 80, 40), u), 10);
                    }
                    break;
                default:
                {
                    Color body = road.Meet == Meet.Dead ? C(206, 204, 186) : road.Meet == Meet.Guard ? C(150, 158, 178) : C(132, 72, 66), skin = road.Meet == Meet.Dead ? C(226, 224, 206) : C(210, 160, 128);
                    if (fallen)
                    {
                        shapes.ThickLine(foot + new Vector2(-0.6f, 0.2f), foot + new Vector2(0.6f, 0.2f), 0.4f, body);
                        shapes.Disc(foot + new Vector2(0.85f, 0.2f), 0.24f, skin, 16);
                        break;
                    }
                    float bob = 0.03f * Mathf.Sin(t * 2.6f);
                    shapes.ThickLine(foot + new Vector2(-0.2f, 0f), foot + new Vector2(0f, 0.75f), 0.2f, Color.Lerp(body, Dark, 0.5f));
                    shapes.ThickLine(foot + new Vector2(0.2f, 0f), foot + new Vector2(0f, 0.75f), 0.2f, Color.Lerp(body, Dark, 0.4f));
                    if (road.Meet == Meet.Dead)
                    {
                        shapes.ThickLine(foot + new Vector2(0f, 0.7f), foot + new Vector2(0f, 1.6f + bob), 0.1f, body);
                        for (int i = 0; i < 3; i++) shapes.ThickLine(foot + new Vector2(-0.28f, 1f + i * 0.2f + bob), foot + new Vector2(0.28f, 1f + i * 0.2f + bob), 0.09f, body);
                    }
                    else Shape(body, foot + new Vector2(-0.36f, 0.6f), foot + new Vector2(-0.32f, 1.55f + bob), foot + new Vector2(0.32f, 1.55f + bob), foot + new Vector2(0.36f, 0.6f));
                    shapes.Disc(foot + new Vector2(-0.03f, 1.84f + bob), 0.25f, skin, 16);
                    if (road.Meet == Meet.Dead) { shapes.Disc(foot + new Vector2(-0.12f, 1.86f + bob), 0.06f, C(90, 220, 255), 8); shapes.Disc(foot + new Vector2(0.06f, 1.86f + bob), 0.06f, C(90, 220, 255), 8); }
                    if (road.Meet == Meet.Guard) { shapes.FillRect(new Rect(foot.x - 0.3f, foot.y + 1.9f + bob, 0.56f, 0.24f), C(178, 186, 206)); shapes.ThickLine(foot + new Vector2(-0.55f, 0.1f), foot + new Vector2(-0.55f, 2.5f), 0.08f, C(150, 110, 70)); Shape(C(220, 226, 240), foot + new Vector2(-0.68f, 2.45f), foot + new Vector2(-0.55f, 2.9f), foot + new Vector2(-0.42f, 2.45f), foot + new Vector2(-0.55f, 2.38f)); }
                    else shapes.ThickLine(foot + new Vector2(-0.45f, 1f + bob), foot + new Vector2(-0.95f, 1.75f + bob), 0.1f, road.Meet == Meet.Dead ? C(140, 118, 96) : C(205, 212, 226));
                    shapes.ThickLine(foot + new Vector2(-0.1f, 1.35f + bob), foot + new Vector2(-0.5f, 1.02f + bob), 0.13f, skin);
                    break;
                }
            }
        }

        // ───────────────────────────── Words ─────────────────────────────

        Vector2 OnScreen(Vector2 world)
        {
            var p = cam.WorldToScreenPoint(world);
            return new Vector2(p.x, Screen.height - p.y);
        }

        void Write(Vector2 at, string text, float size, Color color, TextAnchor anchor = TextAnchor.MiddleCenter, float wide = 600f)
        {
            float scale = OverlayScale.Current;
            // Letters are darkened on their way to the screen in linear space
            float a = color.a;
            color = color.gamma;
            color.a = a;
            label.fontSize = Mathf.Max(8, Mathf.RoundToInt(size * scale));
            label.alignment = anchor;
            wide *= scale;
            var r = new Rect(anchor == TextAnchor.MiddleLeft ? at.x : at.x - wide / 2f, at.y - 50f * scale, wide, 100f * scale);
            label.normal.textColor = new Color(0f, 0f, 0f, color.a * 0.75f);
            GUI.Label(new Rect(r.x + 1.3f, r.y + 1.3f, r.width, r.height), text, label);
            label.normal.textColor = color;
            GUI.Label(r, text, label);
        }

        void OnGUI()
        {
            float scale = OverlayScale.Current;
            GUI.depth = 10;
            label ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, wordWrap = true };
            button ??= new GUIStyle(GUI.skin.button);
            button.fontSize = Mathf.RoundToInt(16f * scale);
            for (int s = 0; s < Stars.Skills; s++)
            {
                var r = Tile(s);
                bool mine = s == (int)selected;
                Write(OnScreen(new Vector2(r.center.x, r.y + 0.5f)), $"{(Skill)s} {hero.Skills[s]}{(hero.Reborn[s] > 0 ? "*" : "")}", 14.5f, mine ? Color.white : new Color(0.72f, 0.76f, 0.86f));
            }
            var c = ColorOf(selected).gamma;
            Write(OnScreen(new Vector2(Left + 0.5f, SkyY + SkyH - 0.9f)), selected.ToString(), 34f, c, TextAnchor.MiddleLeft);
            Write(OnScreen(new Vector2(Left + 0.5f, SkyY + SkyH - 2f)), $"{Stars.Families[(int)selected / 3]}  ·  level {hero.Skills[(int)selected]}", 17f, new Color(0.7f, 0.75f, 0.86f), TextAnchor.MiddleLeft);
            Write(OnScreen(new Vector2(Left + Wide - 3.6f, SkyY + SkyH - 1.1f)), hero.Points == 1 ? "1 star to spend" : $"{hero.Points} stars to spend", 20f, hero.Points > 0 ? new Color(1f, 0.85f, 0.42f) : new Color(0.55f, 0.6f, 0.7f), wide: 320f);
            foreach (var p in Stars.Of(selected))
            {
                bool on = hero.Ranks[p.Id] > 0;
                Write(OnScreen(InSky(p) - new Vector2(0f, 0.98f)), p.Name, 15f, on ? Color.white : hero.Check(p) == Refusal.None ? new Color(1f, 0.87f, 0.5f) : new Color(0.6f, 0.65f, 0.76f));
            }
            foreach (var t in texts) Write(OnScreen(t.At + Vector2.up * (t.Age * 1.1f)), t.Text, t.Size, new Color(t.Color.r, t.Color.g, t.Color.b, 1f - t.Age * t.Age * 0.8f));

            Write(OnScreen(new Vector2(Left + 0.5f, RoadTop - 0.6f)), $"Mile {road.Miles + 1}", 20f, Color.white, TextAnchor.MiddleLeft);
            Write(OnScreen(new Vector2(0f, RoadTop - 0.6f)), MeetNames[(int)road.Meet] + (road.Fight || road.Meet == Meet.Chest ? $"  ·  level {road.FoeLevel}" : ""), 20f, Color.white);
            Write(OnScreen(new Vector2(Left + Wide - 3.4f, RoadTop - 0.6f)), $"{road.Gold} gold  ·  {road.Potions} potions", 17f, new Color(1f, 0.88f, 0.55f), wide: 300f);
            if (!alone && !road.Ended && road.Doing == null) DrawWays(scale);
            if (refusedFor > 0f) Write(OnScreen(new Vector2(0f, SkyY + 0.45f)), refused, 19f, new Color(1f, 0.68f, 0.5f));
            if (hover != null) Tooltip(scale);
            GUI.depth = 0;
            Panel();
        }

        void DrawWays(float scale)
        {
            var ways = Road.Ways(road.Meet);
            float w = 158f * scale, gap = 8f * scale;
            var at = OnScreen(new Vector2(0f, RoadFoot + 1.05f));
            float x = at.x - (ways.Length * w + (ways.Length - 1) * gap) / 2f;
            for (int i = 0; i < ways.Length; i++)
            {
                string chance = ways[i] == Way.Sneak || ways[i] == Way.Open ? $"  {road.Chance(ways[i]) * 100f:0} %" : "";
                if (GUI.Button(new Rect(x + i * (w + gap), at.y - 17f * scale, w, 34f * scale), $"{i + 1}  {WayNames[(int)ways[i]]}{chance}", button)) Go(ways[i]);
            }
        }

        void Tooltip(float scale)
        {
            int rank = hero.Ranks[hover.Id];
            var lines = new List<string>();
            foreach (var b in hover.EachRank) lines.Add(b.ToString());
            string needs = rank >= hover.Ranks ? "All its ranks are lit" : $"Next: {hover.Skill} {hover.Needs[rank]}";
            var at = OnScreen(InSky(hover));
            float w = 290f * scale, h = (62f + 24f * lines.Count + 24f) * scale;
            var r = new Rect(at.x + 34f * scale, at.y - h / 2f, w, h);
            if (r.xMax > Screen.width - PanelGUI.ScreenWidth) r.x = at.x - w - 34f * scale;
            LabSkin.DrawRounded(r, 8f * scale, new Color(0.06f, 0.07f, 0.11f, 0.96f));
            float x = r.x + 14f * scale, y = r.y + 22f * scale;
            Write(new Vector2(x, y), hover.Name, 19f, Color.white, TextAnchor.MiddleLeft);
            y += 26f * scale;
            foreach (string l in lines) { Write(new Vector2(x, y), l + (hover.Ranks > 1 ? " each" : ""), 15f, ColorOf(hover.Skill).gamma, TextAnchor.MiddleLeft); y += 24f * scale; }
            Write(new Vector2(x, y), $"{rank} of {hover.Ranks}  ·  {needs}", 14f, new Color(0.66f, 0.71f, 0.82f), TextAnchor.MiddleLeft);
        }

        void Panel()
        {
            PanelGUI.Begin();
            PanelGUI.Title("Skills and Stars", "Better at what you do");
            alone = PanelGUI.Toggle("The computer walks the road", alone);
            var next = PanelGUI.Toolbar(calling, new[] { "Warrior", "Ranger", "Mage", "Thief", "All" });
            if (next != calling) { calling = next; Restart(); }
            speed = PanelGUI.Slider("Speed", speed, 0.5f, 12f, "0.0 x");

            PanelGUI.Header($"Level {hero.Level}");
            float need = Hero.NeedToRise(hero.Level);
            PanelGUI.Value("To the next one", $"{hero.LevelXp:0} of {need:0}");
            var bar = PanelGUI.Reserve(8f);
            Fill(bar, new Color(0.14f, 0.16f, 0.22f));
            Fill(new Rect(bar.x, bar.y, bar.width * hero.LevelXp / need, bar.height), new Color(1f, 0.8f, 0.36f));
            if (hero.Unplaced > 0 && !alone)
            {
                PanelGUI.Muted($"{hero.Unplaced} to place: +10 to");
                int grow = PanelGUI.Toolbar(-1, new[] { "Life", "Stamina", "Mana" });
                if (grow >= 0) hero.Grow(grow);
            }
            PanelGUI.Value("Life · stamina · mana", $"{hero.Value(Stat.Life):0} · {hero.Value(Stat.Stamina):0} · {hero.Value(Stat.Mana):0}");
            if (hero.Skills[(int)selected] >= Hero.TopSkill && PanelGUI.Button($"{selected}: start over and earn it again")) { hero.StartOver(selected); alone = false; }

            PanelGUI.Header("The sheet, in this situation");
            situation = PanelGUI.Toolbar(situation, new[] { "Plain", "Unseen", "Hurt" });
            for (int i = 0; i < Shown.Length; i++)
            {
                float v = hero.Value(Shown[i], Situations[situation]), plain = Hero.BaseOf(Shown[i]);
                bool share = Shown[i] == Stat.Block || Shown[i] == Stat.Crit || Shown[i] >= Stat.Price || Shown[i] == Stat.Sneak || Shown[i] == Stat.Lock;
                PanelGUI.Value(ShownNames[i], share ? $"{v * 100f:0} %" : $"{v:0.0}", v > plain * 1.001f && Shown[i] != Stat.SpellCost || v < plain * 0.999f && Shown[i] == Stat.SpellCost ? new Color(0.55f, 0.92f, 0.65f) : (Color?)null);
            }

            PanelGUI.Header("Where a number comes from");
            explained = PanelGUI.Toolbar(explained, new[] { "Blade", "Bow", "Fire", "Armour" });
            var stat = Shown[explained];
            string sum = $"{Hero.BaseOf(stat):0} to begin with";
            foreach (var s in hero.Sources(stat))
            {
                if (s.Bonus.When != When.Always && s.Bonus.When != Situations[situation]) continue;
                sum += s.Bonus.Op == Op.Percent ? $"\n+{s.Bonus.Amount * s.Times * 100f:0} %  {s.From}" : $"\n+{s.Bonus.Amount * s.Times:0}  {s.From}";
            }
            PanelGUI.Muted(sum);

            PanelGUI.Header("This hero in one line");
            if (PanelGUI.Button("Write it")) { code = hero.Code(); codeSays = ""; }
            code = GUILayout.TextField(code, 80);
            if (code.Length > 0 && PanelGUI.Button("Read it"))
            {
                var h = Hero.FromCode(code);
                codeSays = h == null ? "Not a hero the rules allow" : $"Level {h.Level}, {h.Spent} stars lit";
                if (h != null) { alone = false; Restart(h); }
            }
            if (codeSays.Length > 0) PanelGUI.Muted(codeSays);
            PanelGUI.End();
        }

        static void Fill(Rect r, Color c)
        {
            var before = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = before;
        }
    }
}

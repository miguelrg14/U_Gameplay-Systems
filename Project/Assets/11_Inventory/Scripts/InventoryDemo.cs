// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using Gameplay.Shared;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Gameplay.Inventory
{
    /// <summary> A chest, a bag where things have a shape, and what can be made with what there is </summary>
    [DemoScene("IV_Inventory")]
    public class InventoryDemo : MonoBehaviour
    {
        static Color C(byte r, byte g, byte b) => ((Color)new Color32(r, g, b, 255)).linear;
        static Color Faded(Color c, float a) { c.a = a; return c; }
        static readonly Color Back = C(33, 29, 34), Cell = C(47, 42, 49), CellEdge = C(66, 59, 67), Frame = C(120, 88, 58), FrameDark = C(78, 56, 40), Good = C(110, 215, 130), Bad = C(235, 85, 85), Swap = C(250, 205, 95);
        static readonly Color[] Rare = { C(92, 90, 104), C(70, 135, 95), C(66, 110, 190), C(205, 135, 45) };
        static readonly Color[] RareText = { new Color(0.87f, 0.88f, 0.93f), new Color(0.5f, 0.88f, 0.6f), new Color(0.5f, 0.72f, 1f), new Color(1f, 0.74f, 0.35f) };
        static readonly string[] RareNames = { "Common", "Fine", "Rare", "Fabled" };

        const float Size = 1.62f, Top = 11.6f, ChestX = -14f, BagX = -2.2f;
        const float TileW = 4.55f, TileH = 4.55f, TilesTop = -3.4f;

        readonly Bag chest = new Bag(6, 8), bag = new Bag(10, 8);
        Chests chests = new Chests(7);
        ShapeBatch shapes; Icons icons; Camera cam;
        Item hand; Bag cameFrom; bool dragged; Vector2 pressed;
        bool alone = true; float speed = 1f, next, idle;
        int opened, sold, coins, made; float message; string said = "";
        readonly int[] seen = new int[4];
        readonly float[] flash = new float[Goods.Recipes.Length];
        int[] plain, patient; double plainRate, patientRate; int plainLongest, patientLongest;
        int hoverTile = -1; Item hover;

        void Awake()
        {
            shapes = new ShapeBatch(); icons = new Icons(shapes);
            cam = Camera.main;
            if (cam != null)
            {
                if (!cam.TryGetComponent(out Camera2D view)) view = cam.gameObject.AddComponent<Camera2D>();
                view.View = new Rect(-14.6f, -12.9f, 29.2f, 26.6f); view.AllowPan = false;
                cam.backgroundColor = new Color32(20, 18, 23, 255);
            }
            Measure();
            Restart();
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-ivLater") >= 0) { for (int i = 0; i < 160; i++) Step(); foreach (var i in bag.Items) i.Placed = false; foreach (var i in chest.Items) i.Placed = false; }
        }

        void OnDestroy() => shapes?.Dispose();

        void Restart()
        {
            chest.Restore(new (Item, int, int, int, int)[0]); bag.Restore(new (Item, int, int, int, int)[0]);
            hand = null; opened = sold = coins = made = 0; Array.Clear(seen, 0, 4);
            foreach (var i in new[] { new Item(Goods.Bread, 2), new Item(Goods.Stick, 4), new Item(Goods.Ore, 5) }) bag.Add(i);
            Open();
        }

        void Measure()
        {
            plain = Chests.Waits(false, 200000, 10, 16, 3, out plainRate, out plainLongest);
            patient = Chests.Waits(true, 200000, 10, 16, 3, out patientRate, out patientLongest);
        }

        void Say(string text) { said = text; message = 2.4f; }

        void Open()
        {
            foreach (var i in chest.Items) { coins += i.Total; sold += i.Count; }
            chest.Restore(new (Item, int, int, int, int)[0]);
            chests.Open(chest); opened++;
            foreach (var i in chest.Items) if (i.Kind.Gear) seen[(int)i.Rarity]++;
        }

        void Sell(Item item, Bag from) { from?.Take(item); coins += item.Total; sold += item.Count; }

        bool Craft(int r)
        {
            var missing = new Dictionary<Kind, int>();
            var plan = bag.Plan(Goods.Recipes[r], missing);
            if (plan == null) { string s = "Missing:"; foreach (var m in missing) s += $" {m.Value} {m.Key.Name.ToLower()}"; Say(s); return false; }
            var item = bag.Craft(Goods.Recipes[r]);
            if (item == null) { Say("There is no room for it"); return false; }
            // Made by hand, so never below fine
            if (item.Kind.Gear) { Goods.Mark(item, made % 4 == 3 ? Rarity.Rare : Rarity.Fine, new System.Random(made * 31 + 5)); }
            item.Seen = TileCentre(r) + new Vector2(-1f, 1f); item.Placed = true;
            made++; flash[r] = 1f;
            Say(plan.Count > 1 ? $"{item.Name}, in {plan.Count} steps" : item.Name);
            return true;
        }

        // ───────────────────────────── Playing by itself ─────────────────────────────

        void Step()
        {
            if (chest.Items.Count == 0) { Open(); return; }
            var item = chest.Items[0];
            foreach (var i in chest.Items) if (i.Total > item.Total) item = i;
            chest.Take(item);
            if (bag.Add(item)) return;
            if (bag.Sort() && bag.Add(item)) { Say("Tidied: now it fits"); return; }
            // Something worth more than what goes in it
            for (int r = Goods.Recipes.Length - 1; r >= 0; r--)
                if (bag.Plan(Goods.Recipes[r]) != null && Craft(r)) { Return(item); return; }
            Item worst = null;
            foreach (var i in bag.Items) if (worst == null || i.Total / (float)i.Kind.Area < worst.Total / (float)worst.Kind.Area) worst = i;
            if (worst != null && worst.Total / (float)worst.Kind.Area < item.Total / (float)item.Kind.Area) { Say($"Sold: {worst.Name}"); Sell(worst, bag); Return(item); }
            else { Say($"Not worth the room: {item.Name}"); Sell(item, null); }
        }

        void Return(Item item) { if (!chest.Add(item) && !bag.Add(item)) Sell(item, null); }

        // ───────────────────────────── By hand ─────────────────────────────

        static Vector2 Corner(Bag b, Bag bag) => new Vector2(b == bag ? BagX : ChestX, Top);
        Vector2 Corner(Bag b) => Corner(b, bag);
        Vector2 TileCentre(int r) => new Vector2(-14f + TileW * (r % 6) + TileW * 0.5f + (r >= 6 ? TileW * 0.5f : 0f), TilesTop - TileH * (r / 6) - TileH * 0.5f);

        bool Under(Vector2 m, out Bag b, out int x, out int y)
        {
            foreach (var t in new[] { chest, bag })
            {
                Vector2 c = Corner(t); x = Mathf.FloorToInt((m.x - c.x) / Size); y = Mathf.FloorToInt((c.y - m.y) / Size);
                if (x >= 0 && y >= 0 && x < t.W && y < t.H) { b = t; return true; }
            }
            b = null; x = y = 0; return false;
        }

        /// <summary> The cell where the corner of what the hand holds would go </summary>
        (int x, int y) Target(Bag b, Vector2 m)
        {
            Vector2 c = Corner(b); Vector2Int s = hand.Kind.Size[hand.Turn];
            return (Mathf.RoundToInt((m.x - c.x) / Size - s.x * 0.5f), Mathf.RoundToInt((c.y - m.y) / Size - s.y * 0.5f));
        }

        void Turn() { if (hand != null) hand.Turn = (hand.Turn + 1) % 4; }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            Vector2 m = cam.ScreenToWorldPoint(LabInput.MousePosition);
            bool free = !LabInput.MouseOverPanel && LabInput.MousePosition.x > PanelGUI.LeftInset;
            bool ctrl = LabInput.KeyHeld(Key.LeftCtrl) || LabInput.KeyHeld(Key.RightCtrl);
            hover = null; hoverTile = -1;
            if (free) ByHand(m, ctrl);
            if (LabInput.KeyDown(Key.R) || hand != null && LabInput.RightDown) Turn();
            if (LabInput.KeyDown(Key.T)) Tidy();
            if (LabInput.KeyDown(Key.N)) Open();
            if (LabInput.KeyDown(Key.P)) alone = !alone;
            if (LabInput.KeyDown(Key.X)) { if (hand != null) { Sell(hand, null); hand = null; } else if (hover != null) { Sell(hover, chest.Items.Contains(hover) ? chest : bag); hover = null; } }
            idle += dt; if (hand != null) idle = 0f;
            if (alone && idle > 1.5f) { next -= dt * speed; if (next <= 0f) { Step(); next = 0.55f; } }
            message -= dt;
            for (int i = 0; i < flash.Length; i++) flash[i] = Mathf.Max(0f, flash[i] - dt * 1.5f);
            Draw(m, dt);
        }

        void Tidy() { int before = bag.Gap(); bool better = bag.Sort(60); Say(better ? $"Biggest gap: {before} cells before, {bag.Gap()} now" : "It cannot find anything better"); idle = 0f; }

        void ByHand(Vector2 m, bool ctrl)
        {
            if (hand == null)
            {
                if (Under(m, out var b, out int x, out int y)) hover = b.At(x, y);
                for (int r = 0; r < Goods.Recipes.Length; r++) { Vector2 d = m - TileCentre(r); if (Mathf.Abs(d.x) < TileW * 0.47f && Mathf.Abs(d.y) < TileH * 0.47f) hoverTile = r; }
                if (LabInput.LeftDown)
                {
                    idle = 0f;
                    if (hoverTile >= 0) Craft(hoverTile);
                    if (hover == null) return;
                    if (LabInput.Shift)
                    {
                        // Straight to the other side
                        Bag other = b == bag ? chest : bag; var was = b.Remember(); var item = hover;
                        b.Take(item);
                        if (!other.Add(item)) { int left = item.Count; b.Restore(was); item.Count = left; Say("There is no room there"); }
                        hover = null; return;
                    }
                    if (ctrl) { hand = b.Split(hover); if (hand != null) cameFrom = b; dragged = false; pressed = m; return; }
                    hand = hover; cameFrom = b; b.Take(hand); dragged = false; pressed = m; hover = null;
                }
                return;
            }
            if ((m - pressed).magnitude > Size * 0.6f && LabInput.LeftHeld) dragged = true;
            // Both click to take and click to leave, and dragging, work
            if (LabInput.LeftDown || LabInput.LeftUp && dragged)
            {
                dragged = false; pressed = m;
                if (!Under(m, out var b, out _, out _)) { if (LabInput.LeftDown) Say("X sells what you hold"); return; }
                var (x, y) = Target(b, m);
                var what = b.Place(ref hand, x, y);
                if (what == Put.No) Say("It does not fit there");
            }
        }

        // ───────────────────────────── Drawing ─────────────────────────────

        void Draw(Vector2 m, float dt)
        {
            shapes.Clear();
            DrawBag(chest, dt); DrawBag(bag, dt);
            DrawTiles();
            if (hand != null)
            {
                Vector2Int s = hand.Kind.Size[hand.Turn];
                if (Under(m, out var b, out _, out _))
                {
                    var (x, y) = Target(b, m);
                    var what = b.Would(hand, x, y, out _);
                    Color c = what == Put.No ? Bad : what == Put.Placed ? Good : Swap;
                    foreach (var q in hand.Kind.Cells[hand.Turn]) if (x + q.x >= 0 && y + q.y >= 0 && x + q.x < b.W && y + q.y < b.H) shapes.FillRect(Square(Corner(b), x + q.x, y + q.y, 0.04f), Faded(c, 0.4f));
                }
                Vector2 corner = m + new Vector2(-s.x, s.y) * (Size * 0.5f);
                hand.Seen = corner; hand.Placed = true;
                foreach (var q in hand.Kind.Cells[hand.Turn]) shapes.FillRect(Square(corner + new Vector2(0.15f, -0.18f), q.x, q.y, 0f), new Color(0f, 0f, 0f, 0.25f));
                DrawItem(hand, 0.92f);
            }
            shapes.Render();
        }

        static Rect Square(Vector2 corner, int x, int y, float inset) => new Rect(corner.x + x * Size + inset, corner.y - (y + 1) * Size + inset, Size - 2f * inset, Size - 2f * inset);

        void DrawBag(Bag b, float dt)
        {
            Vector2 c = Corner(b); float w = b.W * Size, h = b.H * Size;
            shapes.FillRect(new Rect(c.x - 0.35f, c.y - h - 0.35f, w + 0.7f, h + 0.7f), FrameDark);
            shapes.FillRect(new Rect(c.x - 0.25f, c.y - h - 0.25f, w + 0.5f, h + 0.5f), Frame);
            shapes.FillRect(new Rect(c.x - 0.08f, c.y - h - 0.08f, w + 0.16f, h + 0.16f), Back);
            for (int y = 0; y < b.H; y++) for (int x = 0; x < b.W; x++) { shapes.FillRect(Square(c, x, y, 0.03f), CellEdge); shapes.FillRect(Square(c, x, y, 0.07f), Cell); }
            foreach (var i in b.Items)
            {
                Vector2 to = c + new Vector2(i.X, -i.Y) * Size;
                if (!i.Placed) { i.Seen = to; i.Placed = true; }
                i.Seen = Vector2.Lerp(i.Seen, to, 1f - Mathf.Exp(-14f * dt));
                DrawItem(i, 1f, i == hover);
            }
        }

        void DrawItem(Item i, float alpha, bool bright = false)
        {
            Color c = Rare[(int)i.Rarity]; if (bright) c *= 1.7f;
            var cells = i.Kind.Cells[i.Turn];
            foreach (var q in cells) shapes.FillRect(Square(i.Seen, q.x, q.y, 0.07f), Faded(c, 0.62f * alpha));
            // The edge, only where the shape ends; and the seam between two cells of the same thing is filled
            foreach (var q in cells)
            {
                Rect r = Square(i.Seen, q.x, q.y, 0.07f);
                bool Has(int dx, int dy) => Array.IndexOf(cells, new Vector2Int(q.x + dx, q.y + dy)) >= 0;
                Color e = Faded(Color.Lerp(c, Color.white, 0.25f), 0.9f * alpha), f = Faded(c, 0.62f * alpha);
                if (!Has(-1, 0)) shapes.FillRect(new Rect(r.xMin, r.yMin, 0.05f, r.height), e);
                if (!Has(1, 0)) shapes.FillRect(new Rect(r.xMax - 0.05f, r.yMin, 0.05f, r.height), e); else shapes.FillRect(new Rect(r.xMax, r.yMin, 0.14f, r.height), f);
                if (!Has(0, -1)) shapes.FillRect(new Rect(r.xMin, r.yMax - 0.05f, r.width, 0.05f), e);
                if (!Has(0, 1)) shapes.FillRect(new Rect(r.xMin, r.yMin, r.width, 0.05f), e); else shapes.FillRect(new Rect(r.xMin, r.yMin - 0.14f, r.width, 0.14f), f);
            }
            icons.Draw(i.Kind, i.Seen, Size, i.Turn, alpha);
        }

        void DrawTiles()
        {
            for (int r = 0; r < Goods.Recipes.Length; r++)
            {
                var recipe = Goods.Recipes[r]; Vector2 c = TileCentre(r);
                bool can = bag.Plan(recipe) != null;
                var box = new Rect(c.x - TileW * 0.47f, c.y - TileH * 0.47f, TileW * 0.94f, TileH * 0.94f);
                shapes.FillRect(box, Color.Lerp(can ? FrameDark : CellEdge, Color.white, flash[r] * 0.6f + (hoverTile == r ? 0.12f : 0f)));
                shapes.FillRect(new Rect(box.x + 0.08f, box.y + 0.08f, box.width - 0.16f, box.height - 0.16f), can ? Color.Lerp(Back, Frame, 0.22f) : Back);
                var s = recipe.Makes.Size[0]; float size = Mathf.Min(1.25f, 2f / Mathf.Max(s.x, s.y));
                icons.Draw(recipe.Makes, c + new Vector2(-s.x * size * 0.5f, 0.42f + s.y * size * 0.5f), size, 0, can ? 1f : 0.35f);
                float x = c.x - recipe.Needs.Length * 0.65f;
                foreach (var (kind, count) in recipe.Needs)
                {
                    var k = kind.Size[0]; float z = 0.85f / Mathf.Max(k.x, k.y);
                    icons.Draw(kind, new Vector2(x + 0.38f - k.x * z * 0.5f, box.y + 0.6f + k.y * z * 0.5f), z, 0, bag.Count(kind) >= count ? 1f : 0.4f);
                    x += 1.3f;
                }
            }
        }

        Vector2 OnScreen(Vector2 world) { var p = cam.WorldToScreenPoint(world); return new Vector2(p.x, Screen.height - p.y); }
        float Pixels => Screen.height / (2f * cam.orthographicSize);

        /// <summary> Text as big as so many units of the world </summary>
        void Write(Vector2 at, string text, float tall, Color color, TextAnchor anchor = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Bold)
        {
            Vector2 p = OnScreen(at); float w = 900f, h = 60f;
            float x = anchor == TextAnchor.MiddleLeft ? p.x : anchor == TextAnchor.MiddleRight ? p.x - w : p.x - w * 0.5f;
            GUI.Label(new Rect(x, p.y - h * 0.5f, w, h), text, LabSkin.Label(tall * Pixels, 1f, style, color, anchor));
        }

        void OnGUI()
        {
            if (Event.current.type == EventType.Repaint)
            {
                Color text = LabSkin.Text, dim = LabSkin.MutedText;
                Write(new Vector2(ChestX, Top + 0.95f), $"Chest {opened}", 0.72f, text, TextAnchor.MiddleLeft);
                Write(new Vector2(BagX, Top + 0.95f), "Bag", 0.72f, text, TextAnchor.MiddleLeft);
                Write(new Vector2(BagX + bag.W * Size, Top + 0.95f), $"{coins:N0} coins", 0.72f, new Color(1f, 0.82f, 0.42f), TextAnchor.MiddleRight);
                Write(new Vector2(-14f, TilesTop + 0.55f), "Make", 0.62f, text, TextAnchor.MiddleLeft);
                if (message > 0f) Write(new Vector2(BagX + bag.W * Size, TilesTop + 0.55f), said, 0.6f, new Color(1f, 0.87f, 0.6f, Mathf.Clamp01(message * 2f)), TextAnchor.MiddleRight);
                foreach (var b in new[] { chest, bag }) foreach (var i in b.Items) Number(i);
                if (hand != null) Number(hand);
                for (int r = 0; r < Goods.Recipes.Length; r++)
                {
                    var recipe = Goods.Recipes[r]; Vector2 c = TileCentre(r); float x = c.x - recipe.Needs.Length * 0.65f;
                    Write(c + new Vector2(0f, TileH * 0.47f - 0.42f), recipe.Makes.Name, 0.46f, bag.Plan(recipe) != null ? text : dim, TextAnchor.MiddleCenter, FontStyle.Normal);
                    foreach (var (kind, count) in recipe.Needs) { Write(new Vector2(x + 0.95f, c.y - TileH * 0.47f + 0.42f), $"{count}", 0.44f, bag.Count(kind) >= count ? text : new Color(1f, 0.5f, 0.45f)); x += 1.3f; }
                }
                if (hover != null) Tip(hover);
            }
            Panel();
        }

        void Number(Item i)
        {
            if (i.Kind.Stack < 2) return;
            var s = i.Kind.Size[i.Turn];
            Vector2 at = i.Seen + new Vector2(s.x * Size - 0.17f, -s.y * Size + 0.36f);
            Write(at + new Vector2(0.04f, -0.04f), $"{i.Count}", 0.52f, new Color(0f, 0f, 0f, 0.8f), TextAnchor.MiddleRight);
            Write(at, $"{i.Count}", 0.52f, Color.white, TextAnchor.MiddleRight);
        }

        void Tip(Item i)
        {
            float k = OverlayScale.Current, w = 270f * k, line = 21f * k, h = line * (2.6f + i.Marks.Count) + 18f * k;
            Vector2 p = OnScreen(i.Seen + new Vector2(i.Kind.Size[i.Turn].x * Size + 0.2f, 0f));
            if (p.x + w > Screen.width - PanelGUI.ScreenWidth) p.x = OnScreen(i.Seen).x - w - 8f * k;
            LabSkin.DrawRounded(new Rect(p.x, p.y, w, h), 8f * k, new Color(0.05f, 0.05f, 0.075f, 0.96f));
            p += new Vector2(12f, 8f) * k;
            GUI.Label(new Rect(p.x, p.y, w - 20f * k, line * 1.2f), i.Name, LabSkin.Label(17, k, FontStyle.Bold, RareText[(int)i.Rarity]));
            p.y += line * 1.2f;
            foreach (string mark in i.Marks) { GUI.Label(new Rect(p.x, p.y, w, line), mark, LabSkin.Label(14, k, FontStyle.Normal, LabSkin.Accent)); p.y += line; }
            GUI.Label(new Rect(p.x, p.y, w, line * 1.3f), (i.Kind.Gear ? RareNames[(int)i.Rarity] : $"Up to {i.Kind.Stack} together") + $"  ·  {i.Total} coins", LabSkin.Label(14, k, FontStyle.Normal, LabSkin.MutedText));
        }

        void Panel()
        {
            PanelGUI.Begin();
            PanelGUI.Title("Inventory", "A bag where things have a shape");
            alone = PanelGUI.Toggle("It plays by itself (P)", alone);
            speed = PanelGUI.Slider("Speed", speed, 0.25f, 5f, "×0.0");
            if (PanelGUI.Button("Another chest (N)")) Open();
            if (PanelGUI.Button("Tidy the bag (T)")) Tidy();
            if (PanelGUI.Button("Start again")) Restart();
            PanelGUI.Header("The bag");
            PanelGUI.Value("Free cells", $"{bag.Free} of {bag.W * bag.H}");
            PanelGUI.Value("Biggest gap", $"{bag.Gap()} cells");
            int worth = 0; foreach (var i in bag.Items) worth += i.Total;
            PanelGUI.Value("Worth", $"{worth:N0} coins");
            PanelGUI.Value("Made · sold", $"{made} · {sold}");
            PanelGUI.Header("Luck");
            bool remembers = PanelGUI.Toggle("Luck that remembers", chests.Remembers);
            chests.Remembers = remembers;
            PanelGUI.Value("Fabled: chance of the next", $"{(remembers ? chests.Patience.Now : Chests.Fabled) * 100:0.0} %");
            PanelGUI.Value("Common · fine · rare · fabled", $"{seen[0]} · {seen[1]} · {seen[2]} · {seen[3]}");
            PanelGUI.Header("Wait for a fabled one");
            Bars(PanelGUI.Reserve(110));
            PanelGUI.Muted("Pieces of gear between two, in tens. Blue: plain luck. Orange: luck that remembers.");
            PanelGUI.Value("They come out", $"{plainRate * 100:0.00} · {patientRate * 100:0.00} %");
            PanelGUI.Value("Longest wait in 200,000", $"{plainLongest} · {patientLongest}");
            PanelGUI.End();
        }

        void Bars(Rect r)
        {
            if (Event.current.type != EventType.Repaint) return;
            LabSkin.DrawRounded(r, 5f, new Color(1f, 1f, 1f, 0.05f));
            int most = 1; foreach (int v in plain) most = Mathf.Max(most, v); foreach (int v in patient) most = Mathf.Max(most, v);
            float w = r.width / plain.Length; var old = GUI.color;
            for (int i = 0; i < plain.Length; i++)
                for (int k = 0; k < 2; k++)
                {
                    float h = (k == 0 ? plain : patient)[i] / (float)most * (r.height - 8f);
                    GUI.color = k == 0 ? new Color(0.38f, 0.68f, 0.92f) : new Color(1f, 0.68f, 0.32f);
                    GUI.DrawTexture(new Rect(r.x + i * w + w * (0.1f + 0.4f * k), r.yMax - h, w * 0.38f, h), Texture2D.whiteTexture);
                }
            GUI.color = old;
        }
    }
}

// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;

namespace Gameplay.Portals
{
    public enum Stuff { Plaster, Parquet, Tiles, Panel, Wood, Lamp, Carpet, Dark, Brass }

    public struct Block { public Vector3 Min, Max; public Stuff Stuff; public Color Color; public int Hall; public Vector3 Size => Max - Min; public Vector3 Middle => (Min + Max) * 0.5f; }
    /// <summary> A part of a wall where doors can be put </summary>
    public struct Board { public Vector3 At; public Quaternion Rot; public float Wide, High; public int Hall; public int Block; }
    public struct Star { public Vector3 At; public float Size; public int Hall; public string Hint; }
    public sealed class Hall { public string Name; public Vector3 Min, Max; public Color Light, Wall; public readonly List<Vector4> Lamps = new List<Vector4>(); public bool Has(Vector3 p, float more = 0f) => p.x > Min.x - more && p.y > Min.y - more && p.z > Min.z - more && p.x < Max.x + more && p.y < Max.y + more && p.z < Max.z + more; }

    /// <summary> A room with a cupboard in the middle, and four rooms far away that seem to be inside it </summary>
    public sealed class House
    {
        public readonly List<Hall> Halls = new List<Hall>(); public readonly List<Block> Blocks = new List<Block>(); public readonly List<Board> Boards = new List<Board>(); public readonly List<Door> Doors = new List<Door>(); public readonly List<Star> Stars = new List<Star>();
        public readonly Door[] Hand = new Door[2]; public Vector3 Start = new Vector3(0f, 1.6f, -5.4f);
        static readonly Color Teal = new Color(0.1f, 0.62f, 0.62f), Amber = new Color(1f, 0.55f, 0.12f), Plum = new Color(0.6f, 0.25f, 0.62f), Moss = new Color(0.42f, 0.6f, 0.2f), Brick = new Color(0.8f, 0.3f, 0.2f);

        public House()
        {
            // ── The room with the cupboard ──
            int hub = Room("Hall", new Vector3(-7f, 0f, -7f), new Vector3(7f, 4.6f, 7f), Stuff.Parquet, new Color(0.62f, 0.7f, 0.68f), new Color(1f, 0.92f, 0.8f)); Lamp(hub, new Vector3(-3.6f, 4.6f, -3.4f), 1.6f, 1.6f); Lamp(hub, new Vector3(3.6f, 4.6f, -3.4f), 1.6f, 1.6f); Lamp(hub, new Vector3(-3.6f, 4.6f, 4f), 1.6f, 1.6f); Lamp(hub, new Vector3(3.6f, 4.6f, 4f), 1.6f, 1.6f);
            Add(hub, new Vector3(-0.95f, 0f, -0.95f), new Vector3(0.95f, 2.75f, 0.95f), Stuff.Wood, new Color(0.4f, 0.22f, 0.13f)); Add(hub, new Vector3(-1.05f, 2.75f, -1.05f), new Vector3(1.05f, 2.9f, 1.05f), Stuff.Wood, new Color(0.3f, 0.16f, 0.1f)); Add(hub, new Vector3(-3.2f, 0f, -3.2f), new Vector3(3.2f, 0.02f, 3.2f), Stuff.Carpet, new Color(0.45f, 0.12f, 0.12f));
            foreach (float x in new[] { -6.6f, 6.6f }) { Add(hub, new Vector3(x - 0.4f, 0f, -2.6f), new Vector3(x + 0.4f, 0.45f, -0.6f), Stuff.Wood, new Color(0.45f, 0.27f, 0.16f)); Add(hub, new Vector3(x - 0.35f, 0f, 3.4f), new Vector3(x + 0.35f, 0.9f, 4.1f), Stuff.Plaster, new Color(0.85f, 0.83f, 0.78f)); }

            // ── Bigger inside: a nave of twenty-four metres in a cupboard of two ──
            int nave = Room("Nave", new Vector3(96f, 0f, -12f), new Vector3(104f, 7.5f, 12f), Stuff.Tiles, new Color(0.8f, 0.74f, 0.64f), new Color(1f, 0.86f, 0.66f)); for (int i = 0; i < 4; i++) { float z = -9f + i * 6f; Lamp(nave, new Vector3(100f, 7.5f, z), 2.4f, 1f); foreach (float x in new[] { 97.4f, 102.6f }) { Add(nave, new Vector3(x - 0.3f, 0.35f, z - 0.3f), new Vector3(x + 0.3f, 6.7f, z + 0.3f), Stuff.Plaster, new Color(0.86f, 0.8f, 0.7f)); Add(nave, new Vector3(x - 0.45f, 0f, z - 0.45f), new Vector3(x + 0.45f, 0.35f, z + 0.45f), Stuff.Plaster, new Color(0.7f, 0.63f, 0.54f)); Add(nave, new Vector3(x - 0.45f, 6.7f, z - 0.45f), new Vector3(x + 0.45f, 7.5f, z + 0.45f), Stuff.Plaster, new Color(0.7f, 0.63f, 0.54f)); } }
            Add(nave, new Vector3(99f, 0f, -11.9f), new Vector3(101f, 0.02f, 7f), Stuff.Carpet, new Color(0.12f, 0.22f, 0.42f)); Add(nave, new Vector3(98.8f, 0f, 8.2f), new Vector3(101.2f, 0.2f, 10.6f), Stuff.Plaster, new Color(0.7f, 0.63f, 0.54f)); Add(nave, new Vector3(99.6f, 0.2f, 9f), new Vector3(100.4f, 1f, 9.8f), Stuff.Plaster, new Color(0.86f, 0.8f, 0.7f)); Gift(nave, new Vector3(100f, 1.45f, 9.4f), 0.28f, "At the end of a nave longer than its cupboard");
            Pair("Nave", Stand(hub, new Vector3(0f, 0f, -0.95f), Vector3.back), Stand(nave, new Vector3(100f, 0f, -12f), Vector3.forward), Amber); Pair("Way back", Stand(nave, new Vector3(100f, 0f, 12f), Vector3.back), Stand(hub, new Vector3(-4f, 0f, 7f), Vector3.back), Amber);

            // ── A corridor that bites its tail: each lap is half the size of the last ──
            int lane = Room("Corridor", new Vector3(198.4f, 0f, -6f), new Vector3(201.6f, 3.1f, 6f), Stuff.Tiles, new Color(0.5f, 0.6f, 0.45f), new Color(1f, 0.95f, 0.82f)); for (int i = 0; i < 3; i++) Lamp(lane, new Vector3(200f, 3.1f, -4f + i * 4f), 1.1f, 0.5f);
            Pair("Lap", Stand(lane, new Vector3(200f, 0f, 6f), Vector3.back), Stand(lane, new Vector3(200f, 0f, -6f), Vector3.forward, 1.2f), Moss); Pair("Corridor", Stand(hub, new Vector3(0.95f, 0f, 0f), Vector3.right), Stand(lane, new Vector3(198.4f, 0f, 0f), Vector3.right), Moss);
            // The star is in a hole of the skirting board
            var skirt = new Color(0.72f, 0.66f, 0.5f); Add(lane, new Vector3(200.7f, 0f, -3.5f), new Vector3(201.6f, 0.5f, -2.2f), Stuff.Wood, skirt); Add(lane, new Vector3(200.7f, 0f, -1.9f), new Vector3(201.6f, 0.5f, -0.6f), Stuff.Wood, skirt); Add(lane, new Vector3(200.7f, 0.3f, -2.2f), new Vector3(201.6f, 0.5f, -1.9f), Stuff.Wood, skirt); Gift(lane, new Vector3(201.45f, 0.1f, -2.05f), 0.05f, "In a hole where only somebody very small fits");

            // ── Doors that turn what is down ──
            int cube = Room("Cube", new Vector3(294f, 0f, -6f), new Vector3(306f, 12f, 6f), Stuff.Tiles, new Color(0.72f, 0.6f, 0.68f), new Color(0.95f, 0.88f, 1f)); Lamp(cube, new Vector3(300f, 12f, 3.6f), 2f, 1.4f); Lamp(cube, new Vector3(296.6f, 12f, -3.4f), 1.4f, 1.4f); Lamp(cube, new Vector3(303.6f, 12f, -3.4f), 1.4f, 1.4f);
            Pair("Cube", Stand(hub, new Vector3(0f, 0f, 0.95f), Vector3.forward), Stand(cube, new Vector3(300f, 0f, -6f), Vector3.forward), Plum);
            Pair("Quarter turn", Stand(cube, new Vector3(302f, 0f, 6f), Vector3.back), Lean(cube, new Vector3(306f, 4f, -6f), Vector3.forward, Vector3.left), Teal, true); // from the floor to the wall on the right
            Pair("Another quarter", Lean(cube, new Vector3(306f, 8.5f, 6f), Vector3.back, Vector3.left), Lean(cube, new Vector3(297f, 12f, 6f), Vector3.back, Vector3.down), Brick, true); // and from there to the ceiling
            void Furniture(Vector3 foot, Vector3 up, Vector3 side, Color c) { var fwd = Vector3.Cross(side, up); void Part(float x, float y, float z, float w, float h, float d) { var a = foot + side * (x - w) + up * y + fwd * (z - d); var b = foot + side * (x + w) + up * (y + h) + fwd * (z + d); Add(cube, Vector3.Min(a, b), Vector3.Max(a, b), Stuff.Wood, c); } Part(0f, 0.72f, 0f, 0.9f, 0.08f, 0.5f); foreach (float x in new[] { -0.8f, 0.8f }) foreach (float z in new[] { -0.4f, 0.4f }) Part(x, 0f, z, 0.05f, 0.72f, 0.05f); Part(1.5f, 0f, 0f, 0.25f, 0.45f, 0.25f); Part(1.72f, 0.45f, 0f, 0.03f, 0.5f, 0.25f); }
            Furniture(new Vector3(297f, 0f, 1f), Vector3.up, Vector3.right, new Color(0.45f, 0.27f, 0.16f)); Furniture(new Vector3(306f, 6.2f, 0.5f), Vector3.left, Vector3.up, new Color(0.2f, 0.4f, 0.42f)); Furniture(new Vector3(301.2f, 12f, -1f), Vector3.down, Vector3.left, new Color(0.55f, 0.2f, 0.18f)); Furniture(new Vector3(294f, 6f, -1f), Vector3.right, Vector3.back, new Color(0.4f, 0.4f, 0.18f));
            Gift(cube, new Vector3(301.2f, 10.95f, -1f), 0.22f, "On a table that hangs from the ceiling");

            // ── A workshop with bright boards where doors are put by hand ──
            int shop = Room("Workshop", new Vector3(391f, 0f, -8f), new Vector3(409f, 9.5f, 8f), Stuff.Dark, new Color(0.52f, 0.56f, 0.6f), new Color(0.95f, 0.97f, 1f)); foreach (float x in new[] { 395f, 400f, 405f }) { Lamp(shop, new Vector3(x, 9.5f, -5.4f), 1.6f, 1f); Lamp(shop, new Vector3(x, 9.5f, 3f), 1.6f, 1f); }
            Pair("Workshop", Stand(hub, new Vector3(-0.95f, 0f, 0f), Vector3.left), Stand(shop, new Vector3(400f, 0f, 8f), Vector3.back), Teal);
            Add(shop, new Vector3(403f, 0f, -2.5f), new Vector3(409f, 4f, 8f), Stuff.Plaster, new Color(0.62f, 0.42f, 0.3f)); Gift(shop, new Vector3(406f, 5.1f, 3f), 0.28f, "On the high block: fall into a door, come out of another"); Add(shop, new Vector3(405.6f, 4f, 2.6f), new Vector3(406.4f, 4.65f, 3.4f), Stuff.Brass, new Color(0.8f, 0.6f, 0.25f));
            for (int i = 0; i < 16; i++) Add(shop, new Vector3(391f, 0f, 7.6f - i * 0.5f - 0.5f), new Vector3(392.8f, 0.29f * (i + 1), 7.6f - i * 0.5f), Stuff.Wood, new Color(0.5f, 0.36f, 0.22f)); Add(shop, new Vector3(391f, 4.4f, -3.2f), new Vector3(395f, 4.64f, -0.4f), Stuff.Wood, new Color(0.5f, 0.36f, 0.22f));
            Panel(shop, new Vector3(399.2f, 0f, -4.6f), Vector3.up, Vector3.forward, 6.4f, 5.6f); Panel(shop, new Vector3(406f, 7.2f, -8f), Vector3.forward, Vector3.up, 5.4f, 3.6f); Panel(shop, new Vector3(397f, 2f, -8f), Vector3.forward, Vector3.up, 6f, 3.4f); Panel(shop, new Vector3(399.2f, 9.5f, -4.6f), Vector3.down, Vector3.forward, 3.4f, 3.4f); Panel(shop, new Vector3(397.5f, 2f, 8f), Vector3.back, Vector3.up, 2.6f, 3.4f);

            foreach (var d in Doors) Sit(d);
        }

        // ───────────────────────────── Building ─────────────────────────────

        int Room(string name, Vector3 min, Vector3 max, Stuff floor, Color wall, Color light)
        {
            int h = Halls.Count; Halls.Add(new Hall { Name = name, Min = min, Max = max, Light = light, Wall = wall }); const float t = 2f; var a = min - Vector3.one * t; var b = max + Vector3.one * t; Color ground = floor == Stuff.Parquet ? new Color(0.5f, 0.32f, 0.18f) : floor == Stuff.Dark ? new Color(0.2f, 0.21f, 0.24f) : Color.Lerp(wall, Color.white, 0.35f);
            Add(h, a, new Vector3(b.x, min.y, b.z), floor, ground); Add(h, new Vector3(a.x, max.y, a.z), b, Stuff.Plaster, Color.Lerp(wall, Color.white, 0.6f)); Add(h, new Vector3(a.x, min.y, a.z), new Vector3(min.x, max.y, b.z), Stuff.Plaster, wall); Add(h, new Vector3(max.x, min.y, a.z), new Vector3(b.x, max.y, b.z), Stuff.Plaster, wall); Add(h, new Vector3(min.x, min.y, a.z), new Vector3(max.x, max.y, min.z), Stuff.Plaster, wall); Add(h, new Vector3(min.x, min.y, max.z), new Vector3(max.x, max.y, b.z), Stuff.Plaster, wall); return h;
        }

        void Add(int hall, Vector3 min, Vector3 max, Stuff stuff, Color color) => Blocks.Add(new Block { Min = min, Max = max, Stuff = stuff, Color = color, Hall = hall });
        void Lamp(int hall, Vector3 at, float w, float d) { Halls[hall].Lamps.Add(new Vector4(at.x, at.y - 0.06f, at.z, w * d)); Add(hall, at - new Vector3(w * 0.5f, 0.05f, d * 0.5f), at + new Vector3(w * 0.5f, 0f, d * 0.5f), Stuff.Lamp, Halls[hall].Light); }
        void Gift(int hall, Vector3 at, float size, string hint) => Stars.Add(new Star { At = at, Size = size, Hall = hall, Hint = hint });

        Door Stand(int hall, Vector3 foot, Vector3 outward, float high = 2.4f) => Lean(hall, foot, outward, Vector3.up, high);
        Door Lean(int hall, Vector3 foot, Vector3 outward, Vector3 up, float high = 2.4f) { var d = new Door { At = foot + up * (high * 0.5f), Rot = Quaternion.LookRotation(outward, up), High = high, Hall = hall }; Doors.Add(d); return d; }
        static void Pair(string name, Door a, Door b, Color c, bool turns = false) { a.Name = b.Name = name; a.Color = b.Color = c; a.Turns = b.Turns = turns; Door.Join(a, b); }

        void Panel(int hall, Vector3 at, Vector3 outward, Vector3 up, float w, float h) { var side = Vector3.Cross(up, outward); var a = at - side * (w * 0.5f) - up * (h * 0.5f); var b = at + side * (w * 0.5f) + up * (h * 0.5f) + outward * 0.03f; Boards.Add(new Board { At = at + outward * 0.03f, Rot = Quaternion.LookRotation(outward, up), Wide = w, High = h, Hall = hall, Block = Blocks.Count }); Add(hall, Vector3.Min(a, b), Vector3.Max(a, b), Stuff.Panel, new Color(0.86f, 0.87f, 0.88f)); }

        /// <summary> Finds what a door is cut into: whatever is just behind it </summary>
        public void Sit(Door d)
        {
            d.Hosts.Clear(); var c = d.At - d.Out * 0.12f; var r = d.Rot * new Vector3(d.Wide * 0.4f, d.High * 0.4f, 0.1f); r = new Vector3(Mathf.Abs(r.x), Mathf.Abs(r.y), Mathf.Abs(r.z)); for (int i = 0; i < Blocks.Count; i++) { var b = Blocks[i]; if (c.x + r.x > b.Min.x && c.x - r.x < b.Max.x && c.y + r.y > b.Min.y && c.y - r.y < b.Max.y && c.z + r.z > b.Min.z && c.z - r.z < b.Max.z) d.Hosts.Add(i); }
        }

        // ───────────────────────────── Looking and putting ─────────────────────────────

        public bool Ray(Vector3 from, Vector3 dir, out float distance, out Vector3 normal, out int block)
        {
            distance = 1e9f; normal = Vector3.up; block = -1;
            for (int i = 0; i < Blocks.Count; i++)
            {
                var b = Blocks[i]; float near = 0f, far = distance; int axis = -1; bool hit = true; for (int k = 0; k < 3; k++) { float o = from[k], d = dir[k]; if (Mathf.Abs(d) < 1e-8f) { if (o < b.Min[k] || o > b.Max[k]) { hit = false; break; } continue; } float t0 = (b.Min[k] - o) / d, t1 = (b.Max[k] - o) / d; if (t0 > t1) (t0, t1) = (t1, t0); if (t0 > near) { near = t0; axis = k; } far = Mathf.Min(far, t1); if (near > far) { hit = false; break; } }
                if (!hit || axis < 0) continue; distance = near; block = i; normal = Vector3.zero; normal[axis] = -Mathf.Sign(dir[axis]);
            }
            return block >= 0;
        }

        /// <summary> A straight look that goes on through the doors it meets </summary>
        public bool Look(Vector3 from, Vector3 dir, out Vector3 at, out Vector3 normal, out int block, out Quaternion turned)
        {
            turned = Quaternion.identity; at = from; normal = Vector3.up; block = -1;
            for (int hops = 0; hops < 8; hops++)
            {
                if (!Ray(from, dir, out float t, out normal, out block)) return false; Door through = null; float first = t + 0.05f;
                foreach (var d in Doors) { float down = Vector3.Dot(dir, d.Out); if (!d.Open || down >= -1e-5f) continue; float s = Vector3.Dot(d.At - from, d.Out) / down; if (s < 0f || s > first) continue; var q = d.Local(from + dir * s); if (d.Within(q.x, q.y)) { first = s; through = d; } }
                at = from + dir * t; if (through == null) return true; from = through.Point(from + dir * first) + through.Other.Out * 0.001f; dir = through.Rotation * dir; turned = through.Rotation * turned;
            }
            return false;
        }

        /// <summary> Puts one of the two doors of the hand on the board that is looked at. It moves the door to make it fit </summary>
        public bool Put(int which, Vector3 eye, Vector3 dir)
        {
            if (!Look(eye, dir, out var at, out var n, out int block, out var turned)) return false; int k = Boards.FindIndex(b => b.Block == block); if (k < 0 || Vector3.Dot(Boards[k].Rot * Vector3.forward, n) < 0.9f) return false; var board = Boards[k];
            const float high = 2.4f, wide = high * Door.Slim; var q = Quaternion.Inverse(board.Rot) * (at - board.At); var rot = board.Rot; float w = wide, h = high;
            if (Mathf.Abs(n.y) > 0.5f) { var f = Quaternion.Inverse(board.Rot) * (turned * dir); int quarter = Mathf.Abs(f.x) > Mathf.Abs(f.y) ? f.x > 0f ? -1 : 1 : f.y > 0f ? 0 : 2; rot = board.Rot * Quaternion.Euler(0f, 0f, 90f * quarter); if (quarter == 1 || quarter == -1) (w, h) = (h, w); }
            if (w > board.Wide || h > board.High) return false; var p = new Vector2(Mathf.Clamp(q.x, -(board.Wide - w) * 0.5f, (board.Wide - w) * 0.5f), Mathf.Clamp(q.y, -(board.High - h) * 0.5f, (board.High - h) * 0.5f)); var where = board.At + board.Rot * new Vector3(p.x, p.y, 0.004f); var other = Hand[1 - which];
            if (other != null && (other.At - where).magnitude < high && Vector3.Dot(other.Out, n) > 0.9f) { var gap = Quaternion.Inverse(board.Rot) * (where - other.At); if (Mathf.Abs(gap.x) < w && Mathf.Abs(gap.y) < h) return false; }
            var door = Hand[which]; if (door == null) { door = Hand[which] = new Door { Name = "By hand", High = high, Color = which == 0 ? new Color(0.25f, 0.85f, 0.45f) : new Color(0.95f, 0.3f, 0.75f) }; Doors.Add(door); if (other != null) Door.Join(door, other); }
            door.At = where; door.Rot = rot; door.Hall = board.Hall; Sit(door); return true;
        }

        public void TakeBack() { for (int i = 0; i < 2; i++) { if (Hand[i] != null) Doors.Remove(Hand[i]); Hand[i] = null; } }
        public int HallOf(Vector3 p) { for (int i = 0; i < Halls.Count; i++) if (Halls[i].Has(p, 0.6f)) return i; return -1; }
    }
}

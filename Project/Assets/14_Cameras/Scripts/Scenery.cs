// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;

namespace Gameplay.Cameras
{
    /// <summary> The market as it is seen: tiles and bricks over the boxes of the stage, stalls, lanterns, and their light baked in </summary>
    public sealed class Scenery : System.IDisposable
    {
        readonly Stage stage; readonly Material lit; readonly Material glow; readonly List<Object> made = new List<Object>();
        readonly Pile still = new Pile();
        /// <summary> Small things, each on its own so it can fade: the solid it belongs to, its renderer and how faded it is </summary>
        readonly List<(Solid solid, MeshRenderer draw, float[] fade)> small = new List<(Solid, MeshRenderer, float[])>();
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock(); static readonly int Fade = Shader.PropertyToID("_Fade");
        public readonly List<(Vector3 at, Color colour)> Lamps = new List<(Vector3, Color)>();
        public int Triangles { get; private set; }

        static Color C(int r, int g, int b) => ((Color)new Color32((byte)r, (byte)g, (byte)b, 255)).linear;
        static readonly Color[] Paper = { C(255, 150, 60), C(240, 84, 52), C(255, 196, 92), C(236, 110, 90) };
        static Color Raw(Color c) => c.linear;

        static float Hash(float x, float y, float z) { unchecked { uint h = (uint)Mathf.RoundToInt(x * 53f) * 374761393u + (uint)Mathf.RoundToInt(y * 53f) * 668265263u + (uint)Mathf.RoundToInt(z * 53f) * 2147483647u; h = (h ^ (h >> 13)) * 1274126177u; return (h ^ (h >> 16)) % 4096u / 4095f; } }

        public Scenery(Stage stage, Transform parent)
        {
            this.stage = stage;
            var shader = Resources.Load<Shader>("Cam-Lit");
            lit = new Material(shader) { hideFlags = HideFlags.DontSave }; glow = new Material(Resources.Load<Shader>("Cam-Glow")) { hideFlags = HideFlags.DontSave };
            made.Add(lit); made.Add(glow);
            for (int i = 0; i < stage.Lamps.Count; i++) Lamps.Add((stage.Lamps[i], Paper[i % Paper.Length] * 1.5f));

            Ground();
            foreach (var s in stage.Solids) if (s.Kind == Kind.Wall) Walls(s);
            Trimmings();
            Show("Market", still, parent);
            foreach (var s in stage.Solids)
                if (s.Kind != Kind.Wall)
                {
                    var pile = new Pile(); Little(s, pile);
                    small.Add((s, Show(s.Tag, pile, parent), new float[1]));
                }
            Lanterns(parent);
        }

        MeshRenderer Show(string name, Pile pile, Transform parent)
        {
            var mesh = pile.Mesh(name); made.Add(mesh); Triangles += pile.Faces.Count / 3;
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh; var draw = go.GetComponent<MeshRenderer>(); draw.sharedMaterial = lit;
            draw.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return draw;
        }

        // ───────────────────────────── Light ─────────────────────────────

        /// <summary> The colour a point of this paint has under the moon and the lamps, with their shadows </summary>
        Color Light(Vector3 p, Vector3 n, Color paint)
        {
            var from = p + n * 0.04f;
            var light = Color.Lerp(new Color(0.055f, 0.04f, 0.05f), new Color(0.13f, 0.17f, 0.32f), n.y * 0.5f + 0.5f);
            var moon = new Vector3(-0.4f, 0.75f, -0.53f);
            float m = Vector3.Dot(n, moon); if (m > 0f && stage.Cast(from, moon, 14f, 0f) >= 13.9f) light += new Color(0.16f, 0.21f, 0.36f) * m;
            foreach (var (at, colour) in Lamps)
            {
                var d = at - from; float far2 = d.sqrMagnitude; if (far2 > 42f) continue;
                float far = Mathf.Sqrt(far2), facing = Vector3.Dot(n, d) / Mathf.Max(far, 0.01f); if (facing <= -0.1f) continue;
                if (stage.Cast(from, d / far, far, 0f) < far - 0.05f) continue;
                float window = 1f - far2 / 42f;
                light += colour * (Mathf.Clamp01(facing * 0.8f + 0.2f) * window * window / (1f + far2 * 0.3f));
            }
            // corners where things meet the floor or one another are darker
            if (stage.Inside(from + n * 0.22f + Vector3.up * 0.02f, 0.12f) || p.y < 0.05f && stage.Inside(p + Vector3.up * 0.3f, 0.28f)) light *= 0.66f;
            var c = paint * light; c.a = 1f; return c;
        }

        /// <summary> A face cut into tiles, rows staggered, each a shade of its own and lit at its corners </summary>
        void Face(Vector3 origin, Vector3 u, Vector3 v, Vector3 n, Color paint, float wide, float high, float jitter, float gap, Pile into)
        {
            float lu = u.magnitude, lv = v.magnitude; if (lu < 0.01f || lv < 0.01f) return;
            Vector3 du = u / lu, dv = v / lv; int rows = Mathf.Max(1, Mathf.RoundToInt(lv / high));
            var mortar = paint * 0.45f;
            for (int j = 0; j < rows; j++)
            {
                float v0 = lv * j / rows, v1 = lv * (j + 1) / rows, start = (j % 2) * wide * 0.5f;
                for (float a = -start; a < lu - 1e-3f; a += wide)
                {
                    float u0 = Mathf.Max(0f, a), u1 = Mathf.Min(lu, a + wide); if (u1 - u0 < 0.02f) continue;
                    var middle = origin + du * ((u0 + u1) * 0.5f) + dv * ((v0 + v1) * 0.5f);
                    if (stage.Inside(middle + n * 0.02f, 0f) && middle.y > 0.03f) continue;
                    var tone = paint * (1f + (Hash(middle.x, middle.y, middle.z) - 0.5f) * jitter); tone.a = 1f;
                    Tile(origin + du * u0 + dv * v0, du * (u1 - u0), dv * (v1 - v0), n, tone, into);
                    if (gap > 0f)
                    {
                        // a dark seam along two sides
                        var lift = n * 0.002f;
                        Tile(origin + du * u0 + dv * v0 + lift, du * (u1 - u0), dv * gap, n, mortar, into);
                        Tile(origin + du * u0 + dv * v0 + lift, du * gap, dv * (v1 - v0), n, mortar, into);
                    }
                }
            }
        }

        void Tile(Vector3 o, Vector3 u, Vector3 v, Vector3 n, Color paint, Pile into)
        {
            Vector3 pull = (u.normalized + v.normalized) * 0.03f, across = (u.normalized - v.normalized) * 0.03f;
            int k = into.Point(o, n, Light(o + pull, n, paint)); into.Point(o + u, n, Light(o + u - across, n, paint));
            into.Point(o + u + v, n, Light(o + u + v - pull, n, paint)); into.Point(o + v, n, Light(o + v + across, n, paint));
            into.Faces.Add(k); into.Faces.Add(k + 1); into.Faces.Add(k + 2); into.Faces.Add(k); into.Faces.Add(k + 2); into.Faces.Add(k + 3);
        }

        void Ground() => Face(new Vector3(-12f, 0f, -10f), new Vector3(24f, 0f, 0f), new Vector3(0f, 0f, 20f), Vector3.up, Raw(new Color32(122, 108, 108, 255)), 0.5f, 0.42f, 0.5f, 0.022f, still);

        void Walls(Solid s)
        {
            Vector3 a = s.Min, b = s.Max, d = b - a; var paint = Raw(s.Colour);
            float wide = 0.6f, high = 0.3f, jitter = 0.34f, gap = 0.018f;
            if (s.Tag == "house") { wide = 0.7f; high = 0.55f; jitter = 0.12f; gap = 0f; }
            else if (s.Tag == "tea" || s.Tag == "roof") { wide = 0.24f; high = 2.6f; jitter = 0.3f; gap = 0.014f; }
            else if (s.Tag == "step") { wide = 0.65f; high = 0.5f; gap = 0.012f; }
            var x = new Vector3(d.x, 0f, 0f); var y = new Vector3(0f, d.y, 0f); var z = new Vector3(0f, 0f, d.z);
            // the faces of the outer wall that look away from the market are never seen
            bool outer = s.Tag == "outer";
            if (!outer || a.z > 9f) Face(a, x, y, Vector3.back, paint, wide, high, jitter, gap, still);
            if (!outer || b.z < -9f) Face(new Vector3(a.x, a.y, b.z), x, y, Vector3.forward, paint, wide, high, jitter, gap, still);
            if (!outer || a.x > 11f) Face(a, z, y, Vector3.left, paint, wide, high, jitter, gap, still);
            if (!outer || b.x < -11f) Face(new Vector3(b.x, a.y, a.z), z, y, Vector3.right, paint, wide, high, jitter, gap, still);
            Face(new Vector3(a.x, b.y, a.z), x, z, Vector3.up, paint * 1.15f, 0.55f, 0.5f, 0.3f, 0.018f, still);
            if (s.Tag == "roof") Face(a, x, z, Vector3.down, paint, 0.3f, 2f, 0.3f, 0.015f, still);
        }

        // ───────────────────────────── Dressing ─────────────────────────────

        void Panel(Vector3 middle, Vector3 right, Vector3 up, Vector3 n, Color colour) => still.Quad(middle - right - up, middle + right - up, middle + right + up, middle - right + up, n, colour);

        /// <summary> A lit window with its frame </summary>
        void Window(Vector3 at, Vector3 n, float shine)
        {
            var right = Vector3.Cross(Vector3.up, n).normalized; var up = Vector3.up;
            var frame = Raw(new Color32(62, 40, 32, 255)) * 0.5f; frame.a = 1f;
            var warm = new Color(1.5f, 0.82f, 0.32f) * shine; warm.a = 1f;
            Panel(at + n * 0.02f, right * 0.42f, up * 0.52f, n, frame); Panel(at + n * 0.03f, right * 0.34f, up * 0.44f, n, warm);
            Panel(at + n * 0.04f, right * 0.02f, up * 0.44f, n, frame); Panel(at + n * 0.04f, right * 0.34f, up * 0.02f, n, frame);
            still.Egg(at - up * 0.56f + n * 0.07f, new Vector3(Mathf.Abs(right.x) * 0.48f + 0.07f, 0.04f, Mathf.Abs(right.z) * 0.48f + 0.07f), Light(at - up * 0.55f + n * 0.1f, Vector3.up, Raw(new Color32(150, 110, 80, 255))), 0.2f, null, 8, 4);
        }

        void Beam(Vector3 a, Vector3 b, float thick, Color paint)
        {
            var mid = (a + b) * 0.5f; still.Tube(a, b, thick, thick, Light(mid + Vector3.up * thick, Vector3.up, paint), 6);
        }

        void Trimmings()
        {
            var wood = Raw(new Color32(120, 78, 48, 255)); var cap = Raw(new Color32(140, 76, 62, 255));
            Window(new Vector3(4.4f, 1.8f, -2f), Vector3.back, 1f); Window(new Vector3(6.2f, 1.8f, -2f), Vector3.back, 0.5f);
            Window(new Vector3(3f, 2f, 1.2f), Vector3.left, 0.8f); Window(new Vector3(10.7f, 1.8f, -4f), Vector3.back, 0.7f);
            Window(new Vector3(7.4f, 1.7f, -0.9f), Vector3.right, 0.35f); Window(new Vector3(9.4f, 1.9f, -2.4f), Vector3.left, 0.6f);
            Window(new Vector3(5f, 1.9f, 8.2f), Vector3.back, 0.9f); Window(new Vector3(6.8f, 1.9f, 8.2f), Vector3.back, 0.45f);
            for (float x = -9f; x <= 1.5f; x += 3.5f) Window(new Vector3(x, 3.45f, 10f), Vector3.back, 0.4f + Hash(x, 1f, 2f) * 0.7f);
            for (float x = -9.5f; x <= 10f; x += 3.9f) Window(new Vector3(x, 2.6f, -10f), Vector3.forward, 0.25f + Hash(x, 3f, 2f) * 0.6f);
            for (float z = -7f; z <= 3f; z += 4.6f) Window(new Vector3(12f, 3.7f, z), Vector3.left, 0.6f);
            // doors
            foreach (var (at, n) in new[] { (new Vector3(3f, 0.95f, -0.6f), Vector3.left), (new Vector3(10.6f, 0.95f, -4f), Vector3.back), (new Vector3(-6f, 0.95f, -10f), Vector3.forward), (new Vector3(12f, 0.95f, -7f), Vector3.left) })
            {
                var right = Vector3.Cross(Vector3.up, n).normalized;
                Panel(at + n * 0.02f, right * 0.55f, Vector3.up * 0.95f, n, Light(at + n * 0.1f, n, wood * 0.6f));
                for (int i = -2; i <= 2; i++) Panel(at + n * 0.03f + right * (i * 0.2f), right * 0.085f, Vector3.up * 0.9f, n, Light(at + n * 0.1f + right * (i * 0.2f), n, wood * (0.85f + 0.3f * Hash(i, at.x, at.z))));
                still.Egg(at + n * 0.07f + right * 0.34f, Vector3.one * 0.04f, new Color(0.9f, 0.6f, 0.2f, 1f), 1f, null, 8, 6);
            }
            // tiled caps along the tops of the walls
            for (float x = -12f; x < 12f; x += 0.42f)
                foreach (float z in new[] { -10.05f, 10.05f }) still.Tube(new Vector3(x + 0.2f, 4.46f, z - 0.34f), new Vector3(x + 0.2f, 4.46f, z + 0.34f), 0.13f, 0.13f, Light(new Vector3(x + 0.2f, 4.7f, z), Vector3.up, cap), 6);
            for (float z = -10f; z < 10f; z += 0.42f)
                foreach (float x in new[] { -12.05f, 12.05f }) still.Tube(new Vector3(x - 0.34f, 4.46f, z + 0.2f), new Vector3(x + 0.34f, 4.46f, z + 0.2f), 0.13f, 0.13f, Light(new Vector3(x, 4.7f, z + 0.2f), Vector3.up, cap), 6);
            foreach (var (x0, x1, z) in new[] { (3f, 7.4f, -2f), (3f, 7.4f, 4f), (9.4f, 12f, -4f), (9.4f, 12f, 4f), (3f, 8f, 8.2f) })
            {
                float top = z > 8f ? 3f : 3.2f, out_ = z == -2f || z == -4f || z == 8.2f ? -0.12f : 0.12f;
                Beam(new Vector3(x0, top, z + out_), new Vector3(x1, top, z + out_), 0.11f, cap);
            }
            // beams of the passage and the noren that hangs at its mouth
            Beam(new Vector3(7.4f, 2.68f, 0.05f), new Vector3(9.4f, 2.68f, 0.05f), 0.07f, wood); Beam(new Vector3(7.4f, 2.68f, 2.95f), new Vector3(9.4f, 2.68f, 2.95f), 0.07f, wood);
            for (int i = 0; i < 5; i++)
            {
                var at = new Vector3(7.62f + i * 0.39f, 2.42f, 0.02f);
                Panel(at, Vector3.right * 0.185f, Vector3.up * 0.26f, Vector3.back, Light(at + Vector3.back * 0.1f, Vector3.back, Raw(new Color32(46, 66, 120, 255))));
                Panel(at + new Vector3(0f, -0.02f, -0.01f), Vector3.right * 0.06f, Vector3.up * 0.06f, Vector3.back, Light(at + Vector3.back * 0.1f, Vector3.back, Raw(new Color32(230, 220, 200, 255))));
            }
            // the tea room: mats, cushions, a pot and two cups
            var mat = Raw(new Color32(168, 156, 104, 255));
            for (int i = 0; i < 4; i++) for (int j = 0; j < 4; j++) Tile(new Vector3(-11.9f + i * 1.07f, 0.012f, -4.9f + j * 1.15f), new Vector3(1.03f, 0f, 0f), new Vector3(0f, 0f, 1.11f), Vector3.up, mat * (0.8f + 0.35f * ((i + j) % 2)), still);
            foreach (float z in new[] { -4f, -1.9f }) still.Egg(new Vector3(-11.25f, 0.09f, z), new Vector3(0.32f, 0.09f, 0.32f), Light(new Vector3(-11.25f, 0.2f, z), Vector3.up, Raw(new Color32(60, 92, 140, 255))), 0.55f);
            // bunting across the yard
            var flags = new[] { new Color32(214, 80, 60, 255), new Color32(232, 190, 84, 255), new Color32(80, 140, 150, 255), new Color32(230, 224, 208, 255) };
            foreach (var (a, b) in new[] { (new Vector3(-6f, 3.2f, -5.2f), new Vector3(-2.2f, 3.2f, -8.2f)), (new Vector3(-2.2f, 3.2f, -8.2f), new Vector3(2.4f, 3.2f, -8.6f)), (new Vector3(-6f, 3.2f, -5.2f), new Vector3(1.8f, 3.2f, -1f)), (new Vector3(-6f, 3.2f, -5.2f), new Vector3(-7f, 3.2f, 2.4f)) })
            {
                int n = Mathf.RoundToInt(Vector3.Distance(a, b) / 0.34f); var last = a;
                var side = (b - a).normalized;
                for (int i = 1; i <= n; i++)
                {
                    float t = i / (float)n; var p = Vector3.Lerp(a, b, t) + Vector3.down * (Mathf.Sin(Mathf.PI * t) * 0.35f);
                    still.Tube(last, p, 0.008f, 0.008f, new Color(0.02f, 0.015f, 0.012f, 1f), 3);
                    var mid = (last + p) * 0.5f; var tint = Light(mid + Vector3.down * 0.2f, Vector3.down, Raw(flags[i % 4])) * 1.7f; tint.a = 1f;
                    int k = still.Point(mid - side * 0.11f, Vector3.back, tint); still.Point(mid + side * 0.11f, Vector3.back, tint); still.Point(mid + Vector3.down * 0.24f, Vector3.back, tint);
                    still.Faces.Add(k); still.Faces.Add(k + 1); still.Faces.Add(k + 2);
                    last = p;
                }
            }
            // the town beyond the walls, and the moon over it
            for (int i = 0; i < 46; i++)
            {
                float a = i / 46f * Mathf.PI * 2f, r = 23f + Hash(i, 0f, 0f) * 9f, high = 4f + Hash(i, 1f, 0f) * 7f, half = 1.6f + Hash(i, 2f, 0f) * 2f;
                var at = new Vector3(Mathf.Cos(a) * r, high * 0.5f, Mathf.Sin(a) * r); var turn = Quaternion.LookRotation(new Vector3(-at.x, 0f, -at.z));
                var dark = new Color(0.012f, 0.018f, 0.045f, 1f);
                still.Egg(at, new Vector3(half, high * 0.5f, half * 0.7f), dark, 0.08f, turn, 8, 4);
                still.Egg(at + Vector3.up * (high * 0.5f), new Vector3(half * 1.25f, 0.5f, half), dark * 1.8f, 0.6f, turn, 8, 6);
                for (int w = 0; w < 4; w++)
                {
                    if (Hash(i, w, 5f) < 0.45f) continue;
                    var p = at + turn * new Vector3((w % 2 - 0.5f) * half, (w / 2) * 1.3f - high * 0.1f, half * 0.72f);
                    var warm = new Color(0.55f, 0.3f, 0.1f, 1f);
                    still.Quad(p + turn * new Vector3(-0.22f, -0.3f, 0f), p + turn * new Vector3(0.22f, -0.3f, 0f), p + turn * new Vector3(0.22f, 0.3f, 0f), p + turn * new Vector3(-0.22f, 0.3f, 0f), turn * Vector3.forward, warm);
                }
            }
            still.Egg(new Vector3(-22f, 26f, 40f), Vector3.one * 2.4f, new Color(1.3f, 1.35f, 1.5f, 1f), 1f, null, 24, 14);
        }

        void Little(Solid s, Pile into)
        {
            Vector3 c = (s.Min + s.Max) * 0.5f, h = (s.Max - s.Min) * 0.5f; var paint = Raw(s.Colour);
            Color L(Vector3 p, Vector3 n, Color col) => Light(p, n, col);
            if (s.Kind == Kind.Post)
            {
                into.Tube(new Vector3(c.x, s.Min.y, c.z), new Vector3(c.x, s.Max.y, c.z), h.x, h.x * 0.85f, L(c + new Vector3(0.1f, 0f, -0.1f), Vector3.back, paint * 1.6f), 8);
                into.Egg(new Vector3(c.x, s.Max.y + 0.05f, c.z), Vector3.one * 0.08f, L(new Vector3(c.x, s.Max.y + 0.2f, c.z), Vector3.up, paint * 2f), 1f, null, 8, 6);
                return;
            }
            if (s.Tag == "awning")
            {
                // stripes that sag to the front, with a scalloped edge
                var cream = Raw(new Color32(232, 216, 182, 255)); const int Stripes = 8;
                for (int i = 0; i < Stripes; i++)
                {
                    float x0 = Mathf.Lerp(s.Min.x, s.Max.x, i / (float)Stripes), x1 = Mathf.Lerp(s.Min.x, s.Max.x, (i + 1) / (float)Stripes); var col = i % 2 == 0 ? paint * 1.25f : cream;
                    Vector3 f0 = new Vector3(x0, s.Min.y - 0.12f, s.Min.z - 0.12f), f1 = new Vector3(x1, s.Min.y - 0.12f, s.Min.z - 0.12f), b0 = new Vector3(x0, s.Max.y + 0.08f, s.Max.z), b1 = new Vector3(x1, s.Max.y + 0.08f, s.Max.z);
                    var n = new Vector3(0f, 0.93f, -0.37f);
                    into.Quad(f0, f1, b1, b0, n, L((f0 + b1) * 0.5f, n, col));
                    var under = L((f0 + f1) * 0.5f + Vector3.back * 0.2f, Vector3.back, col); var low = Vector3.down * 0.16f;
                    into.Quad(f0 + low * 0.5f, f0, f1, f1 + low * 0.5f, Vector3.back, under);
                    int k = into.Point(f0 + low * 0.5f, Vector3.back, under); into.Point((f0 + f1) * 0.5f + low, Vector3.back, under); into.Point(f1 + low * 0.5f, Vector3.back, under);
                    into.Faces.Add(k); into.Faces.Add(k + 1); into.Faces.Add(k + 2);
                }
                return;
            }
            if (s.Tag == "rail") { into.Tube(new Vector3(s.Min.x, c.y, c.z), new Vector3(s.Max.x, c.y, c.z), 0.045f, 0.045f, L(c + Vector3.up * 0.2f, Vector3.up, paint * 2f), 8); return; }
            var front = L(c + Vector3.back * (h.z + 0.2f), Vector3.back, paint); var top = L(c + Vector3.up * (h.y + 0.15f), Vector3.up, paint * 1.35f);
            into.Egg(c - Vector3.up * 0.03f, new Vector3(h.x * 0.94f, h.y * 0.94f, h.z * 0.92f), front, 0.12f, null, 16, 8);
            into.Egg(c + Vector3.up * (h.y - 0.035f), new Vector3(h.x + 0.04f, 0.04f, h.z + 0.04f), top, 0.15f, null, 16, 6);
            if (s.Tag == "crate")
                for (int i = -1; i <= 1; i += 2) into.Egg(c + new Vector3(i * (h.x - 0.07f), 0f, 0f), new Vector3(0.045f, h.y, h.z + 0.012f), L(c + Vector3.back * 0.5f, Vector3.back, paint * 0.55f), 0.2f, null, 8, 6);
            if (s.Tag == "counter")
            {
                for (int i = -4; i <= 4; i++) into.Egg(c + new Vector3(i * h.x * 0.22f, -0.04f, -h.z), new Vector3(0.016f, h.y * 0.86f, 0.012f), L(c + Vector3.back * 0.6f, Vector3.back, paint * 0.45f), 0.3f, null, 6, 4);
                var bowl = Raw(new Color32(216, 222, 226, 255)); var soup = Raw(new Color32(222, 150, 60, 255));
                for (int i = 0; i < 6; i++)
                {
                    var at = new Vector3(s.Min.x + 0.22f + i * 0.31f, s.Max.y + 0.055f, c.z - 0.05f + 0.1f * (i % 2));
                    if (i % 3 == 2)
                        for (int k = 0; k < 7; k++) into.Egg(at + new Vector3((k % 3 - 1) * 0.07f, k / 6 * 0.07f, (k / 3 - 0.5f) * 0.07f), Vector3.one * 0.045f, L(at + Vector3.up * 0.2f, Vector3.up, Raw(k % 2 == 0 ? new Color32(226, 106, 46, 255) : new Color32(150, 178, 60, 255))), 1f, null, 8, 6);
                    else
                    {
                        into.Egg(at, new Vector3(0.1f, 0.055f, 0.1f), L(at + Vector3.up * 0.2f, Vector3.up, bowl), 0.7f, null, 12, 6, 0.45f);
                        into.Egg(at + Vector3.up * 0.045f, new Vector3(0.082f, 0.012f, 0.082f), L(at + Vector3.up * 0.2f, Vector3.up, soup), 1f, null, 10, 4);
                    }
                }
            }
            if (s.Tag == "table")
            {
                var pot = c + new Vector3(0f, h.y + 0.09f, 0f); var clay = L(pot + Vector3.up * 0.2f, Vector3.up, Raw(new Color32(60, 110, 100, 255)));
                into.Egg(pot, new Vector3(0.11f, 0.09f, 0.11f), clay); into.Tube(pot, pot + new Vector3(0.18f, 0.07f, 0f), 0.022f, 0.016f, clay, 6);
                into.Egg(pot + Vector3.up * 0.1f, Vector3.one * 0.025f, clay);
                foreach (float z in new[] { -0.28f, 0.28f }) into.Egg(c + new Vector3(0f, h.y + 0.04f, z), new Vector3(0.05f, 0.045f, 0.05f), L(pot, Vector3.up, Raw(new Color32(220, 214, 196, 255))), 0.6f, null, 8, 6, 0.3f);
            }
        }

        void Lanterns(Transform parent)
        {
            var pile = new Pile(); var halo = new List<Vector3>(); var colours = new List<Color>(); var corners = new List<Vector3>(); var faces = new List<int>();
            void Glow(Vector3 at, Color colour, float size)
            {
                int k = halo.Count;
                for (int i = 0; i < 4; i++) { halo.Add(at); colours.Add(colour); corners.Add(new Vector3(i == 0 || i == 3 ? -1f : 1f, i < 2 ? -1f : 1f, size)); }
                faces.Add(k); faces.Add(k + 1); faces.Add(k + 2); faces.Add(k); faces.Add(k + 2); faces.Add(k + 3);
            }
            var dark = new Color(0.035f, 0.02f, 0.015f, 1f);
            for (int i = 0; i < Lamps.Count; i++)
            {
                var (at, colour) = Lamps[i];
                var paper = new Color(colour.r * 0.95f, colour.g * 0.75f, colour.b * 0.6f, 1f);
                pile.Egg(at, new Vector3(0.16f, 0.21f, 0.16f), paper, 0.8f, null, 14, 10);
                for (int r = -2; r <= 2; r++) pile.Egg(at + Vector3.up * (r * 0.065f), new Vector3(0.163f, 0.006f, 0.163f) * Mathf.Sqrt(1f - r * r * 0.085f), paper * 0.55f, 1f, null, 14, 4);
                pile.Egg(at + Vector3.up * 0.21f, new Vector3(0.09f, 0.035f, 0.09f), dark, 0.35f, null, 10, 6); pile.Egg(at - Vector3.up * 0.21f, new Vector3(0.08f, 0.03f, 0.08f), dark, 0.35f, null, 10, 6);
                pile.Tube(at - Vector3.up * 0.23f, at - Vector3.up * 0.36f, 0.012f, 0.004f, colour * 0.5f, 5);
                pile.Tube(at + Vector3.up * 0.22f, at + Vector3.up * 0.55f, 0.007f, 0.007f, dark, 3);
                Glow(at, new Color(colour.r, colour.g, colour.b) * 0.17f, 0.85f);
            }
            var random = new System.Random(5);
            for (int i = 0; i < 260; i++)
            {
                float a = (float)random.NextDouble() * Mathf.PI * 2f, e = 0.12f + (float)random.NextDouble() * 1.3f;
                Glow(new Vector3(Mathf.Cos(a) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Sin(a) * Mathf.Cos(e)) * 90f, new Color(0.5f, 0.6f, 0.9f) * (float)random.NextDouble(), 0.22f);
            }
            Glow(new Vector3(-22f, 26f, 40f), new Color(0.14f, 0.18f, 0.32f), 9f);
            Show("Lanterns", pile, parent);
            var mesh = new Mesh { name = "Glows", hideFlags = HideFlags.DontSave }; mesh.SetVertices(halo); mesh.SetColors(colours); mesh.SetUVs(0, corners); mesh.SetTriangles(faces, 0);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 400f); made.Add(mesh);
            var go = new GameObject("Glows", typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh; go.GetComponent<MeshRenderer>().sharedMaterial = glow;
        }

        /// <summary> Small things between the camera and the courier, or up against the lens, fade out </summary>
        public void Step(Vector3 eye, Vector3 chest, Vector3 head, float dt)
        {
            foreach (var (s, draw, fade) in small)
            {
                var box = new Bounds(); box.SetMinMax(s.Min - Vector3.one * 0.18f, s.Max + Vector3.one * 0.18f);
                bool away = box.Contains(eye) || box.SqrDistance(eye) < 0.2f;
                foreach (var point in new[] { 0, 1 })
                {
                    var d = (point == 0 ? chest : head) - eye; float far = d.magnitude;
                    if (far > 0.1f && box.IntersectRay(new Ray(eye, d / far), out float t) && t < far - 0.3f) away = true;
                }
                float next = Mathf.MoveTowards(fade[0], away ? 0.78f : 0f, dt * 4f);
                if (next == fade[0]) continue;
                fade[0] = next; block.SetFloat(Fade, next); draw.SetPropertyBlock(block);
            }
        }

        public void Dispose() { foreach (var o in made) if (o != null) Object.Destroy(o); made.Clear(); }
    }
}

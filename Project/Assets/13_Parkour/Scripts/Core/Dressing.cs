// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Gameplay.Parkour
{
    /// <summary>
    ///     The ruin around the way up: arcades, arches, a rose window, roofs with tiles gone, the belfry, sea stacks, ivy, grass and
    ///     banners. None of it collides, so each piece is kept only if it leaves every hold clear
    /// </summary>
    public sealed class Dressing
    {
        public readonly Dictionary<int, Pile> Stone = new Dictionary<int, Pile>(), Leaf = new Dictionary<int, Pile>();
        /// <summary> Feet of stone in the sea, x z and half widths, for the foam </summary>
        public readonly List<Vector4> Shores = new List<Vector4>();
        readonly List<Ledge> ledges; readonly System.Random random = new System.Random(5);

        static readonly Color Pale = new Color(0.46f, 0.37f, 0.25f), Warm = new Color(0.34f, 0.25f, 0.17f), Old = new Color(0.25f, 0.19f, 0.14f), Dark = new Color(0.028f, 0.022f, 0.022f),
            Tile = new Color(0.36f, 0.12f, 0.06f), Bronze = new Color(0.36f, 0.22f, 0.07f), Timber = new Color(0.14f, 0.08f, 0.045f), Grass = new Color(0.16f, 0.22f, 0.045f),
            Ivy = new Color(0.055f, 0.13f, 0.035f), Cypress = new Color(0.022f, 0.07f, 0.04f), Red = new Color(0.32f, 0.035f, 0.025f), Ochre = new Color(0.72f, 0.36f, 0.05f);

        float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
        Color Shade(Color c, float a = 0.14f) { var o = c * R(1f - a, 1f + a); o.a = 1f; return o; }
        static int Chunk(Vector3 p) => Mathf.Clamp(Mathf.FloorToInt(p.x / 20f), -3, 9);
        static Pile Of(Dictionary<int, Pile> of, int key) { if (!of.TryGetValue(key, out var s)) of[key] = s = new Pile(); return s; }

        /// <summary> Keeps a piece if no point of it is in front of a hold </summary>
        void Keep(Dictionary<int, Pile> into, Pile piece)
        {
            if (piece.Points.Count == 0) return;
            foreach (var p in piece.Points) if (Masonry.InTheWay(ledges, p)) return;
            Of(into, Chunk(piece.Points[0])).Add(piece);
        }

        void Block(Vector3 at, Vector3 half, Quaternion turn, Color c, float moss = 0.6f, float courses = 0f) { var s = new Pile(); s.Block(at, half, turn, c, moss, courses); Keep(Stone, s); }
        void Lathe(Vector3 at, Vector2[] profile, int sides, Color c, float courses = 0f) { var s = new Pile(); s.Lathe(at, profile, sides, c, courses); Keep(Stone, s); }

        /// <summary> An arch of wedge stones in the plane spanned by right and up; some may have fallen </summary>
        void Arch(Vector3 centre, Vector3 right, float radius, float thick, float deep, int stones, float fallen, Color c)
        {
            var depth = Vector3.Cross(right, Vector3.up);
            for (int i = 0; i < stones; i++)
            {
                if (random.NextDouble() < fallen) continue;
                float t = Mathf.PI * (i + 0.5f) / stones; var out_ = right * Mathf.Cos(t) + Vector3.up * Mathf.Sin(t);
                var turn = Q.Look(depth, out_);
                Block(centre + out_ * (radius + thick * 0.5f), new Vector3(radius * Mathf.PI / stones * 0.52f, thick * 0.5f, deep * R(0.45f, 0.55f)), turn, Shade(c), 0.5f);
            }
        }

        void Column(Vector3 foot, float high, float r, bool capital)
        {
            Block(foot + Vector3.up * 0.09f, new Vector3(r * 1.5f, 0.09f, r * 1.5f), Quaternion.identity, Shade(Warm));
            Lathe(foot, new[] { new Vector2(r * 1.2f, 0.18f), new Vector2(r, 0.3f), new Vector2(r * 0.86f, high - 0.22f), new Vector2(r * 1.1f, high - 0.12f) }, 10, Shade(Pale), 0.5f);
            if (capital) Block(foot + Vector3.up * (high - 0.06f), new Vector3(r * 1.45f, 0.07f, r * 1.45f), Quaternion.identity, Shade(Pale));
            else Block(foot + Vector3.up * high, new Vector3(r * 0.8f, 0.09f, r * 0.8f), Q.E(new Vector3(R(-20f, 20f), R(0f, 90f), R(-20f, 20f))), Shade(Pale));
        }

        /// <summary> Columns against the cliff, arches over them and what is left of a roof of tiles </summary>
        void Arcade(float x0, float floor, int bays, float span, float high)
        {
            for (int i = 0; i <= bays; i++) Column(new Vector3(x0 + i * span, floor, -0.34f), high, 0.17f, true);
            for (int i = 0; i < bays; i++)
            {
                var mid = new Vector3(x0 + (i + 0.5f) * span, floor + high, -0.3f);
                Arch(mid, Vector3.right, span * 0.5f - 0.2f, 0.28f, 0.36f, 9, i == bays - 1 ? 0.4f : 0.06f, Pale);
                Block(new Vector3(mid.x, floor + high * 0.5f, -0.012f), new Vector3(span * 0.5f - 0.35f, high * 0.5f, 0.008f), Quaternion.identity, Dark, 0f);
                Fan(mid + Vector3.forward * 0.29f, Vector3.right, Vector3.back, span * 0.5f - 0.3f, Dark);
            }
            Roof(new Vector3(x0 - 0.3f, floor + high + span * 0.5f + 0.75f, -0.02f), Vector3.right, new Vector3(0f, -0.55f, -0.83f), bays * span + 0.6f, 1.15f, 0.28f);
        }

        /// <summary> Rows of clay tiles down a slope, over rafters; some are gone </summary>
        void Roof(Vector3 corner, Vector3 along, Vector3 down, float wide, float run, float gone)
        {
            down = down.normalized; var n = Vector3.Cross(along, down).normalized; if (n.y < 0f) n = -n;
            var turn = Q.Look(down, n); var tiles = new Pile();
            for (float x = 0.3f; x < wide; x += 1.1f) Block(corner + along * x + down * (run * 0.5f) - n * 0.07f, new Vector3(0.05f, 0.05f, run * 0.55f), turn, Shade(Timber), 0f);
            for (int row = 0; row * 0.24f < run; row++)
                for (float x = 0.12f + (row % 2) * 0.1f; x < wide; x += 0.23f)
                {
                    if (random.NextDouble() < gone * (0.4f + 1.2f * row * 0.24f / run)) continue;
                    var p = corner + along * x + down * (0.14f + row * 0.24f) + n * (0.02f + R(0f, 0.012f));
                    var side = along * 0.105f; var len = down * 0.14f;
                    var clay = Shade(Tile, 0.3f); tiles.Quad(p - side - len, p + side - len, p + side + len + n * 0.02f, p - side + len + n * 0.02f, n, clay, new Vector2(0.25f, 0f));
                    // and their underside, seen from the terrace
                    tiles.Quad(p - side - len - n * 0.015f, p + side - len - n * 0.015f, p + side + len, p - side + len, -n, clay * 0.6f, Vector2.zero);
                }
            Keep(Stone, tiles);
        }

        void Rose(Vector3 at, float r)
        {
            var disc = new Pile(); int k = disc.Point(at + Vector3.forward * 0.12f, Vector3.back, Dark, Vector2.zero);
            for (int i = 0; i <= 24; i++) { float t = i * Mathf.PI / 12f; disc.Point(at + new Vector3(Mathf.Cos(t) * r, Mathf.Sin(t) * r, 0.12f), Vector3.back, Dark, Vector2.zero); }
            for (int i = 0; i < 24; i++) disc.Tri(k, k + 1 + i, k + 2 + i);
            Keep(Stone, disc);
            void Ring(float radius, float thick, float deep, int count)
            {
                for (int i = 0; i < count; i++)
                {
                    float t = i * Mathf.PI * 2f / count; var out_ = new Vector3(Mathf.Cos(t), Mathf.Sin(t), 0f);
                    Block(at + out_ * radius, new Vector3(radius * Mathf.PI / count * 1.04f, thick, deep), Q.Look(Vector3.forward, out_), Shade(Pale), 0.3f);
                }
            }
            Ring(r, 0.2f, 0.22f, 28); Ring(r + 0.34f, 0.12f, 0.12f, 28); Ring(r * 0.34f, 0.07f, 0.1f, 12);
            for (int i = 0; i < 12; i++)
            {
                float t = i * Mathf.PI / 6f; var out_ = new Vector3(Mathf.Cos(t), Mathf.Sin(t), 0f); var turn = Q.Look(Vector3.forward, out_);
                Block(at + out_ * (r * 0.64f), new Vector3(0.05f, r * 0.31f, 0.07f), turn, Shade(Pale), 0f);
                float u = t + Mathf.PI / 12f; var mid = new Vector3(Mathf.Cos(u), Mathf.Sin(u), 0f);
                Arch(at + mid * (r * 0.74f), Vector3.right, r * 0.11f, 0.06f, 0.1f, 5, 0f, Pale);
            }
        }

        /// <summary> A wall left standing with tall windows, its top broken </summary>
        void Ruin(Vector3 at, int bays, float high)
        {
            for (int i = 0; i <= bays; i++)
            {
                float x = at.x + i * 2.4f, h = high * R(0.6f, 1.25f);
                Block(new Vector3(x, at.y + h * 0.5f, at.z), new Vector3(0.45f, h * 0.5f, 0.45f), Quaternion.identity, Shade(Warm), 0.8f, 1f);
                Block(new Vector3(x + R(-0.15f, 0.15f), at.y + h + 0.18f, at.z), new Vector3(R(0.2f, 0.4f), 0.2f, 0.4f), Q.E(new Vector3(0f, R(-10f, 10f), R(-12f, 12f))), Shade(Warm), 1f);
                if (i < bays) Arch(new Vector3(x + 1.2f, at.y + high * 0.55f, at.z), Vector3.right, 0.75f, 0.3f, 0.6f, 9, 0.12f, Pale);
            }
        }

        /// <summary> A flat half disc standing on its straight side </summary>
        void Fan(Vector3 at, Vector3 right, Vector3 n, float radius, Color c)
        {
            var fan = new Pile(); int k = fan.Point(at, n, c, Vector2.zero);
            for (int i = 0; i <= 10; i++) { float t = i * Mathf.PI / 10f; fan.Point(at + right * (Mathf.Cos(t) * radius) + Vector3.up * (Mathf.Sin(t) * radius), n, c, Vector2.zero); }
            for (int i = 0; i < 10; i++) fan.Tri(k, k + 1 + i, k + 2 + i);
            Keep(Stone, fan);
        }

        /// <summary> A blind window: a dark opening under its arch, on a wall that looks along n </summary>
        void Window(Vector3 at, Vector3 n, float half, float high)
        {
            var right = Vector3.Cross(Vector3.up, -n).normalized; var turn = Q.Look(-n, Vector3.up);
            Block(at + n * 0.008f, new Vector3(half, high * 0.5f, 0.008f), turn, Dark, 0f);
            var top = at + Vector3.up * (high * 0.5f) + n * 0.01f; Fan(top, right, n, half, Dark);
            Arch(top, right, half, 0.14f, 0.14f, 9, 0.05f, Pale);
            Block(at - Vector3.up * (high * 0.5f + 0.06f) + n * 0.05f, new Vector3(half + 0.14f, 0.06f, 0.07f), turn, Shade(Pale));
            for (int s = -1; s <= 1; s += 2) Block(at + right * (s * (half + 0.06f)) + n * 0.02f, new Vector3(0.06f, high * 0.5f, 0.05f), turn, Shade(Pale), 0f);
        }

        void Belfry()
        {
            const float top = 25.8f;
            foreach (var (x, z) in new[] { (73.6f, -6.4f), (78.4f, -6.4f), (73.6f, -1.6f), (78.4f, -1.6f) })
            {
                Block(new Vector3(x, top + 1.9f, z), new Vector3(0.3f, 1.9f, 0.3f), Quaternion.identity, Shade(Pale), 0.4f, 1f);
                Block(new Vector3(x, top + 3.85f, z), new Vector3(0.42f, 0.1f, 0.42f), Quaternion.identity, Shade(Pale));
            }
            for (int s = 0; s < 2; s++)
            {
                Arch(new Vector3(76f, top + 2.4f, -6.4f + s * 4.8f), Vector3.right, 2.1f, 0.3f, 0.4f, 13, 0f, Pale);
                Arch(new Vector3(73.6f + s * 4.8f, top + 2.4f, -4f), Vector3.forward, 2.1f, 0.3f, 0.4f, 13, s * 0.2f, Pale);
            }
            var peak = new Vector3(76f, top + 7.6f, -4f);
            Vector3[] eave = { new Vector3(73f, top + 4.7f, -7f), new Vector3(79f, top + 4.7f, -7f), new Vector3(79f, top + 4.7f, -1f), new Vector3(73f, top + 4.7f, -1f) };
            var roof = new Pile();
            for (int side = 0; side < 4; side++)
            {
                Vector3 a = eave[side], b = eave[(side + 1) % 4]; var n = Vector3.Cross(peak - a, b - a).normalized; if (n.y < 0f) n = -n;
                const int rows = 9;
                for (int row = 0; row < rows; row++)
                {
                    float k0 = row / (float)rows, k1 = (row + 1f) / rows; int count = Mathf.Max(1, Mathf.RoundToInt(6f * (1f - k0) / 0.45f));
                    for (int i = 0; i < count; i++)
                    {
                        if (random.NextDouble() < (side == 3 ? 0.22 : 0.07)) continue;
                        Vector3 l0 = Vector3.Lerp(a, peak, k0), r0 = Vector3.Lerp(b, peak, k0), l1 = Vector3.Lerp(a, peak, k1), r1 = Vector3.Lerp(b, peak, k1);
                        float u = i / (float)count, v = (i + 0.92f) / count;
                        roof.Quad(Vector3.Lerp(l0, r0, u) + n * 0.05f, Vector3.Lerp(l0, r0, v) + n * 0.05f, Vector3.Lerp(l1, r1, v), Vector3.Lerp(l1, r1, u), n, Shade(Tile, 0.3f), Vector2.zero);
                    }
                }
                Block((a + peak) * 0.5f, new Vector3(0.07f, 0.07f, (peak - a).magnitude * 0.5f), Q.Look(peak - a, Vector3.up), Shade(Timber), 0f);
                Block((a + b) * 0.5f, new Vector3(0.12f, 0.12f, 3f), Q.Look(b - a, Vector3.up), Shade(Timber), 0f);
            }
            Keep(Stone, roof);
            Block(peak + Vector3.up * 0.6f, new Vector3(0.05f, 0.65f, 0.05f), Quaternion.identity, Bronze, 0f);
            Block(peak + Vector3.up * 0.9f, new Vector3(0.3f, 0.05f, 0.05f), Quaternion.identity, Bronze, 0f);
            Block(new Vector3(75f, top + 3.6f, -4f), new Vector3(1.7f, 0.12f, 0.12f), Quaternion.identity, Shade(Timber), 0f);
        }

        /// <summary> A stack left standing in the sea: beds that jut and draw back, gullies down its sides and grass on its head </summary>
        void Stack(float x, float z, float r, float top)
        {
            var rock = new Pile(); float y = -24f, h = top - y; const int Rings = 11;
            var profile = new Vector2[Rings + 1];
            for (int i = 0; i < Rings; i++)
            {
                float k = i / (float)(Rings - 1);
                profile[i] = new Vector2(r * (1.25f - 0.8f * k) * R(0.82f, 1.14f), y + h * k);
            }
            profile[Rings] = new Vector2(0f, top + r * 0.08f);
            rock.Lathe(new Vector3(x, 0f, z), profile, 13, Shade(Masonry.Cliff), -1f);
            for (int i = 0; i < rock.Points.Count; i++)
            {
                var p = rock.Points[i]; float turn = Mathf.Atan2(p.z - z, p.x - x);
                float k = 1f + 0.22f * Mathf.Sin(turn * 3f + x) + 0.12f * Mathf.Sin(turn * 7f + z + p.y * 0.4f) + 0.2f * (Masonry.Hash(Mathf.Round(turn * 2f), Mathf.Round(p.y), x) - 0.5f);
                var moved = new Vector3(x + (p.x - x) * k, p.y, z + (p.z - z) * k); rock.Points[i] = moved;
                // green where it levels off at the top
                if (moved.y > top - h * 0.06f) rock.Colours[i] = new Color(Grass.r * 0.8f, Grass.g * 0.8f, Grass.b * 0.8f, 1f);
            }
            Keep(Stone, rock); Shores.Add(new Vector4(x, z, r * 1.25f, r * 1.25f));
            for (int i = 0; i < 14; i++) { float t = R(0f, 6.28f), d = R(0f, r * 0.4f); Tuft(new Vector3(x + Mathf.Cos(t) * d, top - 0.05f, z + Mathf.Sin(t) * d), R(0.4f, 0.9f)); }
        }

        // ───────────────────────────── Things that live ─────────────────────────────

        void Tri(Pile s, Vector3 a, Vector3 b, Vector3 c, Vector3 n, Color colour, float swayA, float swayB, float swayC, float own)
        {
            int k = s.Point(a, n, colour, new Vector2(swayA, own)); s.Point(b, n, colour, new Vector2(swayB, own)); s.Point(c, n, colour, new Vector2(swayC, own));
            s.Faces.Add(k); s.Faces.Add(k + 1); s.Faces.Add(k + 2);
        }

        public void Tuft(Vector3 at, float size)
        {
            var s = new Pile(); float own = R(0f, 1f);
            for (int i = 0; i < 6; i++)
            {
                var root = at + new Vector3(R(-0.09f, 0.09f), 0f, R(-0.09f, 0.09f)) * (size * 4f); var lean = new Vector3(R(-0.4f, 0.4f), 1f, R(-0.4f, 0.4f)).normalized; var side = Vector3.Cross(lean, new Vector3(R(-1f, 1f), 0f, R(-1f, 1f))).normalized * 0.018f;
                Tri(s, root - side, root + side, root + lean * (size * R(0.6f, 1.3f)), new Vector3(lean.x, 0.6f, lean.z - 0.4f).normalized, Shade(Grass, 0.35f), 0f, 0f, 0.8f, own);
            }
            Keep(Leaf, s);
        }

        void Blade(Pile s, Vector3 p, Vector3 n, float size, Color c, float sway)
        {
            var up = (Vector3.up + new Vector3(R(-1f, 1f), R(-1f, 1f), R(-1f, 1f)) * 0.8f).normalized; var side = Vector3.Cross(n, up).normalized * (size * 0.34f); var tip = up * size;
            float own = R(0f, 1f); c = Shade(c, 0.4f);
            Tri(s, p - tip * 0.6f, p - side, p + tip * 0.7f, n, c, 0f, sway * 0.5f, sway, own);
            Tri(s, p - tip * 0.6f, p + tip * 0.7f, p + side, n, c, 0f, sway, sway * 0.5f, own);
        }

        public void Bush(Vector3 at, float r, int leaves)
        {
            for (int i = 0; i < leaves; i++)
            {
                var d = new Vector3(R(-1f, 1f), R(0f, 1f), R(-1f, 1f)); if (d.sqrMagnitude > 1f) { i--; continue; }
                var s = new Pile(); Blade(s, at + d * r, (d + Vector3.up * 0.4f).normalized, R(0.09f, 0.16f), Ivy * R(1f, 1.9f), 0.5f); Keep(Leaf, s);
            }
        }

        /// <summary> Ivy creeping over a wall that looks along n </summary>
        public void Creeper(Vector3 at, Vector3 n, float wide, float high, int leaves)
        {
            var right = Vector3.Cross(Vector3.up, n).normalized; var p = Vector3.zero;
            for (int i = 0; i < leaves; i++)
            {
                if (i % 28 == 0) p = new Vector3(R(-0.5f, 0.5f) * wide, R(0.2f, 0.5f) * high, 0f);
                p += new Vector3(R(-0.16f, 0.16f), R(-0.17f, 0.06f), 0f);
                var s = new Pile(); Blade(s, at + right * p.x + Vector3.up * p.y + n * R(0.02f, 0.09f), (n + Vector3.up * 0.3f).normalized, R(0.07f, 0.14f), Ivy, 0.25f); Keep(Leaf, s);
            }
        }

        void Tree(Vector3 at, float high)
        {
            for (int i = 0; i < 260; i++)
            {
                float k = R(0.05f, 1f), t = R(0f, 6.28f), r = high * 0.13f * Mathf.Sin(Mathf.PI * Mathf.Min(0.95f, k * 0.8f + 0.12f)) * R(0.7f, 1f);
                var out_ = new Vector3(Mathf.Cos(t), 0f, Mathf.Sin(t)); var s = new Pile();
                Blade(s, at + out_ * r + Vector3.up * (k * high), (out_ + Vector3.up).normalized, high * 0.075f * (1.1f - k * 0.5f), Cypress, 0.7f * k); Keep(Leaf, s);
            }
        }

        /// <summary> A torn banner hanging from a pole on a wall that looks along n </summary>
        void Banner(Vector3 top, Vector3 n, float wide, float high)
        {
            var right = Vector3.Cross(Vector3.up, n).normalized; var cloth = new Pile(); const int across = 6, down = 12; float own = R(0f, 1f);
            for (int j = 0; j <= down; j++)
                for (int i = 0; i <= across; i++)
                {
                    float u = i / (float)across, v = j / (float)down, torn = j == down ? R(-0.28f, 0.12f) : 0f;
                    var p = top + right * ((u - 0.5f) * wide) - Vector3.up * (v * high + torn) + n * (0.09f + Mathf.Sin(u * 9f + v * 3f) * 0.05f * v);
                    bool band = Mathf.Abs(u - 0.5f) < 0.1f || (v > 0.18f && v < 0.26f);
                    cloth.Point(p, n, band ? Ochre * 0.7f + Color.black * 0.3f : Red * (0.85f + 0.3f * Masonry.Hash(i, j, 3f)), new Vector2(v * v * 2.6f, own + u * 0.3f));
                }
            for (int j = 0; j < down; j++)
                for (int i = 0; i < across; i++)
                {
                    if (j > down - 4 && random.NextDouble() < 0.16) continue;
                    int k = j * (across + 1) + i; cloth.Tri(k, k + 1, k + across + 2); cloth.Tri(k, k + across + 2, k + across + 1);
                }
            Keep(Leaf, cloth);
            Block(top + n * 0.08f + Vector3.up * 0.04f, new Vector3(wide * 0.62f, 0.035f, 0.035f), Q.Look(n, Vector3.up), Timber, 0f);
        }

        /// <summary> A strip of ochre cloth tied where a climb begins </summary>
        void Mark(Vector3 at, Vector3 n)
        {
            var right = Vector3.Cross(Vector3.up, n).normalized; var s = new Pile();
            for (int i = 0; i < 2; i++)
            {
                var a = at + right * (i * 0.07f) + n * 0.02f; var b = a - Vector3.up * (0.42f - i * 0.12f) + n * 0.05f;
                Tri(s, a - right * 0.03f, a + right * 0.03f, b + right * 0.03f, n, Ochre, 0f, 0f, 1f, i * 0.5f); Tri(s, a - right * 0.03f, b + right * 0.03f, b - right * 0.03f, n, Ochre, 0f, 1f, 1f, i * 0.5f);
            }
            Of(Leaf, Chunk(at)).Add(s);
        }

        void Line(Vector3 a, Vector3 b, float sag)
        {
            var last = a;
            for (int i = 1; i <= 12; i++)
            {
                var p = Vector3.Lerp(a, b, i / 12f) - Vector3.up * (Mathf.Sin(Mathf.PI * i / 12f) * sag);
                Block((last + p) * 0.5f, new Vector3(0.022f, 0.022f, (p - last).magnitude * 0.5f), Q.Look(p - last, Vector3.up), Timber, 0f); last = p;
            }
        }

        // ───────────────────────────── The monastery ─────────────────────────────

        public Dressing(List<Ledge> ledges) => this.ledges = ledges;

        public static Dressing Monastery(List<Ledge> ledges)
        {
            var d = new Dressing(ledges);
            d.Arcade(-7.4f, 0f, 4, 2.7f, 2.5f);
            // Corbels that carry the low lintel out of the cliff
            for (int k = 0; k < 3; k++) d.Block(new Vector3(7.5f, 6.6f - k * 0.02f + k * 0.45f, -0.5f - k * 0.55f), new Vector3(0.36f, 0.22f, 0.5f + k * 0.55f), Quaternion.identity, d.Shade(Warm), 0.6f, 1f);
            d.Arcade(42.2f, 10f, 3, 2.9f, 3.1f);
            for (int i = 0; i < 9; i++) d.Window(new Vector3(-20f + i * 4.2f, 11.5f + (i % 2) * 0.3f, 0f), Vector3.back, 0.8f, 2.6f);
            for (int i = 0; i < 6; i++) d.Window(new Vector3(17f + i * 2.9f, 15f, 0f), Vector3.back, 0.6f, 2f);
            d.Rose(new Vector3(45.6f, 20.5f, -0.2f), 2.6f);
            for (int i = 0; i < 3; i++) d.Window(new Vector3(51f + i * 2.6f, 20f, 0f), Vector3.back, 0.65f, 3f);
            // Buttresses up the far cliff
            foreach (float x in new[] { -12f, -24f, 41.6f, 57.4f })
                for (int k = 0; k < 4; k++) d.Block(new Vector3(x, k * 5.2f + (x > 0f ? 13f : 2f), -0.5f + k * 0.11f), new Vector3(0.6f - k * 0.07f, 2.6f, 0.55f - k * 0.11f), Quaternion.identity, d.Shade(Old), 0.7f, 1f);
            // What is left up there
            d.Ruin(new Vector3(-22f, 30f, 1.4f), 6, 5.5f); d.Ruin(new Vector3(18f, 30f, 1.2f), 5, 6.5f); d.Ruin(new Vector3(43f, 40f, 1.5f), 5, 5f);
            foreach (var (x, y, z) in new[] { (-3f, 30f, 1f), (0.5f, 30f, 1.3f), (15f, 30f, 2f), (33f, 30f, 1f), (56f, 40f, 2f) }) d.Tree(new Vector3(x, y, z), d.R(3.5f, 5.5f));
            d.Roof(new Vector3(9f, 33.4f, 3f), Vector3.right, new Vector3(0f, -0.5f, -0.8f), 7f, 3.4f, 0.3f);
            // What is left of a vault: ribs across and along, open to the sky
            for (int i = 0; i < 4; i++)
            {
                float x = 8f + i * 3.4f;
                foreach (float z in new[] { 0.6f, 4.4f }) d.Column(new Vector3(x, 30f, z), 3.2f, 0.22f, true);
                d.Arch(new Vector3(x, 33.2f, 2.5f), Vector3.forward, 1.75f, 0.24f, 0.3f, 11, i * 0.12f, Pale);
                if (i < 3) { d.Arch(new Vector3(x + 1.7f, 33.2f, 0.6f), Vector3.right, 1.55f, 0.24f, 0.3f, 11, 0.15f, Pale); d.Arch(new Vector3(x + 1.7f, 33.2f, 4.4f), Vector3.right, 1.55f, 0.24f, 0.3f, 11, 0.3f, Pale); }
            }
            // The tower: windows, the belfry and its bell
            foreach (float y in new[] { -6f, 4f, 11f, 22.4f }) { d.Window(new Vector3(77.2f, y, -7f), Vector3.back, 0.45f, 1.5f); d.Window(new Vector3(73f, y - 2f, -2f), Vector3.left, 0.4f, 1.3f); }
            foreach (float y in new[] { 0.2f, 9f, 21f }) d.Block(new Vector3(77.4f, y, -7.05f), new Vector3(1.66f, 0.14f, 0.07f), Quaternion.identity, d.Shade(Pale));
            d.Belfry();
            // Fallen drums and stubs at the seaward edge, too low to hide anyone
            foreach (float x in new[] { -6.8f, -3.1f, 1.6f, 3.4f }) d.Column(new Vector3(x, 0f, -4.66f), d.R(0.35f, 0.55f), 0.17f, false);
            foreach (var (x, y) in new[] { (43f, 10f), (45.6f, 10f), (48.6f, 10f) }) d.Column(new Vector3(x, y, -7.5f), d.R(0.35f, 0.6f), 0.19f, false);
            for (int i = 0; i < 70; i++)
            {
                float x = d.R(-7.8f, 10.6f), z = d.random.Next(2) == 0 ? d.R(-4.95f, -4.6f) : d.R(-0.22f, -0.04f); if (x > 4.4f && x < 5f) continue;
                d.Block(new Vector3(x, x > 4.6f ? 1.92f : 0.02f, z), new Vector3(d.R(0.03f, 0.11f), d.R(0.02f, 0.05f), d.R(0.03f, 0.1f)), Q.E(new Vector3(d.R(-15f, 15f), d.R(0f, 180f), d.R(-15f, 15f))), d.Shade(Warm), 0.3f);
            }
            // The sea's own stone
            d.Stack(-16f, -34f, 4.5f, -3f); d.Stack(2f, -52f, 3f, -9f); d.Stack(28f, -30f, 3.4f, -7f); d.Stack(46f, -46f, 5.5f, 3f); d.Stack(63f, -26f, 3f, -5f); d.Stack(96f, -20f, 6f, 8f); d.Stack(120f, 14f, 11f, 16f);
            d.Stack(160f, -95f, 22f, -2f);
            for (int i = 0; i < 5; i++)
            {
                float x = 148f + i * 6.5f, h = d.R(9f, 20f) + (i == 3 ? 12f : 0f);
                d.Block(new Vector3(x, -3f + h * 0.5f, -95f), new Vector3(1.9f, h * 0.5f, 2f), Quaternion.identity, d.Shade(Old), 0f, 1f);
                if (i < 4) d.Arch(new Vector3(x + 3.25f, 2f, -95f), Vector3.right, 1.8f, 1f, 1.2f, 7, 0.1f, Old);
                if (i == 3) d.Lathe(new Vector3(x, -3f + h, -95f), new[] { new Vector2(2.6f, 0f), new Vector2(0f, 6f) }, 8, Tile);
            }
            d.Line(new Vector3(73.3f, 29.4f, -6.4f), new Vector3(57.6f, 40f, -0.2f), 2.2f); d.Line(new Vector3(34f, 29.5f, 0f), new Vector3(41.4f, 33f, 0f), 1.4f);
            // Green
            for (float x = 42f; x < 57f; x += d.R(0.5f, 1.4f)) d.Tuft(new Vector3(x, 40f, d.R(0.1f, 0.9f)), d.R(0.3f, 0.7f));
            foreach (float z in new[] { -4.9f, -0.14f }) for (float x = -7.8f; x < 10.8f; x += d.R(0.25f, 0.8f)) d.Tuft(new Vector3(x, x > 4.6f ? 1.9f : 0f, z + d.R(-0.06f, 0.06f)), d.R(0.12f, 0.3f));
            for (float x = 41.4f; x < 54.8f; x += d.R(0.3f, 0.9f)) { d.Tuft(new Vector3(x, x > 49.5f ? 11.8f : 10f, -7.85f), d.R(0.12f, 0.28f)); d.Tuft(new Vector3(x, x > 49.5f ? 11.8f : 10f, -0.16f), d.R(0.1f, 0.3f)); }
            for (float x = -29f; x < 33f; x += d.R(0.5f, 1.3f)) d.Tuft(new Vector3(x, 30f, d.R(0.1f, 0.8f)), d.R(0.25f, 0.6f));
            foreach (var (x, y, z, r) in new[] { (-7.6f, 0f, -0.5f, 0.45f), (10.4f, 1.9f, -0.4f, 0.4f), (15.8f, 3.3f, -0.35f, 0.35f), (54.4f, 11.8f, -0.5f, 0.5f), (-14f, 30f, 0.5f, 1f), (9f, 30f, 0.4f, 0.9f), (26f, 30f, 0.6f, 1.2f), (48f, 40f, 0.6f, 1.1f) })
                d.Bush(new Vector3(x, y, z), r, 90);
            foreach (var (x, y, w, h, count) in new[] { (-17f, 8f, 5f, 8f, 420), (1.5f, 7.5f, 4f, 5f, 260), (13f, 11f, 4f, 6f, 320), (23f, 12f, 5f, 6f, 320), (32f, 18f, 3f, 9f, 300), (42.6f, 25f, 3f, 9f, 300), (55f, 16f, 4f, 7f, 300), (-6f, 24f, 9f, 8f, 420), (20f, 27f, 9f, 5f, 320) })
                d.Creeper(new Vector3(x, y, 0f), Vector3.back, w, h, count);
            d.Creeper(new Vector3(78f, 14f, -7f), Vector3.back, 2f, 9f, 220);
            d.Banner(new Vector3(-4.7f, 9.2f, 0f), Vector3.back, 1.3f, 3.6f); d.Banner(new Vector3(12.8f, 9.4f, 0f), Vector3.back, 1.2f, 3.2f);
            d.Banner(new Vector3(49.6f, 18f, 0f), Vector3.back, 1.2f, 3.4f); d.Banner(new Vector3(77.8f, 24.6f, -7f), Vector3.back, 1.1f, 3.8f);
            d.Mark(new Vector3(17.5f, 5.5f, -0.18f), Vector3.back); d.Mark(new Vector3(72.82f, 13f, -4.9f), Vector3.left); d.Mark(new Vector3(75.5f, 18.6f, -9.82f), Vector3.back);
            d.Shores.Add(new Vector4(2f, 8f, 32f, 8f)); d.Shores.Add(new Vector4(49.6f, 6f, 8.4f, 14f)); d.Shores.Add(new Vector4(1.5f, -2.5f, 9.5f, 2.5f)); d.Shores.Add(new Vector4(17.4f, -2f, 2f, 2f));
            d.Shores.Add(new Vector4(29.3f, -0.8f, 1.3f, 0.8f)); d.Shores.Add(new Vector4(29.7f, -6f, 1.5f, 1.2f)); d.Shores.Add(new Vector4(76f, -4f, 3f, 3f)); d.Shores.Add(new Vector4(77.2f, -11.2f, 1.8f, 1.2f));
            return d;
        }
    }
}

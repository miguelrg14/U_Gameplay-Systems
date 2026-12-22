// Miguel Rodríguez Gallego
using System.Collections.Generic;
using Gameplay.Shared;
using UnityEngine;

namespace Gameplay.Inventory
{
    /// <summary> Draws each kind with flat shapes, in cells of its own shape with y down, turned as it is in the bag </summary>
    public sealed class Icons
    {
        readonly ShapeBatch s;
        readonly List<Vector3> points = new List<Vector3>();
        Vector2 origin; float cell, w, h; int turn; float fade;

        public Icons(ShapeBatch shapes) { s = shapes; }

        static Color C(int hex) => ((Color)new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255)).linear;
        static readonly Color Wood = C(0x9A6B3F), WoodDark = C(0x6E4828), Steel = C(0xC4CEDB), SteelDark = C(0x7D8AA0), Gold = C(0xF0BE4B), GoldDark = C(0xB37F26), Leather = C(0xA8683C), LeatherDark = C(0x74432A),
            Green = C(0x6CBF5A), GreenDark = C(0x3D8443), Glass = C(0xBFE3EE), Red = C(0xE0505A), RedDark = C(0xA02F45), Violet = C(0xB488F5), VioletDark = C(0x7A4CC8), Stone = C(0x858B99), StoneDark = C(0x5C6170), Crust = C(0xD9964A), CrustLight = C(0xF3CB87), White = C(0xF5F7FF);

        Vector3 P(float x, float y)
        {
            float ww = w, hh = h;
            for (int t = 0; t < turn; t++) { float n = hh - y; y = x; x = n; (ww, hh) = (hh, ww); }
            return new Vector3(origin.x + x * cell, origin.y - y * cell);
        }

        void Poly(Color c, params float[] xy) { c.a = fade; points.Clear(); for (int i = 0; i < xy.Length; i += 2) points.Add(P(xy[i], xy[i + 1])); s.ConvexPolygon(points, c); }
        void Bar(Color c, float x0, float y0, float x1, float y1, float wide) { c.a = fade; s.ThickLine(P(x0, y0), P(x1, y1), wide * cell, c); }
        void Dot(Color c, float x, float y, float r) { c.a = fade; s.Disc(P(x, y), r * cell, c, 20); }
        void Arc(Color c, float x, float y, float rx, float ry, float from, float to, float wide)
        {
            for (int i = 0; i < 12; i++)
            {
                float a = Mathf.Lerp(from, to, i / 12f) * Mathf.Deg2Rad, b = Mathf.Lerp(from, to, (i + 1.15f) / 12f) * Mathf.Deg2Rad;
                Bar(c, x + Mathf.Cos(a) * rx, y + Mathf.Sin(a) * ry, x + Mathf.Cos(b) * rx, y + Mathf.Sin(b) * ry, wide);
            }
        }

        /// <param name="corner"> Top left corner of the shape as turned </param>
        public void Draw(Kind k, Vector2 corner, float size, int turned = 0, float alpha = 1f)
        {
            origin = corner; cell = size; turn = turned; w = k.Size[0].x; h = k.Size[0].y; fade = alpha;
            if (k == Goods.Stick) { Bar(WoodDark, 0.62f, 0.2f, 0.42f, 1.82f, 0.24f); Bar(Wood, 0.59f, 0.2f, 0.39f, 1.82f, 0.13f); Bar(WoodDark, 0.5f, 0.95f, 0.76f, 0.66f, 0.12f); }
            else if (k == Goods.Ore) { Poly(StoneDark, 0.14f, 0.62f, 0.3f, 0.28f, 0.62f, 0.18f, 0.86f, 0.44f, 0.84f, 0.76f, 0.5f, 0.86f, 0.2f, 0.82f); Poly(Stone, 0.3f, 0.3f, 0.6f, 0.22f, 0.72f, 0.46f, 0.44f, 0.56f); Dot(GoldDark, 0.4f, 0.68f, 0.09f); Dot(Gold, 0.66f, 0.62f, 0.08f); Dot(Gold, 0.52f, 0.38f, 0.06f); }
            else if (k == Goods.Hide) { Poly(LeatherDark, 0.12f, 0.22f, 0.5f, 0.3f, 1.5f, 0.3f, 1.88f, 0.2f, 1.74f, 0.52f, 1.88f, 0.84f, 1.5f, 0.74f, 0.5f, 0.74f, 0.12f, 0.84f, 0.26f, 0.52f); Poly(Leather, 0.36f, 0.36f, 1.64f, 0.36f, 1.56f, 0.52f, 1.64f, 0.66f, 0.36f, 0.66f, 0.44f, 0.52f); }
            else if (k == Goods.Herb) { Bar(GreenDark, 0.5f, 0.88f, 0.5f, 0.34f, 0.07f); foreach (float d in new[] { -1f, 1f }) { Poly(Green, 0.5f, 0.76f, 0.5f + d * 0.2f, 0.5f, 0.5f + d * 0.38f, 0.5f, 0.5f + d * 0.28f, 0.7f); Poly(GreenDark, 0.5f, 0.54f, 0.5f + d * 0.14f, 0.32f, 0.5f + d * 0.3f, 0.26f, 0.5f + d * 0.24f, 0.46f); } Poly(Green, 0.5f, 0.42f, 0.4f, 0.26f, 0.5f, 0.1f, 0.6f, 0.26f); }
            else if (k == Goods.Bottle || k == Goods.Potion)
            {
                bool full = k == Goods.Potion;
                Bar(Glass, 0.5f, 0.16f, 0.5f, 0.42f, 0.2f); Dot(Glass, 0.5f, 0.62f, 0.27f); Bar(WoodDark, 0.5f, 0.1f, 0.5f, 0.22f, 0.24f);
                Dot(full ? RedDark : SteelDark, 0.5f, 0.63f, 0.22f); if (full) { Dot(Red, 0.47f, 0.66f, 0.17f); Dot(White, 0.56f, 0.52f, 0.045f); } else Dot(Glass, 0.54f, 0.58f, 0.15f);
            }
            else if (k == Goods.Crystal) { Poly(VioletDark, 0.5f, 0.1f, 0.8f, 0.38f, 0.5f, 0.92f, 0.2f, 0.38f); Poly(Violet, 0.5f, 0.1f, 0.62f, 0.4f, 0.5f, 0.92f, 0.2f, 0.38f); Poly(White, 0.5f, 0.1f, 0.62f, 0.4f, 0.38f, 0.4f); }
            else if (k == Goods.Bread) { Poly(GoldDark, 0.14f, 0.56f, 0.3f, 0.3f, 0.7f, 0.2f, 1.3f, 0.2f, 1.7f, 0.3f, 1.86f, 0.56f, 1.7f, 0.78f, 0.3f, 0.78f); Poly(Crust, 0.24f, 0.52f, 0.4f, 0.32f, 0.74f, 0.25f, 1.26f, 0.25f, 1.6f, 0.32f, 1.76f, 0.52f, 1.6f, 0.66f, 0.4f, 0.66f); for (int i = 0; i < 3; i++) Bar(CrustLight, 0.6f + i * 0.36f, 0.56f, 0.76f + i * 0.36f, 0.34f, 0.08f); }
            else if (k == Goods.Ingot) { Poly(SteelDark, 0.14f, 0.8f, 0.34f, 0.34f, 1.66f, 0.34f, 1.86f, 0.8f); Poly(Steel, 0.34f, 0.34f, 0.48f, 0.2f, 1.52f, 0.2f, 1.66f, 0.34f); Poly(Stone, 0.3f, 0.7f, 0.42f, 0.42f, 1.58f, 0.42f, 1.7f, 0.7f); }
            else if (k == Goods.Coin) { for (int i = 0; i < 3; i++) { Dot(GoldDark, 0.36f + i * 0.14f, 0.66f - i * 0.15f, 0.23f); Dot(Gold, 0.35f + i * 0.14f, 0.64f - i * 0.15f, 0.19f); } Bar(GoldDark, 0.63f, 0.26f, 0.63f, 0.42f, 0.05f); }
            else if (k == Goods.Dagger || k == Goods.Sword)
            {
                float g = h - 0.72f;
                Poly(SteelDark, 0.5f, 0.1f, 0.66f, 0.34f, 0.63f, g, 0.37f, g, 0.34f, 0.34f); Poly(Steel, 0.5f, 0.1f, 0.5f, g, 0.37f, g, 0.34f, 0.34f);
                Bar(LeatherDark, 0.5f, g, 0.5f, h - 0.16f, 0.15f); Bar(Gold, 0.2f, g + 0.02f, 0.8f, g + 0.02f, 0.13f); Dot(Gold, 0.5f, h - 0.16f, 0.11f);
            }
            else if (k == Goods.Axe) { Bar(WoodDark, 0.5f, 0.12f, 0.5f, 2.88f, 0.19f); Bar(Wood, 0.47f, 0.12f, 0.47f, 2.88f, 0.09f); Poly(SteelDark, 0.4f, 0.3f, 1.3f, 0.08f, 1.56f, 0.4f, 1.6f, 0.62f, 1.42f, 0.94f, 0.4f, 0.68f); Poly(Steel, 1.3f, 0.08f, 1.56f, 0.4f, 1.6f, 0.62f, 1.42f, 0.94f, 1.34f, 0.5f); }
            else if (k == Goods.Pickaxe) { Bar(WoodDark, 1.5f, 0.3f, 1.5f, 2.88f, 0.19f); Bar(Wood, 1.47f, 0.3f, 1.47f, 2.88f, 0.09f); Poly(SteelDark, 0.1f, 0.84f, 0.8f, 0.28f, 1.5f, 0.16f, 1.5f, 0.52f, 0.9f, 0.56f); Poly(SteelDark, 2.9f, 0.84f, 2.2f, 0.28f, 1.5f, 0.16f, 1.5f, 0.52f, 2.1f, 0.56f); Poly(Steel, 0.1f, 0.84f, 0.8f, 0.28f, 1.5f, 0.16f, 1.5f, 0.3f, 0.86f, 0.4f); Poly(Steel, 2.9f, 0.84f, 2.2f, 0.28f, 1.5f, 0.16f, 1.5f, 0.3f, 2.14f, 0.4f); }
            else if (k == Goods.Bow) { Bar(White, 0.4f, 0.3f, 0.4f, 2.7f, 0.035f); Arc(WoodDark, 0.4f, 1.5f, 1.14f, 1.24f, -90f, 90f, 0.2f); Arc(Wood, 0.4f, 1.5f, 1.1f, 1.2f, -88f, 88f, 0.09f); Bar(Leather, 1.53f, 1.3f, 1.53f, 1.7f, 0.24f); }
            else if (k == Goods.Shield) { Poly(SteelDark, 0.2f, 0.2f, 1f, 0.1f, 1.8f, 0.2f, 1.76f, 1.05f, 1f, 1.9f, 0.24f, 1.05f); Poly(Wood, 0.34f, 0.33f, 1f, 0.25f, 1.66f, 0.33f, 1.62f, 1f, 1f, 1.7f, 0.38f, 1f); Bar(WoodDark, 0.67f, 0.3f, 0.67f, 1.33f, 0.04f); Bar(WoodDark, 1.33f, 0.3f, 1.33f, 1.33f, 0.04f); Bar(Steel, 1f, 0.2f, 1f, 1.76f, 0.1f); Bar(Steel, 0.32f, 0.8f, 1.68f, 0.8f, 0.1f); Dot(Gold, 1f, 0.8f, 0.2f); }
            else if (k == Goods.Helmet) { Poly(SteelDark, 0.24f, 1.76f, 0.2f, 0.9f, 0.46f, 0.38f, 1f, 0.16f, 1.54f, 0.38f, 1.8f, 0.9f, 1.76f, 1.76f); Poly(Steel, 0.3f, 1f, 0.52f, 0.46f, 1f, 0.26f, 1f, 1f); Poly(C(0x1B1E2A), 0.42f, 1.02f, 1.58f, 1.02f, 1.52f, 1.26f, 0.48f, 1.26f); Bar(Gold, 1f, 0.14f, 1f, 1.76f, 0.11f); for (int i = 0; i < 3; i++) { Dot(C(0x1B1E2A), 0.62f, 1.4f + i * 0.13f, 0.035f); Dot(C(0x1B1E2A), 1.38f, 1.4f + i * 0.13f, 0.035f); } }
            else if (k == Goods.Cuirass)
            {
                Poly(LeatherDark, 0.12f, 0.2f, 0.84f, 0.14f, 0.9f, 1.3f, 0.2f, 1.2f); Poly(LeatherDark, 2.88f, 0.2f, 2.16f, 0.14f, 2.1f, 1.3f, 2.8f, 1.2f);
                Poly(SteelDark, 0.24f, 1.1f, 0.8f, 1.02f, 1.5f, 1.3f, 2.2f, 1.02f, 2.76f, 1.1f, 2.6f, 2.84f, 0.4f, 2.84f); Poly(Steel, 0.36f, 1.24f, 0.86f, 1.18f, 1.46f, 1.46f, 1.46f, 2.1f, 0.5f, 2.2f); Poly(Stone, 2.64f, 1.24f, 2.14f, 1.18f, 1.54f, 1.46f, 1.54f, 2.1f, 2.5f, 2.2f);
                Bar(Leather, 0.42f, 2.42f, 2.58f, 2.42f, 0.18f); Dot(Gold, 1.5f, 2.42f, 0.14f);
            }
            else if (k == Goods.Ring) { Arc(GoldDark, 0.5f, 0.6f, 0.26f, 0.26f, 0f, 360f, 0.12f); Arc(Gold, 0.49f, 0.59f, 0.26f, 0.26f, 0f, 360f, 0.06f); Poly(Violet, 0.5f, 0.1f, 0.66f, 0.24f, 0.5f, 0.42f, 0.34f, 0.24f); Poly(White, 0.5f, 0.1f, 0.56f, 0.24f, 0.44f, 0.24f); }
        }
    }
}

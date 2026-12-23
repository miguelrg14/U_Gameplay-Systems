// Miguel Rodríguez Gallego
// The head of my shader note 68 (Skin), copied here: a distance to shapes for the skin in centimetres, plus eyes, brows and lashes.
// Only the neck is kept of the bust, and each eye is its own mesh.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Gameplay.Parkour
{
    /// <summary> What sets one face apart from another </summary>
    public sealed class Person
    {
        public float Jaw, Chin, NoseW = 1, NoseL, Lips = 1, Brow = 0.5f, Cheek = 1, Tilt, Width = 1, Neck = 1;
        public Vector3 Iris; public float BrowThick = 1, LashLength = 1;

        public static Person Make(int k)
        {
            if (k == 0) return new Person { Jaw = 0.05f, Chin = 0.1f, NoseW = 0.78f, NoseL = -0.35f, Lips = 1.13f, Brow = 0.15f, Cheek = 1.05f, Tilt = 1f, Width = 0.975f, Neck = 0.86f, BrowThick = 0.82f, LashLength = 1.2f, Iris = new Vector3(0.07f, 0.2f, 0.36f) };
            if (k == 1) return new Person { Jaw = 0.85f, Chin = 0.75f, NoseW = 1.02f, NoseL = 0.25f, Lips = 0.86f, Brow = 0.95f, Cheek = 0.8f, Tilt = 0.25f, Width = 1.02f, Neck = 1.12f, BrowThick = 1.25f, LashLength = 0.75f, Iris = new Vector3(0.12f, 0.2f, 0.07f) };
            return new Person { Jaw = 0.4f, Chin = 0.35f, NoseW = 1.3f, NoseL = -0.1f, Lips = 1.35f, Brow = 0.45f, Cheek = 0.95f, Tilt = 0.6f, Width = 1f, Neck = 0.98f, BrowThick = 0.95f, LashLength = 0.9f, Iris = new Vector3(0.11f, 0.045f, 0.016f) };
        }
    }

    /// <summary> A head as a distance to its surface, in centimetres: origin in the middle of it, x sideways, y up, z forward </summary>
    public sealed partial class Sculpt
    {
        public readonly Person P;
        public Sculpt(Person p) { P = p; }

        public static readonly Vector3 Eye = new Vector3(3.15f, 0f, 6.15f);
        public const float EyeR = 1.25f, IrisR = 0.6f, PupilR = 0.22f;

        static float Join(float a, float b, float k) { float h = Mathf.Max(k - Mathf.Abs(a - b), 0f) / k; return Mathf.Min(a, b) - h * h * k * 0.25f; }
        static float Meet(float a, float b, float k) => -Join(-a, -b, k);
        static float Less(float a, float b, float k) => Meet(a, -b, k);
        static float Step(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
        static float G(float x) => Mathf.Exp(-x * x);
        static float Egg(Vector3 p, float cx, float cy, float cz, float rx, float ry, float rz)
        {
            float x = (p.x - cx) / rx, y = (p.y - cy) / ry, z = (p.z - cz) / rz;
            float k0 = Mathf.Sqrt(x * x + y * y + z * z);
            if (k0 < 1e-4f) return -Mathf.Min(rx, Mathf.Min(ry, rz));
            x /= rx; y /= ry; z /= rz;
            return k0 * (k0 - 1f) / Mathf.Sqrt(x * x + y * y + z * z);
        }
        static float Cone(Vector3 p, Vector3 a, Vector3 b, float ra, float rb)
        {
            Vector3 ab = b - a, ap = p - a;
            float t = Mathf.Clamp01(Vector3.Dot(ap, ab) / ab.sqrMagnitude);
            return (ap - ab * t).magnitude - (ra + (rb - ra) * t);
        }
        /// <summary> More points on a smooth curve through these </summary>
        static Vector4[] Smooth(Vector4[] a)
        {
            var r = new Vector4[(a.Length - 1) * 3 + 1];
            for (int i = 0; i < r.Length; i++)
            {
                int k = Math.Min(i / 3, a.Length - 2); float t = i / 3f - k, t2 = t * t, t3 = t2 * t;
                Vector4 p0 = a[Math.Max(0, k - 1)], p1 = a[k], p2 = a[k + 1], p3 = a[Math.Min(a.Length - 1, k + 2)];
                float C(float u, float v, float w, float q) => 0.5f * (2 * v + (w - u) * t + (2 * u - 5 * v + 4 * w - q) * t2 + (3 * v - u - 3 * w + q) * t3);
                r[i] = new Vector4(C(p0.x, p1.x, p2.x, p3.x), C(p0.y, p1.y, p2.y, p3.y), C(p0.z, p1.z, p2.z, p3.z), C(p0.w, p1.w, p2.w, p3.w));
            }
            return r;
        }
        static readonly Vector4[] Rim = Smooth(new[] {
            new Vector4(0.45f, -0.05f, 0.6f, 0.17f), new Vector4(1.05f, 0.75f, 0.62f, 0.23f), new Vector4(1.12f, 1.8f, 0.66f, 0.25f), new Vector4(0.45f, 2.75f, 0.74f, 0.27f),
            new Vector4(-0.65f, 2.75f, 0.92f, 0.28f), new Vector4(-1.5f, 1.85f, 1.08f, 0.29f), new Vector4(-1.72f, 0.45f, 1.1f, 0.28f), new Vector4(-1.45f, -1.0f, 0.92f, 0.25f), new Vector4(-0.8f, -2.0f, 0.68f, 0.24f) });
        static readonly Vector4[] Ridge = Smooth(new[] { new Vector4(0.05f, -1.45f, 0.62f, 0.22f), new Vector4(-0.7f, -0.8f, 0.82f, 0.28f), new Vector4(-0.85f, 0.25f, 0.9f, 0.27f), new Vector4(-0.7f, 1.2f, 0.82f, 0.23f), new Vector4(-0.75f, 2.0f, 0.75f, 0.16f) });
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        /// <summary> A line of limbs through points, each with its own radius </summary>
        static float Chain(Vector3 p, Vector4[] at, float k)
        {
            float d = 1e3f;
            for (int i = 0; i + 1 < at.Length; i++) d = Join(d, Cone(p, V(at[i].x, at[i].y, at[i].z), V(at[i + 1].x, at[i + 1].y, at[i + 1].z), at[i].w, at[i + 1].w), k);
            return d;
        }

        // ---- Eyes: the two edges of the opening, across from the middle of the ball; +x goes to the outer corner
        public const float InX = -1.42f, OutX = 1.5f;
        public float CornerY(float x) { float t = (x - InX) / (OutX - InX); return -0.16f + (0.06f + 0.16f * P.Tilt) * t; }
        public float LidUp(float x)
        {
            float t = Mathf.Clamp01((x - InX) / (OutX - InX));
            // highest a little towards the nose
            float s = Mathf.Pow(t, 0.86f); float a = Mathf.Pow(Mathf.Max(0, 4 * s * (1 - s)), 0.78f);
            return CornerY(x) + 0.49f * a;
        }
        public float LidLow(float x)
        {
            float t = Mathf.Clamp01((x - InX) / (OutX - InX));
            float s = Mathf.Pow(t, 1.15f); float a = Mathf.Pow(Mathf.Max(0, 4 * s * (1 - s)), 0.85f);
            return CornerY(x) - 0.43f * a;
        }
        /// <summary> Where the edge of a lid lies in depth </summary>
        public static float LidZ(float x, float y) => Eye.z + Mathf.Sqrt(Mathf.Max(0.3f, 1.43f * 1.43f - 0.62f * x * x - y * y));

        // ---- Mouth: the line between the lips
        public float MouthW => 2.45f * (0.96f + 0.04f * P.Lips);
        public float MouthLine(float x) { float t = Mathf.Clamp(x / MouthW, -1.05f, 1.05f); return -6.82f + 0.2f * t * t * t * t - 0.07f * G((x - 0.0f) / 0.55f); }
        public float UpperH(float x)
        {
            float t = Mathf.Clamp01(Mathf.Abs(x) / MouthW), ax = Mathf.Abs(x);
            return P.Lips * (0.66f * Mathf.Pow(1 - t * t, 0.85f) + 0.2f * G((ax - 0.55f) / 0.42f) - 0.07f * G(x / 0.28f));
        }
        public float LowerH(float x) { float t = Mathf.Clamp01(Mathf.Abs(x) / MouthW); return P.Lips * 0.9f * Mathf.Pow(Mathf.Max(0, 1 - t * t), 0.72f); }
        /// <summary> 1 on the lips, 0 outside, with a crisp edge </summary>
        public float LipMask(Vector3 p)
        {
            float ax = Mathf.Abs(p.x); if (p.z < 6.5f || ax > MouthW) return 0;
            float v = p.y - MouthLine(p.x), up = UpperH(p.x), low = LowerH(p.x);
            return Mathf.Clamp01(Mathf.Min(up - v, v + low) / 0.3f + 0.4f) * Step(MouthW, MouthW - 0.35f, ax);
        }

        /// <summary> Without ears, to tell which points are on them </summary>
        public bool NoEars;

        public float Head(Vector3 at)
        {
            float x = Mathf.Abs(at.x);
            // smooth across the middle, for the things in pairs that reach it
            float sx = Mathf.Sqrt(at.x * at.x + 0.6f) / P.Width;
            var p = V(at.x / P.Width, at.y, at.z); var m = V(sx, at.y, at.z); var a = V(x / P.Width, at.y, at.z);
            float y = at.y, z = at.z, j = P.Jaw;

            // Skull, forehead and face
            float d = Egg(p, 0, 3.55f, -1.2f, 7.45f, 8.25f, 8.7f);
            d = Join(d, Egg(p, 0, 3.7f, 2.0f, 6.3f, 6.1f, 6.55f), 2f);
            d = Join(d, Egg(p, 0, -2.5f, 2.0f, 5.75f, 6.5f, 6.1f), 2.2f);
            // Lower face: the front of the jaws, down to the chin
            d = Join(d, Egg(p, 0, -5.9f, 3.6f, 3.6f + 1.1f * j, 4.2f, 4.6f), 1.8f);
            // Cheekbones and full cheeks
            d = Join(d, Egg(m, 4.35f, -1.9f, 4.0f, 2.1f, 1.6f, 2.6f), 1.8f);
            float ch = P.Cheek;
            d = Join(d, Egg(m, 3.0f + 0.15f * ch, -4.2f, 4.7f, 2.2f, 2.5f, 2.35f + 0.25f * ch), 2.0f);
            // Jaw: from under the ear to the chin
            var gonion = V(4.15f + 0.4f * j, -5.9f - 0.7f * j, -0.1f);
            var front = V(0.85f + 0.95f * j, -9.25f - 0.5f * P.Chin, 6.45f);
            d = Join(d, Cone(m, gonion, front, 1.05f + 0.4f * j, 1.1f + 0.3f * j), 2.3f - 0.9f * j);
            d = Join(d, Cone(m, gonion, V(5.7f, -1.5f, -0.6f), 1.2f + 0.25f * j, 0.9f), 2.2f);
            d = Join(d, Egg(m, 3.9f + 0.45f * j, -4.3f, 1.6f, 1.9f, 3.0f, 2.8f), 2.2f);
            d = Join(d, Cone(m, V(3.4f, -5.6f, 2.6f), V(0.9f, -8.6f, 5.6f), 1.8f, 1.6f), 2.0f);
            d = Join(d, Egg(p, 0, -9.25f - 0.45f * P.Chin, 6.85f + 0.25f * P.Chin, 1.55f + 0.85f * j, 1.4f, 1.7f), 1.3f);
            d = Join(d, Cone(p, V(0, -9.5f, 6.3f), V(0, -8.0f, 1.0f), 1.3f, 2.2f), 2f);
            d = Join(d, Egg(m, 3.0f, -3.6f, 4.3f, 2.3f, 2.6f, 2.45f - 0.25f * j), 2.2f);
            // Temples slightly hollow
            d += 0.28f * G((x - 6.3f) / 1.5f) * G((y - 2.6f) / 2.2f) * G((z - 4.0f) / 2.2f);

            // Brow ridge
            float b = P.Brow;
            d = Join(d, Chain(m, new[] { new Vector4(0.7f, 1.45f, 7.9f + 0.25f * b, 0.45f + 0.3f * b), new Vector4(3.0f, 1.8f, 7.6f + 0.25f * b, 0.42f + 0.35f * b), new Vector4(4.9f, 1.35f, 6.5f + 0.15f * b, 0.35f + 0.25f * b) }, 0.5f), 1.5f);
            d = Join(d, Egg(p, 0, 1.6f, 7.7f, 1.5f, 1.1f, 0.9f + 0.2f * b), 1.4f);

            // Sockets, then the ball of the lids, then the opening between them
            var e = V(x - Eye.x, y - Eye.y, z - Eye.z);
            d = Less(d, Egg(V(x, y, z), 3.0f, 0.0f, 8.85f, 2.15f, 1.3f, 1.75f), 1.6f);
            d = Less(d, Egg(V(x, y, z), 1.75f, 0.3f, 8.95f, 0.8f, 1.05f, 1.15f), 0.9f);
            float lids = Egg(e, 0, 0, -0.05f, 1.72f, 1.47f, 1.5f);
            d = Join(d, lids, 0.55f);

            float lidNear = e.z > 0 && Mathf.Abs(e.x) < 2.6f && Mathf.Abs(e.y) < 2.2f ? 1 : 0;
            if (lidNear > 0)
            {
                float up = LidUp(e.x), low = LidLow(e.x);
                // the fold of the upper lid, and the skin that hangs over it
                float across = Step(-1.9f, -0.9f, e.x) * Step(2.1f, 1.0f, e.x);
                float crease = up + 0.36f + 0.05f * e.x;
                d += 0.11f * G((e.y - crease) / 0.17f) * across * Step(0.3f, 1.0f, e.z);
                d -= 0.1f * G((e.y - crease - 0.36f) / 0.27f) * across * Step(0.3f, 1.0f, e.z);
                // a little roll along each edge, and the hollow under the lower lid
                float inside = Step(InX - 0.2f, InX + 0.35f, e.x) * Step(OutX + 0.2f, OutX - 0.35f, e.x) * Step(0.3f, 1.0f, e.z);
                d -= 0.07f * G((e.y - up - 0.11f) / 0.11f) * inside;
                d -= 0.08f * G((e.y - low + 0.12f) / 0.13f) * inside;
                d += 0.06f * G((e.y - low + 0.55f) / 0.18f) * inside;
                // the opening itself, down to a floor behind the ball
                float cut = Mathf.Max(Mathf.Max(e.y - up, low - e.y), Mathf.Max(InX - e.x, e.x - OutX));
                d = Less(d, Mathf.Max(cut, 0.42f - e.z), 0.09f);
                // the little pink corner by the nose
                d = Join(d, Egg(e, InX + 0.16f, CornerY(InX) + 0.01f, 0.72f, 0.17f, 0.11f, 0.13f), 0.05f);
            }
            // Under the eye a soft step down to the cheek
            d += 0.05f * G((y + 1.95f - 0.12f * (x - 3)) / 0.3f) * G((x - 2.7f) / 1.1f) * Step(4f, 6f, z);

            // Nose
            float nl = P.NoseL, nw = P.NoseW;
            var tip = V(0, -3.5f - 0.35f * nl, 9.75f + 0.3f * nl + 0.1f * j);
            float nose = Cone(at, V(0, 0.35f, 7.55f), V(0, -1.7f, 8.95f + 0.1f * nl), 0.5f, 0.56f * (0.6f + 0.4f * nw));
            nose = Join(nose, Cone(at, V(0, -1.7f, 8.95f + 0.1f * nl), tip + V(0, 0.15f, -0.1f), 0.56f * (0.6f + 0.4f * nw), 0.6f), 0.6f);
            nose = Join(nose, Egg(at, 0, tip.y, tip.z, 0.92f * (0.55f + 0.45f * nw), 0.86f, 0.9f), 0.55f);
            var ax = V(x, y, z);
            nose = Join(nose, Egg(ax, 0.98f * nw, tip.y - 0.3f, 8.95f, 0.68f * (0.5f + 0.5f * nw), 0.68f, 0.92f), 0.45f);
            nose = Join(nose, Cone(ax, V(0.9f * nw, tip.y - 0.25f, 8.7f), V(0.35f, -2.2f, 8.2f), 0.4f, 0.45f), 0.7f);
            // the septum, lower than the wings
            nose = Join(nose, Cone(at, V(0, tip.y - 0.4f, tip.z - 0.15f), V(0, tip.y - 0.85f, 8.8f), 0.34f, 0.32f), 0.35f);
            d = Join(d, nose, 0.85f);
            // nostrils open downwards
            float hole = Egg(V(x - 0.68f * nw, y - (tip.y - 1.02f), z - 9.5f - 0.15f * nl - 0.16f * (x - 0.68f * nw)), 0, 0, 0, 0.3f * nw, 0.48f, 0.6f);
            d = Less(d, hole, 0.22f);
            // the groove that goes around each wing
            float wing = Mathf.Sqrt((x - 0.98f * nw) * (x - 0.98f * nw) + (y - tip.y + 0.28f) * (y - tip.y + 0.28f));
            d += (0.03f + 0.03f * j) * G((wing - 0.88f) / 0.3f) * Step(0.75f * nw, 1.25f * nw, x) * Step(-5.1f, -4.3f, y) * Step(7.5f, 8.5f, z);

            // Mouth: the lips rise out of the mound
            float front5 = Step(5.5f, 7.0f, z);
            if (front5 > 0 && y < -4f && y > -10.5f)
            {
                float w = MouthW, t = x / w, v = y - MouthLine(at.x);
                // the roundness of the teeth behind
                float fade = Mathf.Pow(Mathf.Max(0, 1 - t * t * 0.82f), 0.8f) * Step(w + 0.55f, w - 0.3f, x);
                float up = UpperH(at.x), low = LowerH(at.x), pl = 0.45f + 0.55f * P.Lips;
                // the lips die away before the corners, so that no thin ridge is left there
                float ends = Step(w + 0.05f, w - 0.75f, x);
                float upper = 0.36f * pl * fade * ends * Mathf.Exp(-Mathf.Pow((v - up * 0.36f) / (up * 0.62f + 0.13f), 2));
                float lower = 0.46f * pl * fade * ends * Mathf.Exp(-Mathf.Pow((v + low * 0.52f) / (low * 0.5f + 0.13f), 2));
                float tubercle = 0.1f * G(at.x / 0.42f) * G((v - 0.14f) / 0.24f);
                // the white roll along the upper edge
                float roll = 0.05f * G((v - up - 0.05f) / 0.1f) * Step(w, w * 0.6f, x);
                float line = (0.24f * G(v / 0.13f) + 0.08f * G(v / 0.3f)) * Step(w + 0.25f, w - 0.6f, x);
                d -= (upper + lower + tubercle + roll - line) * front5;
                // corners, and the little pad beside each
                d += 0.025f * G((x - w - 0.05f) / 0.3f) * G((y - MouthLine(w)) / 0.3f) * front5;
                d -= 0.035f * G((x - w - 0.65f) / 0.5f) * G((y - MouthLine(w) - 0.1f) / 0.55f) * front5;
                // under the lower lip
                d += 0.16f * G((y + 8.5f + 0.04f * at.x * at.x) / 0.42f) * G(at.x / 1.7f) * front5;
                // philtrum
                float ph = Step(up * 0.8f, up * 0.8f + 0.45f, v) * Step(-4.55f, -5.0f, y);
                d += (0.06f * G(at.x / 0.27f) - 0.045f * G((x - 0.47f) / 0.2f)) * ph * front5;
                // from the wing towards the corner, hardly there
                float fx = 1.85f + (-y - 4.4f) * 0.55f;
                d += (0.012f + 0.06f * j * j) * G((x - fx) / 0.35f) * Step(-7.2f, -5.8f, y) * Step(-3.8f, -4.8f, y) * front5;
            }

            // Neck only: the clothes cover the rest, and the cut end hides inside the scarf
            float nk = P.Neck;
            float neck = Cone(V(at.x / nk, y, z), V(0, -4.5f, -1.0f), V(0, -17f, -1.9f), 4.85f, 4.6f) * Mathf.Min(1, nk);
            d = Join(d, neck, 1.5f);
            d = Join(d, Cone(m, V(4.6f * nk, -3.4f, -1.9f), V(1.15f * nk, -16.6f, 2.6f * nk - 0.1f), 1.2f * nk, 0.75f * nk), 1.3f);
            d = Join(d, Cone(at, V(0, -11.6f, 2.6f * nk), V(0, -15.6f, 2.6f * nk - 0.4f), 0.5f, 0.42f), 1.4f);

            // Ears
            if (!NoEars && x > 4.5f && y > -6.5f && y < 3.5f && z < 3.5f && z > -5.5f) d = Ear(ax, d);

            // Open below, level
            d = Meet(d, -16f - y, 0.3f);
            return d;
        }

        float Ear(Vector3 q, float head)
        {
            // own frame: f forward, h up, o out from the head
            const float turn = 0.36f, lean = 0.21f;
            var r = q - V(6.45f * P.Width, -1.45f, -0.55f);
            float ct = Mathf.Cos(turn), st = Mathf.Sin(turn);
            float f = r.z * ct - r.x * st, o = r.x * ct + r.z * st;
            float cl = Mathf.Cos(lean), sl = Mathf.Sin(lean);
            float h = r.y * cl - f * sl; f = f * cl + r.y * sl;
            var e = V(f, h, o);
            // the sheet: an outline wider at the top, pushed out in the middle of the back
            float wide = 1.55f + 0.28f * Mathf.Clamp(h / 2.6f, -1, 1);
            float u = Mathf.Sqrt((f + 0.15f) * (f + 0.15f) / (wide * wide) + (h - 0.05f) * (h - 0.05f) / (2.95f * 2.95f));
            float outline = (u - 1) * wide;
            float sheet = o - (0.45f - 0.18f * (f + 0.15f));
            float plate = Meet(outline, Mathf.Abs(sheet) - 0.2f, 0.2f);
            // the rim, rolled, from in front of the bowl over the top and down the back
            float rim = Chain(e, Rim, 0.001f);
            // the inner ridge, forked at the top
            float anti = Chain(e, Ridge, 0.001f);
            anti = Join(anti, Chain(e, new[] { new Vector4(-0.7f, 1.0f, 0.82f, 0.2f), new Vector4(0.0f, 1.65f, 0.65f, 0.18f), new Vector4(0.55f, 1.9f, 0.55f, 0.13f) }, 0.15f), 0.15f);
            float ear = Join(plate, rim, 0.22f);
            ear = Join(ear, anti, 0.3f);
            // lobe
            ear = Join(ear, Egg(e, -0.05f, -2.5f, 0.45f, 0.85f, 0.75f, 0.34f), 0.55f);
            // bowl
            ear = Less(ear, Egg(e, 0.1f, -0.35f, 1.05f, 0.8f, 0.98f, 0.82f), 0.3f);
            // the flap in front of it, and the one below
            ear = Join(ear, Egg(e, 0.98f, -0.55f, 0.55f, 0.48f, 0.62f, 0.3f), 0.35f);
            ear = Join(ear, Egg(e, 0.25f, -1.55f, 0.66f, 0.38f, 0.3f, 0.28f), 0.25f);
            // the root that holds it to the head
            ear = Join(ear, Cone(e, V(0.55f, -0.2f, -0.7f), V(0.1f, -0.6f, 0.2f), 1.1f, 0.6f), 0.5f);
            float all = Join(head, ear, 0.4f);
            // the way in, under the flap
            return Less(all, Egg(e, 0.55f, -0.55f, 0.35f, 0.3f, 0.34f, 0.3f), 0.25f);
        }

        public Vector3 Normal(Vector3 p, float h = 0.04f)
        {
            float a = Head(p + V(h, -h, -h)), b = Head(p + V(-h, -h, h)), c = Head(p + V(-h, h, -h)), d = Head(p + V(h, h, h));
            return V(a - b - c + d, c - a - b + d, b - a - c + d).normalized;
        }

        // ---- How open a place is: several ways out and several distances
        public float Open(Vector3 p, Vector3 n)
        {
            float sum = 0, weight = 0;
            var t = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized; var s = Vector3.Cross(n, t);
            float[] far = { 0.35f, 0.9f, 2.2f, 4.5f }; float[] much = { 0.35f, 0.3f, 0.22f, 0.13f };
            for (int k = 0; k < 4; k++)
                for (int w = 0; w < 5; w++)
                {
                    var dir = w == 0 ? n : (n + (w < 3 ? t : s) * (w % 2 == 1 ? 0.8f : -0.8f)).normalized;
                    sum += much[k] * Mathf.Clamp01(Head(p + dir * far[k]) / (far[k] * (w == 0 ? 0.9f : 0.62f))); weight += much[k];
                }
            return Mathf.Clamp01(sum / weight);
        }

        /// <summary> How much of the colour of flesh: lips, ears, nose, a little on the cheeks </summary>
        public float Flush(Vector3 p)
        {
            float x = Mathf.Abs(p.x);
            float lips = LipMask(p);
            float ear = Step(6.5f * P.Width, 7.4f * P.Width, x) * Step(2.5f, 1.5f, p.z) * Step(-5.5f, -4.5f, p.y) * Step(2.5f, 1.5f, p.y) * 0.42f;
            float nose = 0.24f * G((p.y + 3.8f) / 1.0f) * G(p.x / 1.5f) * Step(8.5f, 9.6f, p.z);
            float cheek = 0.2f * G((x - 3.9f) / 1.5f) * G((p.y + 3.0f) / 1.3f) * Step(3f, 5f, p.z);
            var e = V(x - Eye.x, p.y - Eye.y, p.z - Eye.z);
            float margin = 0, duct = 0;
            if (e.z > 0.3f && Mathf.Abs(e.x) < 1.8f && Mathf.Abs(e.y) < 1.4f)
            {
                margin = 0.25f * Mathf.Max(G((e.y - LidLow(e.x)) / 0.09f), 0.6f * G((e.y - LidUp(e.x)) / 0.08f));
                duct = 0.8f * G((e.x - InX - 0.15f) / 0.28f) * G((e.y - CornerY(InX) - 0.02f) / 0.2f);
            }
            float chin = 0.08f * G((p.y + 9.6f) / 1.2f) * G(p.x / 1.8f) * Step(6f, 8f, p.z);
            return Mathf.Clamp01(Mathf.Max(lips, Mathf.Max(ear + nose + cheek + chin, Mathf.Max(margin, duct))));
        }
        /// <summary> Skin that is a little darker or lighter: inside the nose, between the lips, the edge of the lids </summary>
        public float Shade(Vector3 p)
        {
            float x = Mathf.Abs(p.x), s = 1;
            if (p.z > 6.5f && x < MouthW + 0.1f) s *= 1 - 0.6f * G((p.y - MouthLine(p.x)) / 0.15f) * Step(MouthW + 0.1f, MouthW - 0.4f, x);
            s *= 1 - 0.7f * G((x - 0.68f * P.NoseW) / 0.28f) * G((p.z - 9.55f) / 0.5f) * G((p.y - (-4.45f - 0.35f * P.NoseL)) / 0.35f);
            var e = V(x - Eye.x, p.y - Eye.y, p.z - Eye.z);
            if (e.z > 0.3f && Mathf.Abs(e.x) < 1.6f) s *= 1 - 0.45f * G((e.y - LidUp(e.x) - 0.03f) / 0.09f) - 0.07f * G((e.y - LidUp(e.x) - 0.38f - 0.05f * e.x) / 0.1f);
            return s;
        }
    }

    public sealed class Soup
    {
        public readonly List<Vector3> Points = new List<Vector3>(), Normals = new List<Vector3>(), Colours = new List<Vector3>();
        public readonly List<int> Triangles = new List<int>();
    }

    public sealed partial class Sculpt
    {
        static float Rand(int a, int b) { float v = Mathf.Sin(a * 127.1f + b * 311.7f) * 43758.5453f; return v - Mathf.Floor(v); }
        static float Wave(float x, int n, int seed) { float t = x * n; int i = Mathf.FloorToInt(t); float f = t - i; f = f * f * (3 - 2 * f); return Mathf.Lerp(Rand(((i % n) + n) % n, seed), Rand((((i + 1) % n) + n) % n, seed), f); }

        /// <summary> Radius of the eye at an angle from where it looks: the cornea stands out </summary>
        public static float EyeRadiusAt(float theta) { float t = Mathf.Clamp01(1 - (theta / 0.56f) * (theta / 0.56f)); return EyeR * (1 + 0.062f * t); }

        /// <summary> Wider than tall away from the iris, so that it fills the corners </summary>
        public static float EyeStretch(float theta) => 1 + 0.22f * Step(0.55f, 1.05f, theta);

        /// <summary> Colour of the eye at an angle from where it looks and around it, linear </summary>
        public Vector3 EyeColour(float theta, float around)
        {
            float r = Mathf.Sin(Mathf.Min(theta, 1.5707f)) * EyeR, a = around / (2 * Mathf.PI);
            var iris = P.Iris;
            float u = (r - PupilR) / (IrisR - PupilR);
            float fibres = 0.55f + 0.9f * Wave(a + 0.012f * Wave(r * 3, 9, 7), 46, 1) * (0.5f + Wave(a, 17, 2));
            var c = iris * fibres * (1.25f - 0.35f * u);
            // a paler, warmer ring around the pupil
            c = Vector3.Lerp(c, new Vector3(iris.x * 2.4f + 0.07f, iris.y * 1.6f + 0.04f, iris.z * 0.8f), 0.6f * G((u - 0.16f) / 0.2f) * (0.6f + 0.8f * Wave(a, 23, 3)));
            c = Vector3.Lerp(c, iris * 0.14f, Step(0.7f, 1.0f, u));
            c = Vector3.Lerp(new Vector3(0.004f, 0.004f, 0.005f), c, Step(-0.06f, 0.08f, u + 0.04f * Wave(a, 31, 4)));
            // white: warmer and darker towards the corners
            var white = Vector3.Lerp(new Vector3(0.86f, 0.79f, 0.74f), new Vector3(0.62f, 0.38f, 0.34f), Step(0.75f, 1.45f, theta));
            white *= 0.95f + 0.07f * Wave(a, 19, 5);
            return Vector3.Lerp(c, white, Step(IrisR - 0.035f, IrisR + 0.05f, r));
        }

        /// <summary> One eye about its own middle, looking along z, so that it can turn </summary>
        public Soup Eye1(int side)
        {
            var s = new Soup(); const int around = 40;
            var rings = new List<float> { 0 };
            foreach (var r in new[] { 0.12f, 0.215f, 0.25f, 0.31f, 0.39f, 0.47f, 0.55f, 0.595f, 0.625f, 0.72f }) rings.Add(Mathf.Asin(r / EyeR));
            foreach (var t in new[] { 0.68f, 0.84f, 1.02f, 1.3f, 1.7f, 2.4f, Mathf.PI }) rings.Add(t);
            for (int k = 0; k < rings.Count; k++)
                for (int j = 0; j <= around; j++)
                {
                    float t = rings[k], a = j * 2 * Mathf.PI / around;
                    var dir = V(Mathf.Sin(t) * Mathf.Cos(a), Mathf.Sin(t) * Mathf.Sin(a), Mathf.Cos(t));
                    var off = dir * EyeRadiusAt(t); off.x *= Mathf.Lerp(1, EyeStretch(t), 0.6f);
                    float bend = t * (1 + 0.22f * Step(0.62f, 0.3f, t));
                    var n = V(Mathf.Sin(bend) * Mathf.Cos(a), Mathf.Sin(bend) * Mathf.Sin(a), Mathf.Cos(bend));
                    var c = EyeColour(t, side > 0 ? a : a + 0.9f);
                    // The upper lid shades the top of the ball
                    c *= 1 - 0.45f * Step(0.05f, 0.75f, dir.y) - 0.12f * Step(0.7f, 1.3f, t);
                    s.Points.Add(off); s.Normals.Add(n); s.Colours.Add(c);
                    if (k == 0 || j == 0) continue;
                    int q = s.Points.Count - 1, up = q - (around + 1);
                    s.Triangles.AddRange(new[] { q, up, up - 1, q, up - 1, q - 1 });
                }
            return s;
        }

        Vector3 Onto(Vector3 p, float lift, out Vector3 n)
        {
            for (int k = 0; k < 5; k++) { n = Normal(p); p -= n * (Head(p) - lift); }
            n = Normal(p); return p;
        }

        static void Strand(Soup s, Vector3[] at, Vector3[] n, float width, int mirror, float tone = 1)
        {
            int first = s.Points.Count, count = at.Length;
            for (int i = 0; i < count; i++)
            {
                var along = (at[Mathf.Min(count - 1, i + 1)] - at[Mathf.Max(0, i - 1)]).normalized;
                var side = Vector3.Cross(n[i], along).normalized;
                float w = width * 0.5f * (1 - 0.8f * i / (count - 1f));
                foreach (var e in new[] { -1f, 1f }) { var p = at[i] + side * (w * e); s.Points.Add(V(p.x * mirror, p.y, p.z)); s.Normals.Add(V(n[i].x * mirror, n[i].y, n[i].z)); s.Colours.Add(Vector3.one * tone); }
                if (i == 0) continue;
                int a = first + 2 * i - 2;
                // both faces, so that a hair is seen from anywhere
                s.Triangles.AddRange(new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3, a, a + 2, a + 1, a + 2, a + 3, a + 1 });
            }
        }

        // The arch of a brow: from the nose outwards
        Vector3 BrowAt(float t, out float half)
        {
            float lift = 0.25f * (1 - P.Brow);
            var pts = new[] { new Vector2(1.15f, 1.42f + lift * 0.4f), new Vector2(2.7f, 1.82f + lift), new Vector2(4.2f, 2.12f + lift * 1.4f), new Vector2(5.2f, 1.52f + lift) };
            float u = 1 - t; var p = pts[0] * (u * u * u) + pts[1] * (3 * u * u * t) + pts[2] * (3 * u * t * t) + pts[3] * (t * t * t);
            half = P.BrowThick * (t < 0.55f ? Mathf.Lerp(0.36f, 0.31f, t / 0.55f) : Mathf.Lerp(0.31f, 0.07f, (t - 0.55f) / 0.45f));
            return V(p.x, p.y, 9.6f);
        }
        Vector3 Surface(float x, float y)
        {
            float z = 12f;
            for (int k = 0; k < 120; k++) { float d = Head(V(x, y, z)); if (d < 0.005f) break; z -= Mathf.Max(0.004f, d * 0.6f); }
            return V(x, y, z);
        }

        public Soup Brows()
        {
            var s = new Soup(); int count = (int)(300 * (0.7f + 0.3f * P.BrowThick));
            for (int side = -1; side <= 1; side += 2)
            {
                for (int k = 0; k < count; k++)
                {
                    float t = Mathf.Pow(Rand(k, 11), 0.9f), off = Rand(k, 12) + Rand(k, 13) - 1;
                    var c = BrowAt(t, out float half);
                    var root = Surface(c.x * P.Width, c.y + off * half);
                    // up at the start, then out, then down at the tail; hairs from above and below cross towards the middle
                    float angle = Mathf.Lerp(1.35f, 0.45f, Step(0, 0.3f, t)); angle = Mathf.Lerp(angle, -0.55f, Step(0.45f, 0.95f, t));
                    angle += -off * 0.55f * Step(0.12f, 0.35f, t) + (Rand(k, 14) - 0.5f) * 0.3f;
                    var dir = V(Mathf.Cos(angle), Mathf.Sin(angle), 0);
                    float len = Mathf.Lerp(0.55f, 0.8f, Rand(k, 15)) * (t > 0.85f ? 0.7f : 1) * (t < 0.1f ? 0.8f : 1);
                    var at = new Vector3[5]; var n = new Vector3[5];
                    var p = Onto(root, 0.01f, out n[0]); at[0] = p;
                    for (int i = 1; i < 5; i++)
                    {
                        var d = dir - n[i - 1] * Vector3.Dot(dir, n[i - 1]);
                        at[i] = Onto(at[i - 1] + d.normalized * (len / 4), 0.01f + 0.075f * i / 4f, out n[i]);
                    }
                    Strand(s, at, n, 0.062f * (0.8f + 0.4f * Rand(k, 16)), side);
                }
                // Lashes: from the edge of each lid, out and then curled
                for (int lid = 0; lid < 2; lid++)
                {
                    int many = lid == 0 ? 90 : 18;
                    for (int k = 0; k < many; k++)
                    {
                        float t = (k + Rand(k, 21 + lid)) / many, x = Mathf.Lerp(InX + 0.45f, OutX - 0.04f, t);
                        float y = lid == 0 ? LidUp(x) + 0.045f : LidLow(x) - 0.04f;
                        var root = Surface((Eye.x + x) * P.Width, Eye.y + y);
                        if (root.z < Eye.z + 0.4f) root.z = LidZ(x, y);
                        float len = P.LashLength * (lid == 0 ? 0.72f : 0.25f) * (0.55f + 0.55f * Mathf.Sin(Mathf.PI * (0.1f + 0.75f * t))) * (0.8f + 0.4f * Rand(k, 23 + lid));
                        var dir = V(0.5f * (t - 0.4f) + 0.12f * (Rand(k, 24) - 0.5f), lid == 0 ? -0.18f : -0.5f, 1f).normalized;
                        var curl = V(0, lid == 0 ? 1f : -0.45f, 0.1f);
                        var at = new Vector3[6]; var n = new Vector3[6]; var p = root - V(0, 0, 0.05f);
                        for (int i = 0; i < 6; i++)
                        {
                            at[i] = p; float f = i / 5f;
                            var d = (dir + curl * (f * f * 1.25f)).normalized; p += d * (len / 5);
                            // lit as the lid is, facing forward
                            n[i] = V(0.15f * t, lid == 0 ? 0.25f : 0.5f, 1).normalized;
                        }
                        Strand(s, at, n, (lid == 0 ? 0.075f : 0.026f), side, lid == 0 ? 0.22f : 0.3f);
                    }
                }
            }
            return s;
        }
    }
}

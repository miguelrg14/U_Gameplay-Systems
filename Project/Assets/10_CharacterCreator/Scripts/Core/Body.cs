// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Gameplay.Characters
{
    public enum Bone { Hips, Spine, Chest, Neck, Head, ArmR, ForearmR, HandR, ArmL, ForearmL, HandL, ThighR, ShinR, FootR, ThighL, ShinL, FootL }

    /// <summary> One thing with a colour: skin, hair or a piece of clothing. Clothes are the body, a little further out and cut to size, so they fit anyone </summary>
    public sealed class Layer
    {
        public string Name;
        public Func<Vector3, float> Field;
        public Func<Vector3, Color> Colour;
        public Bounds Box;
        public float Cell = 0.011f;
        public float Shine;
        /// <summary> Follows this bone alone, instead of bending with those near </summary>
        public Bone? Only;
    }

    /// <summary>
    ///     Someone, worked out from their genes: where the bones are, and the distance to every layer. It stands with its feet at zero, looks
    ///     along +z, and its arms hang half open. Left and right are the same: the distance only looks at |x|
    /// </summary>
    public sealed class Body
    {
        public readonly Genes Genes;
        public readonly float Height, HeadHeight;
        public readonly Vector3 Hip, Knee, Ankle, Toe, Shoulder, Elbow, Wrist, Fingers, NeckBase, HeadBase, HeadMiddle, Waist, Eye;
        public readonly float EyeRadius, U; // U: size of the head against that of the average
        public readonly List<Layer> Layers = new List<Layer>();
        readonly Field torso = new Field(), arms = new Field(), legs = new Field(), feet = new Field(), head = new Field(), lips = new Field(), hands = new Field();
        readonly float open, tilt;
        readonly Vector3 armWay;

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        public Body(Genes g)
        {
            Genes = g;
            float fat = g.Off(Gene.Weight), fatter = Mathf.Max(0f, fat), mus = g.Off(Gene.Muscle), wide = g.Off(Gene.Shoulders), hips = g.Off(Gene.Hips);
            Height = 1.74f + 0.24f * g.Off(Gene.Height);
            float s = Height / 1.74f;
            U = (1.1f + 0.1f * g.Off(Gene.Head)) * Mathf.Lerp(1f, s, 0.35f);
            HeadHeight = 0.246f * U;
            float hipY = Height * (0.5f + 0.03f * g.Off(Gene.Legs)), neckY = Height - HeadHeight - 0.035f * s, shY = neckY - 0.04f * s;
            float shX = (0.168f + 0.03f * wide + 0.008f * mus) * s;
            Hip = V((0.088f + 0.012f * hips + 0.008f * fat) * s, hipY, 0f);
            Knee = V(Hip.x + 0.008f, hipY * 0.53f, 0.012f);
            Ankle = V(Hip.x + 0.012f, 0.085f * s, -0.018f);
            Toe = V(Ankle.x + 0.018f, 0.03f, 0.12f * s);
            Waist = V(0f, hipY + 0.15f * s, 0.005f);
            NeckBase = V(0f, neckY, -0.012f);
            HeadMiddle = V(0f, Height - 0.123f * U, 0.012f);
            HeadBase = HeadMiddle + V(0f, -0.075f, -0.02f) * U;
            Shoulder = V(shX, shY, -0.008f);
            const float Spread = 40f * Mathf.Deg2Rad;
            armWay = V(Mathf.Sin(Spread), -Mathf.Cos(Spread), 0f);
            Elbow = Shoulder + armWay * 0.275f * s;
            Wrist = Elbow + (armWay + V(0f, 0f, 0.1f)).normalized * 0.245f * s;
            Fingers = Wrist + (armWay + V(0f, 0f, 0.05f)).normalized * 0.17f * s;

            // Trunk
            float chestY = shY - 0.125f * s;
            torso.Egg(V(0f, chestY, -0.004f), V((0.15f + 0.024f * wide + 0.012f * mus + 0.022f * fat) * s, 0.175f * s, (0.1f + 0.012f * mus + 0.022f * fat) * s), 0.05f);
            torso.Egg(V(0f, hipY + 0.15f * s, 0.004f + 0.03f * fatter), V((0.118f + 0.034f * fat + 0.03f * fatter) * s, 0.16f * s, (0.086f + 0.026f * fat + 0.05f * fatter) * s), 0.09f);
            torso.Egg(V(0f, hipY + 0.035f * s, -0.008f), V((0.146f + 0.024f * hips + 0.026f * fat) * s, 0.115f * s, (0.1f + 0.02f * fat) * s), 0.08f);
            torso.Egg(V(0.07f * s, shY - 0.1f * s, 0.066f * s), V(0.085f * s, 0.066f * s, (0.04f + 0.012f * mus + 0.01f * fatter) * s), 0.05f);
            torso.Egg(V(0.068f * s, hipY - 0.015f, -0.062f * s), V(0.082f * s, 0.09f * s, (0.07f + 0.01f * hips + 0.012f * fat) * s), 0.05f);
            float neck = (0.052f + 0.01f * mus + 0.007f * fat) * Mathf.Lerp(1f, U, 0.5f);
            torso.Limb(NeckBase + V(0f, 0.01f, 0f), V(shX * 0.8f, shY + 0.012f, -0.012f), neck * 0.9f, 0.044f + 0.007f * mus, 0.05f);
            torso.Limb(NeckBase - V(0f, 0.04f, 0f), HeadBase, neck, neck * 0.94f, 0.03f);

            // Arms
            float arm = (0.043f + 0.009f * mus + 0.009f * fat) * s;
            arms.Limb(Shoulder - V(0.05f, 0f, 0f), Shoulder, arm * 1.15f, arm * 1.22f, 0.04f);
            arms.Limb(Shoulder, Elbow, arm * 1.15f, arm * 0.84f, 0.04f);
            arms.Egg(Vector3.Lerp(Shoulder, Elbow, 0.52f) + V(0f, 0f, 0.012f), Vector3.one * (arm * (1.02f + 0.16f * mus)), 0.04f);
            arms.Limb(Vector3.Lerp(Elbow, Wrist, 0.14f), Wrist, arm * 0.92f, 0.026f * s, 0.03f);
            Vector3 along = (Fingers - Wrist).normalized;
            hands.Limb(Vector3.Lerp(Elbow, Wrist, 0.8f), Wrist, 0.03f * s, 0.025f * s, 0.02f);
            for (int i = 0; i < 4; i++)
            {
                float z = (i - 1.5f) * 0.0195f * s;
                Vector3 knuckle = Wrist + along * 0.078f * s + V(0f, 0f, z), tip = Wrist + along * (i == 0 ? 0.142f : i == 3 ? 0.152f : 0.166f) * s + V(-0.012f, 0f, z * 1.12f);
                hands.Limb(Wrist + along * 0.012f * s + V(0f, 0f, z * 0.7f), knuckle, 0.0165f * s, 0.0145f * s, 0.012f);
                hands.Limb(knuckle, tip, 0.0112f * s, 0.0088f * s, 0.006f);
            }
            hands.Limb(Wrist + along * 0.02f * s + V(-0.004f, 0f, 0.02f), Wrist + along * 0.09f * s + V(-0.016f, 0f, 0.062f * s), 0.016f * s, 0.0105f * s, 0.012f);

            // Legs
            float thigh = (0.079f + 0.008f * mus + 0.014f * fat + 0.004f * hips) * s, calf = (0.049f + 0.006f * mus + 0.006f * fat) * s;
            legs.Limb(Hip + V(0f, -0.02f, 0f), Knee, thigh, calf * 1.08f, 0.05f);
            legs.Egg(Vector3.Lerp(Hip, Knee, 0.42f) + V(0f, 0f, 0.022f), V(thigh * 0.9f, 0.16f * s, thigh * 0.8f), 0.05f);
            legs.Limb(Knee, Ankle, calf, 0.034f * s, 0.04f);
            legs.Egg(Vector3.Lerp(Knee, Ankle, 0.28f) + V(0f, 0f, -0.026f), V(calf * 0.95f, 0.1f * s, calf * (0.95f + 0.12f * mus)), 0.04f);
            feet.Limb(Ankle + V(0f, 0.05f, 0f), Ankle, 0.037f * s, 0.037f * s, 0.03f);
            feet.Limb(Ankle + V(0f, -0.04f * s, -0.014f), Vector3.Lerp(Ankle, Toe, 0.66f), 0.038f * s, 0.041f * s, 0.03f);
            feet.Limb(Vector3.Lerp(Ankle, Toe, 0.6f), Toe, 0.042f * s, 0.034f * s, 0.03f);

            // Head, in the measures of the average one
            float jaw = g.Off(Gene.Jaw), chin = g.Off(Gene.Chin), cheek = g.Off(Gene.Cheeks), brow = g.Off(Gene.Brow);
            H(V(0f, 0.027f, -0.014f), V(0.079f, 0.096f, 0.098f), 0.03f);
            H(V(0f, -0.028f, 0.018f), V(0.064f + 0.003f * cheek, 0.084f, 0.072f), 0.04f);
            HL(V(0.043f + 0.01f * jaw, -0.055f - 0.004f * jaw, 0.002f), V(0.013f + 0.005f * jaw, -0.1f - 0.009f * chin, 0.056f + 0.006f * chin), 0.026f + 0.003f * fat, 0.02f + 0.002f * jaw, 0.034f);
            H(V(0f, -0.099f - 0.01f * chin, 0.066f + 0.009f * chin), V(0.018f + 0.006f * jaw, 0.015f, 0.014f), 0.03f);
            H(V(0.043f, -0.03f, 0.055f), V(0.024f, 0.021f, 0.02f) * (1f + 0.22f * cheek), 0.03f);
            if (fatter > 0f) H(V(0f, -0.095f, 0.022f), V(0.05f, 0.03f + 0.014f * fatter, 0.045f), 0.04f);
            float gap = 0.0325f + 0.005f * g.Off(Gene.EyeGap);
            EyeRadius = (0.0175f + 0.0028f * g.Off(Gene.EyeSize)) * U;
            Eye = HeadMiddle + V(gap, -0.004f, 0.0655f) * U;
            open = (0.0076f + 0.0022f * g.Off(Gene.EyeSize)) * U;
            tilt = 0.2f * g.Off(Gene.EyeTilt) + 0.06f;
            head.Cut(HeadMiddle + V(gap, -0.003f, 0.092f) * U, V(0.021f, 0.0165f, 0.02f) * U, 0.02f * U);
            HL(V(0.013f, 0.0195f, 0.079f + 0.003f * brow), V(0.052f, 0.0215f, 0.06f), 0.0095f + 0.003f * brow, 0.008f, 0.02f);
            head.Egg(Eye, Vector3.one * (EyeRadius + 0.0045f * U), 0.007f * U);
            float nl = g.Off(Gene.NoseLength), nw = g.Off(Gene.NoseWidth), nt = g.Off(Gene.NoseTip);
            Vector3 tipOfNose = V(0f, -0.032f - 0.006f * nl + 0.006f * nt, 0.107f + 0.009f * nl);
            HL(V(0f, 0.006f, 0.08f), tipOfNose + V(0f, 0.004f, -0.004f), 0.0068f + 0.001f * nw, 0.0098f + 0.0018f * nw, 0.016f);
            H(tipOfNose, V(0.0112f + 0.003f * nw, 0.0098f, 0.0105f), 0.008f);
            H(V(0.0115f + 0.0042f * nw, tipOfNose.y - 0.003f, 0.092f + 0.004f * nl), V(0.0078f, 0.0075f, 0.0095f), 0.009f);
            // Mouth: two lips and the line between them
            float mw = 0.0285f + 0.006f * g.Off(Gene.Mouth), full = 0.0052f + 0.0022f * g.Off(Gene.Lips), my = -0.0665f;
            Vector3 corner = V(mw, my + 0.0022f, 0.0835f);
            HL(V(0f, my - 0.001f, 0.083f), V(mw * 0.85f, my, 0.0735f), 0.0145f, 0.0105f, 0.02f);
            foreach (var f in new[] { head, lips })
            {
                float melt = f == lips ? 0.002f : 0.0055f;
                f.Limb(At(V(0.004f, my + 0.0045f, 0.0945f)), At(corner), full * U, 0.0028f * U, melt * U);
                f.Limb(At(V(0f, my - 0.0058f, 0.0935f)), At(corner), full * 1.18f * U, 0.0026f * U, melt * U);
            }
            head.Cut(At(V(0f, my, 0.1005f)), V(mw * 0.98f, 0.00135f, 0.0095f) * U, 0.003f * U);
            float ear = 1f + 0.28f * g.Off(Gene.Ears);
            H(V(0.083f, -0.004f, -0.014f), V(0.0105f * ear, 0.031f * ear, 0.02f * ear), 0.01f);
            head.Cut(At(V(0.0925f, 0.001f, -0.008f)), V(0.007f, 0.02f, 0.0115f) * (ear * U), 0.006f * U);

            Dress();
        }

        Vector3 At(Vector3 p) => HeadMiddle + p * U;
        void H(Vector3 c, Vector3 r, float melt) => head.Egg(At(c), r * U, melt * U);
        void HL(Vector3 a, Vector3 b, float ra, float rb, float melt) => head.Limb(At(a), At(b), ra * U, rb * U, melt * U);

        static Vector3 Fold(Vector3 p) { p.x = Mathf.Abs(p.x); return p; }

        // ───────────────────────────── The body ─────────────────────────────

        /// <summary> How far an eye's opening is: a lens seen from the front </summary>
        float Lids(Vector3 p)
        {
            float x = p.x - Eye.x, y = p.y - Eye.y - 0.001f, c = Mathf.Cos(tilt), n = Mathf.Sin(tilt);
            (x, y) = (x * c + y * n, y * c - x * n);
            float half = EyeRadius * 0.93f, r = (half * half + open * open) / (2f * open), off = r - open;
            float lens = Mathf.Max(Mathf.Sqrt(x * x + (y + off) * (y + off)) - r, Mathf.Sqrt(x * x + (y - off) * (y - off)) - r);
            return Mathf.Max(lens, Eye.z - p.z);
        }

        public float HeadAt(Vector3 p) => Field.Less(head.At(p), Lids(p), 0.0016f);

        /// <summary> The whole body with nothing on </summary>
        public float SkinAt(Vector3 p)
        {
            p = Fold(p);
            float d = 10f;
            if (p.y > NeckBase.y - 0.12f) d = HeadAt(p);
            if (p.y > Hip.y - 0.25f) d = Field.Join(d, torso.At(p), 0.02f);
            if (p.y > Hip.y - 0.35f) d = Field.Join(Field.Join(d, arms.At(p), 0.025f), hands.At(p), 0.01f);
            if (p.y < Hip.y + 0.2f) d = Field.Join(d, legs.At(p), 0.03f);
            if (p.y < Hip.y * 0.5f) d = Field.Join(d, Mathf.Max(feet.At(p), 0.004f - p.y), 0.012f);
            return d;
        }

        float Trunk(Vector3 p) => torso.At(p);

        /// <summary> Along the arm: 0 at the shoulder, 1 at the elbow, 2 at the wrist </summary>
        float AlongArm(Vector3 p)
        {
            float t = Vector3.Dot(p - Shoulder, armWay) / (Elbow - Shoulder).magnitude;
            return t < 1f ? t : 1f + Vector3.Dot(p - Elbow, (Wrist - Elbow).normalized) / (Wrist - Elbow).magnitude;
        }

        // ───────────────────────────── Colours ─────────────────────────────

        static readonly Color[] Skins = { C(74, 46, 34), C(116, 74, 50), C(160, 108, 74), C(200, 146, 108), C(228, 180, 146), C(246, 212, 186) };
        static readonly Color[] Hairs = { C(24, 20, 22), C(58, 36, 26), C(104, 62, 34), C(160, 78, 36), C(208, 160, 88), C(232, 214, 164), C(196, 200, 208) };
        static readonly Color[] Irises = { C(66, 40, 24), C(120, 78, 36), C(96, 128, 64), C(70, 134, 172), C(128, 150, 170) };
        static Color C(byte r, byte g, byte b) => new Color32(r, g, b, 255);

        static Color Ramp(Color[] c, float t)
        {
            t = Mathf.Clamp01(t) * (c.Length - 1);
            int i = Mathf.Min((int)t, c.Length - 2);
            return Color.Lerp(c[i], c[i + 1], t - i);
        }

        public Color SkinColour => Ramp(Skins, Genes[Gene.Skin]);
        public Color HairColour => Ramp(Hairs, Genes[Gene.HairColour]);
        public Color IrisColour => Ramp(Irises, Genes[Gene.EyeColour]);
        Color Cloth => Color.HSVToRGB(Genes[Gene.Cloth] * 0.999f, 0.52f, 0.56f);
        Color Trim => Color.HSVToRGB(Genes[Gene.Trim] * 0.999f, 0.34f, 0.72f);

        Color FaceColour(Vector3 p)
        {
            p = Fold(p);
            Color skin = SkinColour, red = new Color(skin.r * 0.98f, skin.g * 0.7f, skin.b * 0.68f), lip = new Color(skin.r * 0.84f, skin.g * 0.58f, skin.b * 0.56f);
            if (p.y < NeckBase.y) return skin;
            Vector3 q = (p - HeadMiddle) / U;
            // Blood shows in the cheeks, the nose and the ears
            float warm = 0.45f * Mathf.Exp(-(q - V(0.045f, -0.034f, 0.072f)).sqrMagnitude / 0.0005f) + 0.4f * Mathf.Exp(-(q - V(0f, -0.032f, 0.112f)).sqrMagnitude / 0.0002f) + 0.35f * Mathf.InverseLerp(0.08f, 0.092f, q.x);
            var c = Color.Lerp(skin, red, warm);
            c = Color.Lerp(c, lip, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.0001f, 0.0011f, lips.At(p))));
            // The edge of the lids, where lashes grow
            float lid = q.z > 0.06f ? Mathf.InverseLerp(0.0022f, 0.0006f, Lids(p) / U) * Mathf.InverseLerp(-0.012f, 0f, q.y) : 0f;
            c = Color.Lerp(c, HairColour * 0.35f, 0.85f * lid);
            if (Genes.Beard == Beard.None || Genes.Hair != Hair.None) return c;
            return Color.Lerp(c, Color.Lerp(skin, HairColour, 0.35f), Mathf.InverseLerp(0.03f, 0.05f, q.y - q.z * 0.35f) * 0.6f);
        }

        // ───────────────────────────── What is worn ─────────────────────────────

        Layer Add(string name, Func<Vector3, float> field, Color colour, Vector3 min, Vector3 max, float cell, float shine = 0.08f, Bone? only = null, Func<Vector3, Color> paint = null)
        {
            var box = new Bounds();
            box.SetMinMax(V(-max.x, min.y, min.z), max);
            var l = new Layer { Name = name, Field = field, Colour = paint ?? (_ => colour), Box = box, Cell = cell, Shine = shine, Only = only };
            Layers.Add(l);
            return l;
        }

        void Dress()
        {
            float top = Height + 0.02f, handX = Fingers.x + 0.04f;
            Vector3 neck = NeckBase;
            // Only the skin that can be seen: under the clothes there is none to poke through
            float bare = Shoulder.y - 0.07f;
            Add("Head", p => { p = Fold(p); return Mathf.Max(Field.Join(HeadAt(p), Trunk(p), 0.02f), bare - p.y); }, SkinColour, V(0f, bare - 0.01f, -0.16f), V(0.2f, top, 0.16f), 0.0046f, 0.16f, null, FaceColour);
            float sleeve = Genes.Outfit switch { Outfit.Smith => 0.62f, Outfit.Traveller => 1.35f, _ => 1.88f };
            Add("Arms", p => { p = Fold(p); return Mathf.Max(Field.Join(arms.At(p), hands.At(p), 0.012f), sleeve - 0.12f - AlongArm(p)); }, SkinColour, V(0f, Fingers.y - 0.05f, -0.1f), V(handX, Shoulder.y, 0.12f), 0.0058f, 0.14f);

            Color cloth = Cloth, trim = Trim, leather = C(98, 66, 44), dark = C(52, 46, 50), steel = C(168, 176, 192), linen = C(214, 204, 182);
            float waist = Hip.y + 0.13f, knee = Knee.y;
            switch (Genes.Outfit)
            {
                case Outfit.Traveller:
                    Shirt("Shirt", linen, 0.0095f, sleeve, Hip.y - 0.01f);
                    Vest(cloth, 0.02f, Hip.y + 0.02f, true);
                    Trousers(Color.Lerp(dark, cloth, 0.25f), 0.0095f, knee * 0.72f);
                    Boots(leather, knee * 0.72f);
                    Belt(leather, trim, waist - 0.05f, 0.03f);
                    break;
                case Outfit.Ranger:
                    Shirt("Shirt", Color.Lerp(dark, trim, 0.4f), 0.0095f, sleeve, Hip.y - 0.01f);
                    Vest(cloth, 0.02f, Hip.y - 0.01f, false);
                    Skirt(cloth, waist - 0.03f, Mathf.Lerp(knee, Hip.y, 0.55f), 0.03f, 0.1f);
                    Trousers(Color.Lerp(dark, leather, 0.4f), 0.0085f, knee * 0.93f);
                    Boots(leather, knee * 0.93f);
                    Belt(leather, trim, waist - 0.045f, 0.034f);
                    Collar(cloth, 0.05f);
                    Bracers(leather);
                    break;
                case Outfit.Knight:
                    Shirt("Mail", C(108, 114, 128), 0.0115f, sleeve, Hip.y - 0.02f, 0.4f);
                    Vest(steel, 0.027f, waist, false, 0.75f);
                    Skirt(cloth, waist - 0.02f, Mathf.Lerp(knee, Hip.y, 0.35f), 0.036f, 0.07f);
                    Trousers(C(96, 100, 114), 0.0105f, knee * 0.97f);
                    Boots(steel, knee * 0.97f, 0.7f);
                    Belt(leather, trim, waist - 0.05f, 0.036f);
                    Pauldrons(steel, trim);
                    Bracers(steel, 0.7f);
                    Cape(cloth, knee * 0.6f);
                    break;
                case Outfit.Mage:
                    Shirt("Robe", cloth, 0.013f, sleeve, Hip.y + 0.02f, 0.05f, 0.03f);
                    Skirt(cloth, waist, 0.05f, 0.016f, 0.13f, trim);
                    Boots(leather, knee * 0.4f);
                    Belt(trim, C(220, 180, 90), waist - 0.02f, 0.034f);
                    Collar(trim, 0.045f);
                    Cape(Color.Lerp(cloth, dark, 0.45f), knee * 0.45f);
                    break;
                default:
                    Shirt("Shirt", Color.Lerp(linen, cloth, 0.35f), 0.0095f, sleeve, Hip.y - 0.01f);
                    Trousers(dark, 0.0095f, knee * 0.6f);
                    Boots(leather, knee * 0.6f);
                    Belt(leather, trim, waist - 0.05f, 0.028f);
                    Apron(leather);
                    Bracers(leather);
                    break;
            }
            MakeHair();
            MakeBeard();
            Brows();
        }

        void Shirt(string name, Color c, float thick, float sleeve, float hem, float shine = 0.05f, float flare = 0f)
        {
            Add(name, p =>
            {
                p = Fold(p);
                float along = AlongArm(p), sleeves = arms.At(p) - thick * 0.9f - flare * Mathf.Clamp01(along - 0.9f) - 0.0016f * Mathf.Sin(along * 26f + p.z * 40f);
                float d = Field.Join(Trunk(p) - thick - 0.0014f * Mathf.Sin(p.y * 70f + p.x * 60f), Mathf.Max(sleeves, (along - sleeve) * 0.25f), 0.03f);
                d = Mathf.Max(d, Mathf.Max(hem - p.y, p.y - NeckBase.y - 0.03f));
                return Field.Less(d, Field.Egg(p, NeckBase + V(0f, 0.045f, 0.03f), V(0.082f, 0.075f, 0.1f)), 0.008f);
            }, c, V(0f, Mathf.Min(hem, Wrist.y - 0.03f) - 0.01f, -0.24f), V(Wrist.x + 0.06f + flare, NeckBase.y + 0.05f, 0.28f), 0.0095f, shine);
        }

        void Vest(Color c, float thick, float hem, bool openFront, float shine = 0.06f)
        {
            Add("Vest", p =>
            {
                p = Fold(p);
                float d = Trunk(p) - thick;
                d = Mathf.Max(d, Mathf.Max(Mathf.Max(hem - p.y, p.y - NeckBase.y - 0.024f), p.x - Shoulder.x * 0.94f));
                d = Field.Less(d, Field.Limb(p, Shoulder + V(0.035f, -0.045f, 0f), Shoulder + V(0.06f, -0.02f, 0f), 0.06f, 0.05f), 0.012f);
                d = Field.Less(d, Field.Egg(p, NeckBase + V(0f, 0.03f, 0.03f), V(0.092f, 0.085f, 0.11f)), 0.008f);
                return openFront ? Mathf.Max(d, 0.024f + (p.y - hem) * 0.05f - p.x - Mathf.Max(0f, -p.z * 5f)) : d;
            }, c, V(0f, hem - 0.01f, -0.24f), V(Shoulder.x + 0.02f, NeckBase.y + 0.05f, 0.3f), 0.0085f, shine);
        }

        void Trousers(Color c, float thick, float boots)
        {
            // They end inside the boots
            float low = Mathf.Max(Ankle.y + 0.03f, boots - 0.045f);
            Add("Trousers", p =>
            {
                p = Fold(p);
                float leg = legs.At(p) - thick - 0.0018f * Mathf.Sin(p.y * 48f + p.z * 30f);
                float d = Field.Join(leg, Trunk(p) - thick, 0.03f);
                return Mathf.Max(d, Mathf.Max(p.y - Hip.y - 0.1f, low - p.y));
            }, c, V(0f, low - 0.01f, -0.22f), V(Hip.x + 0.17f, Hip.y + 0.11f, 0.24f), 0.0095f, 0.04f);
        }

        void Boots(Color c, float high, float shine = 0.25f)
        {
            Add("Boots", p =>
            {
                p = Fold(p);
                float d = Field.Join(legs.At(p) - 0.0165f, feet.At(p) - 0.009f, 0.02f);
                // A turned edge on top, and a sole
                float edge = Mathf.Max(legs.At(p) - 0.023f, Mathf.Abs(p.y - high + 0.02f) - 0.018f);
                d = Mathf.Min(Mathf.Max(d, p.y - high), edge);
                d = Mathf.Min(d, Mathf.Max(feet.At(p) - 0.0135f, p.y - 0.018f));
                return Mathf.Max(d, -p.y);
            }, c, V(0f, -0.005f, -0.14f), V(Ankle.x + 0.13f, high + 0.02f, Toe.z + 0.07f), 0.0085f, shine);
        }

        void Belt(Color c, Color buckle, float y, float thick)
        {
            Add("Belt", p => { p = Fold(p); return Field.Less(Mathf.Max(Trunk(p) - thick, Mathf.Abs(p.y - y) - 0.02f), 0.012f - p.x + (p.z < 0f ? 1f : 0f) * 0.1f + Mathf.Max(0f, p.x - 0.012f) * 2f, 0.002f); }, c, V(0f, y - 0.03f, -0.26f), V(Hip.x + 0.16f, y + 0.03f, 0.3f), 0.0065f, 0.25f);
            Add("Buckle", p => { p = Fold(p); return Mathf.Max(Mathf.Max(Trunk(p) - thick - 0.005f, -p.z), Mathf.Max(p.x - 0.026f, Mathf.Abs(p.y - y) - 0.024f)); }, buckle, V(0f, y - 0.03f, 0f), V(0.035f, y + 0.03f, 0.3f), 0.0045f, 0.9f);
        }

        void Skirt(Color c, float from, float to, float thick, float flare, Color? hem = null)
        {
            Add("Skirt", p =>
            {
                p = Fold(p);
                float t = Mathf.Clamp01((from - p.y) / (from - to)), a = Mathf.Atan2(p.x, p.z);
                // An oval that opens as it falls, with folds that deepen
                float rx = Mathf.Max(Hip.x + 0.085f, 0.15f) + flare * t, rz = 0.125f + 0.016f * Genes.Off(Gene.Weight) + flare * t;
                float oval = Field.Egg(V(p.x, 0f, p.z + 0.004f), Vector3.zero, V(rx, 1f, rz)) - 0.013f * t * Mathf.Sin(a * 11f);
                float d = Field.Join(oval - 0.006f, Mathf.Max(Trunk(p) - thick, from - 0.13f - p.y), 0.03f);
                return Mathf.Max(d, Mathf.Max(p.y - from, to - p.y)) * 0.85f;
            }, c, V(0f, to - 0.01f, -0.38f), V(0.4f, from + 0.01f, 0.4f), 0.0095f, 0.05f, null, p => hem.HasValue && p.y < to + 0.045f ? hem.Value : c);
        }

        void Collar(Color c, float size)
        {
            Add("Collar", p =>
            {
                p = Fold(p);
                Vector3 q = p - NeckBase - V(0f, 0.005f, 0.006f);
                float ring = Mathf.Sqrt(q.x * q.x + q.z * q.z * 0.9f) - 0.083f - 0.1f * Mathf.Max(0f, -q.y);
                return new Vector2(ring, (q.y + 0.35f * q.z) * 0.8f).magnitude - size * 0.52f - 0.003f * Mathf.Sin(Mathf.Atan2(q.x, q.z) * 9f);
            }, c, NeckBase + V(0f, -0.1f, -0.16f), V(0.16f, NeckBase.y + 0.1f, 0.17f), 0.008f, 0.05f);
        }

        void Bracers(Color c, float shine = 0.25f)
        {
            Add("Bracers", p => { p = Fold(p); float along = AlongArm(p); return Mathf.Max(arms.At(p) - 0.019f, (Mathf.Abs(along - 1.6f) - 0.29f) * 0.24f); }, c, V(Elbow.x - 0.04f, Wrist.y - 0.02f, -0.08f), V(Wrist.x + 0.05f, Elbow.y + 0.04f, 0.12f), 0.0075f, shine);
        }

        void Pauldrons(Color c, Color edge)
        {
            Vector3 at = Shoulder + V(0.012f, 0.012f, 0f);
            Add("Pauldrons", p =>
            {
                p = Fold(p);
                float d = 10f;
                for (int i = 0; i < 3; i++)
                {
                    Vector3 o = at + armWay * (i * 0.036f);
                    float egg = Field.Egg(p, o, V(0.083f, 0.07f, 0.088f) * (1f - 0.05f * i)), side = Vector3.Dot(p - o, armWay);
                    d = Mathf.Min(d, Mathf.Max(egg - 0.0055f, side - 0.022f));
                }
                return d;
            }, c, V(at.x - 0.11f, at.y - 0.13f, -0.11f), V(at.x + 0.15f, at.y + 0.09f, 0.1f), 0.007f, 0.8f, null, p => Vector3.Dot(Fold(p) - at, armWay) > 0.083f ? edge : c);
        }

        void Cape(Color c, float low)
        {
            float top = Shoulder.y + 0.035f;
            Add("Cape", p =>
            {
                p = Fold(p);
                float t = Mathf.Clamp01((top - p.y) / (top - low)), half = Shoulder.x * 0.92f + 0.12f * t;
                float back = -0.135f - 0.022f * Genes.Off(Gene.Weight) - 0.1f * t + 0.5f * p.x * p.x - 0.016f * t * Mathf.Cos(p.x * 42f);
                float over = -0.1f * Mathf.Clamp01((p.y - top + 0.09f) / 0.09f);
                float sheet = Mathf.Abs(p.z - back + over) - 0.0105f;
                return Mathf.Max(sheet, Mathf.Max(p.x - half, Mathf.Max(p.y - top, low - p.y))) * 0.7f;
            }, c, V(0f, low - 0.01f, -0.36f), V(0.36f, top + 0.01f, 0.1f), 0.0095f, 0.05f);
        }

        void Apron(Color c)
        {
            float low = Mathf.Lerp(Knee.y, Hip.y, 0.25f), high = Shoulder.y - 0.09f;
            Add("Apron", p =>
            {
                p = Fold(p);
                float body = Field.Join(Trunk(p), legs.At(p), 0.16f) - 0.026f, wide = p.y > Hip.y + 0.13f ? 0.095f : 0.15f;
                return Mathf.Max(Mathf.Max(body - 0.004f, 0.03f - p.z), Mathf.Max(p.x - wide, Mathf.Max(p.y - high, low - p.y)));
            }, c, V(0f, low - 0.01f, 0.02f), V(0.17f, high + 0.01f, 0.32f), 0.0085f, 0.2f);
        }

        // ───────────────────────────── Hair ─────────────────────────────

        void MakeHair()
        {
            var style = Genes.Hair;
            if (style == Hair.None) return;
            float thick = style switch { Hair.Cropped => 0.0065f, Hair.Curly => 0.027f, Hair.Crest => 0.0048f, Hair.Spiky => 0.012f, _ => 0.0145f };
            float nape = style switch { Hair.Cropped => -0.05f, Hair.Swept => -0.055f, Hair.Bob => -0.1f, Hair.Curly => -0.075f, _ => -0.06f };
            var spikes = new Field();
            if (style == Hair.Spiky)
                for (int i = 0; i < 26; i++)
                {
                    // Spread evenly over the crown by the golden angle
                    float a = i * 2.39996f, h = 1f - i / 34f, r = Mathf.Sqrt(1f - h * h);
                    Vector3 n = V(Mathf.Abs(r * Mathf.Cos(a)), h, r * Mathf.Sin(a) - 0.25f).normalized;
                    spikes.Limb(At(V(0f, 0.03f, -0.018f) + Vector3.Scale(n, V(0.076f, 0.09f, 0.094f))), At(V(0f, 0.034f, -0.026f) + Vector3.Scale(n, V(0.112f, 0.142f, 0.136f)) + V(0f, 0.01f, 0f)), 0.019f * U, 0.0025f * U, 0.012f * U);
                }
            Add("Hair", p =>
            {
                p = Fold(p);
                Vector3 q = (p - HeadMiddle) / U;
                float skull = Field.Egg(q, V(0f, 0.027f, -0.014f), V(0.079f, 0.096f, 0.098f)), around = Mathf.Atan2(q.x, -q.z), d;
                // Strands: ridges that run from the crown down
                float strand = style == Hair.Curly
                    ? 0.0075f * Mathf.Sin(q.x * 150f) * Mathf.Sin(q.y * 140f + 1f) * Mathf.Sin(q.z * 145f)
                    : 0.0016f * Mathf.Sin(around * 34f + q.y * 60f) + 0.0011f * Mathf.Sin(around * 71f - q.y * 40f);
                d = skull - thick - strand * (style == Hair.Crest ? 0.4f : 1f);
                // Where it grows: over a line from the forehead, in front of the ear and down to the nape
                float front = q.y - 0.052f - 0.75f * (q.z - 0.066f) * (q.z > 0.02f ? -1f : 0f) - 0.25f * q.x;
                float line = q.z > 0.022f ? 0.0605f - q.y - (0.084f - q.z) * -0.22f - Mathf.Max(0f, 0.058f - q.z) * 1.5f + (style == Hair.Swept ? 0.006f * Mathf.Sin(q.x * 45f + 0.6f) : 0f) : nape - q.y;
                float ears = style == Hair.Bob || style == Hair.Long || style == Hair.Curly ? -1f : 0.032f - (q - V(0.085f, -0.012f, -0.006f)).magnitude;
                d = Mathf.Max(d, Mathf.Max(line, ears) * 0.7f);
                switch (style)
                {
                    case Hair.Swept:
                        d = Field.Join(d, Field.Limb(q, V(0.052f, 0.082f, 0.064f), V(0.02f, 0.118f, 0.02f), 0.012f, 0.022f) - strand, 0.018f);
                        break;
                    case Hair.Bob:
                    {
                        float bell = Field.Egg(q, V(0f, -0.004f, -0.03f), V(0.1f, 0.115f, 0.092f)) - strand;
                        d = Field.Join(d, Mathf.Max(bell, Mathf.Max(-0.085f - q.y, Mathf.Max(q.z - 0.03f, -(bell + 0.022f)))), 0.012f);
                        break;
                    }
                    case Hair.Long:
                    {
                        float t = Mathf.Clamp01((0.02f - q.y) / 0.3f), w = 0.088f + 0.018f * Mathf.Sin(t * 3f);
                        float fall = Mathf.Max(Field.Egg(V(q.x, 0f, q.z + 0.05f + 0.035f * t), Vector3.zero, V(w, 1f, 0.058f - 0.012f * t)) - strand * 1.7f, Mathf.Max(q.y - 0.05f, -0.3f - q.y + 0.03f * Mathf.Cos(q.x * 30f)));
                        d = Field.Join(d, fall, 0.02f);
                        break;
                    }
                    case Hair.Bun:
                        d = Field.Join(d, (q - V(0f, 0.095f, -0.105f)).magnitude - 0.04f - 0.0022f * Mathf.Sin(Mathf.Atan2(q.x, q.y - 0.095f) * 12f + q.z * 90f), 0.01f);
                        break;
                    case Hair.Crest:
                    {
                        float a = Mathf.Atan2(q.y - 0.01f, q.z + 0.014f), high = 0.047f + 0.012f * Mathf.Sin(a * 13f);
                        d = Mathf.Min(d + 0.002f, Mathf.Max(skull - high, Mathf.Max(q.x - 0.014f - 0.12f * (0.05f - skull), Mathf.Max(q.z > 0.03f ? 0.06f - q.y : -1f, -0.03f - q.y))) * 0.8f);
                        break;
                    }
                    case Hair.Spiky:
                        d = Field.Join(d, spikes.At(p) / U, 0.01f);
                        break;
                }
                return d * U;
            }, HairColour, V(0f, HeadMiddle.y - (style == Hair.Long ? 0.33f : 0.14f) * U, HeadMiddle.z - 0.19f * U), V(0.15f * U, Height + 0.075f * U, HeadMiddle.z + 0.125f * U), 0.0052f, 0.35f, Bone.Head,
            p => HairColour * (0.88f + 0.12f * Mathf.Sin(Mathf.Atan2(p.x, HeadMiddle.z - p.z) * 34f + p.y * 60f)));
        }

        void MakeBeard()
        {
            var style = Genes.Beard;
            if (style == Beard.None) return;
            Add("Beard", p =>
            {
                p = Fold(p);
                Vector3 q = (p - HeadMiddle) / U;
                float strand = 0.0013f * Mathf.Sin(q.x * 420f + q.y * 60f) + 0.001f * Mathf.Sin(q.x * 230f - q.z * 160f), d = 10f;
                if (style == Beard.Moustache || style >= Beard.Full) d = Field.Limb(q, V(0.003f, -0.0525f, 0.0965f), V(0.03f, -0.066f, 0.076f), 0.0072f, 0.0035f) - strand;
                if (style == Beard.Goatee) d = Field.Egg(q, V(0f, -0.105f, 0.078f), V(0.021f, 0.024f, 0.017f)) - strand;
                if (style >= Beard.Full)
                {
                    float skin = head.At(p) / U - 0.0085f - strand;
                    float edge = Mathf.Max(q.y + 0.036f + 0.75f * Mathf.Max(0f, 0.045f - q.x), 0.012f - q.z * 0.6f - 0.004f);
                    float mouth = Field.Egg(q, V(0f, -0.0665f, 0.09f), V(0.0275f, 0.0135f, 0.03f));
                    d = Mathf.Min(d, Field.Less(Mathf.Max(skin, edge), mouth, 0.004f));
                    if (style == Beard.Long) d = Field.Join(d, Mathf.Max(Field.Limb(q, V(0f, -0.105f, 0.062f), V(0f, -0.215f, 0.07f), 0.04f, 0.01f) - strand * 2f, q.y + 0.085f), 0.014f);
                }
                return d * U;
            }, HairColour * 0.95f, V(0f, HeadMiddle.y - 0.24f * U, HeadMiddle.z - 0.02f), V(0.09f * U, HeadMiddle.y, HeadMiddle.z + 0.13f * U), 0.0045f, 0.25f, Bone.Head);
        }

        void Brows()
        {
            float b = Genes.Off(Gene.Brow), slope = 0.16f * Genes.Off(Gene.EyeTilt);
            Add("Brows", p =>
            {
                p = Fold(p);
                Vector3 q = (p - HeadMiddle) / U;
                float x = Mathf.InverseLerp(0.013f, 0.054f, q.x), y = 0.0275f + 0.006f * Mathf.Sin(x * 2.4f) + slope * (q.x - 0.03f);
                float along = Mathf.Max(0.013f - q.x, q.x - 0.055f), tall = Mathf.Abs(q.y - y) - (0.0042f + 0.0014f * b) * (1f - 0.55f * x);
                return Mathf.Max(Mathf.Max(head.At(p) / U - 0.0024f, 0.02f - q.z), Mathf.Max(along, tall)) * U;
            }, HairColour * 0.8f, V(0f, HeadMiddle.y + 0.01f * U, HeadMiddle.z), V(0.07f * U, HeadMiddle.y + 0.05f * U, HeadMiddle.z + 0.11f * U), 0.0024f, 0.1f, Bone.Head);
        }

        // ───────────────────────────── Bones ─────────────────────────────

        static Vector3 Mirror(Vector3 v) => V(-v.x, v.y, v.z);

        /// <summary> Where a bone starts and ends while the body is at rest </summary>
        public (Vector3 from, Vector3 to) Of(Bone b) => b switch
        {
            Bone.Hips => (V(0f, Hip.y + 0.02f, 0f), Waist - V(0f, 0.04f, 0f)), Bone.Spine => (Waist - V(0f, 0.04f, 0f), V(0f, Shoulder.y - 0.17f, 0f)),
            Bone.Chest => (V(0f, Shoulder.y - 0.17f, 0f), NeckBase), Bone.Neck => (NeckBase, HeadBase), Bone.Head => (HeadBase, HeadMiddle + V(0f, 0.09f * U, 0f)),
            Bone.ArmR => (Shoulder, Elbow), Bone.ForearmR => (Elbow, Wrist), Bone.HandR => (Wrist, Fingers),
            Bone.ArmL => (Mirror(Shoulder), Mirror(Elbow)), Bone.ForearmL => (Mirror(Elbow), Mirror(Wrist)), Bone.HandL => (Mirror(Wrist), Mirror(Fingers)),
            Bone.ThighR => (Hip, Knee), Bone.ShinR => (Knee, Ankle), Bone.FootR => (Ankle, Toe),
            Bone.ThighL => (Mirror(Hip), Mirror(Knee)), Bone.ShinL => (Mirror(Knee), Mirror(Ankle)), _ => (Mirror(Ankle), Mirror(Toe)),
        };

        public static Bone? ParentOf(Bone b) => b switch
        {
            Bone.Hips => null, Bone.Spine => Bone.Hips, Bone.Chest => Bone.Spine, Bone.Neck => Bone.Chest, Bone.Head => Bone.Neck, Bone.ArmR => Bone.Chest, Bone.ArmL => Bone.Chest,
            Bone.ThighR => Bone.Hips, Bone.ThighL => Bone.Hips, _ => (Bone)((int)b - 1),
        };

        /// <summary> How wide the flesh is around each bone: a point belongs to the bone it is deepest in </summary>
        static readonly float[] Girth = { 0.15f, 0.14f, 0.16f, 0.06f, 0.1f, 0.055f, 0.045f, 0.04f, 0.055f, 0.045f, 0.04f, 0.085f, 0.055f, 0.05f, 0.085f, 0.055f, 0.05f };

        public BoneWeight Weigh(Vector3 p)
        {
            var w = new BoneWeight();
            for (int b = 0; b < Girth.Length; b++)
            {
                if (b >= 5 && (p.x > 0.004f) != ((b - 5) / 3 % 2 == 0) && Mathf.Abs(p.x) > 0.004f) continue;
                var (from, to) = Of((Bone)b);
                float d = Mathf.Max(0.004f, Field.Limb(p, from, to, 0f, 0f)) / Girth[b], v = 1f / (d * d * d * d * d * d);
                if (v > w.weight0) { Shift(ref w, 0); w.boneIndex0 = b; w.weight0 = v; }
                else if (v > w.weight1) { Shift(ref w, 1); w.boneIndex1 = b; w.weight1 = v; }
                else if (v > w.weight2) { Shift(ref w, 2); w.boneIndex2 = b; w.weight2 = v; }
                else if (v > w.weight3) { w.boneIndex3 = b; w.weight3 = v; }
            }
            float sum = w.weight0 + w.weight1 + w.weight2 + w.weight3;
            w.weight0 /= sum; w.weight1 /= sum; w.weight2 /= sum; w.weight3 /= sum;
            return w;
        }

        /// <summary> The same weights for the point on the other side </summary>
        public static BoneWeight Mirror(BoneWeight w)
        {
            w.boneIndex0 = Other(w.boneIndex0); w.boneIndex1 = Other(w.boneIndex1); w.boneIndex2 = Other(w.boneIndex2); w.boneIndex3 = Other(w.boneIndex3);
            return w;
        }

        static int Other(int b) => b < 5 ? b : (b - 5) / 3 % 2 == 0 ? b + 3 : b - 3;

        static void Shift(ref BoneWeight w, int from)
        {
            w.boneIndex3 = w.boneIndex2; w.weight3 = w.weight2;
            if (from <= 1) { w.boneIndex2 = w.boneIndex1; w.weight2 = w.weight1; }
            if (from == 0) { w.boneIndex1 = w.boneIndex0; w.weight1 = w.weight0; }
        }
    }
}

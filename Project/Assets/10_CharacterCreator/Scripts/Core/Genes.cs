// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;

namespace Gameplay.Characters
{
    public enum Gene
    {
        Height, Weight, Muscle, Shoulders, Hips, Legs, Head,
        Jaw, Chin, Cheeks, NoseLength, NoseWidth, NoseTip, EyeSize, EyeGap, EyeTilt, Brow, Mouth, Lips, Ears,
        Skin, HairColour, EyeColour, Cloth, Trim,
    }

    public enum Hair { None, Cropped, Swept, Bob, Long, Bun, Crest, Curly, Spiky }
    public enum Beard { None, Moustache, Goatee, Full, Long }
    public enum Outfit { Traveller, Ranger, Knight, Mage, Smith }

    /// <summary> All that makes someone who they are: numbers from 0 to 1 and three choices. A half everywhere is the average person </summary>
    public sealed class Genes
    {
        public const int Count = 25, Shape = 20;
        public readonly float[] Values = new float[Count];
        public Hair Hair = Hair.Swept;
        public Beard Beard;
        public Outfit Outfit;

        public Genes()
        {
            for (int i = 0; i < Count; i++) Values[i] = 0.5f;
        }

        public float this[Gene g]
        {
            get => Values[(int)g];
            set => Values[(int)g] = Math.Max(0f, Math.Min(1f, value));
        }

        /// <summary> From −1 to 1, with the average at 0 </summary>
        public float Off(Gene g) => Values[(int)g] * 2f - 1f;

        public Genes Copy()
        {
            var g = new Genes { Hair = Hair, Beard = Beard, Outfit = Outfit };
            Array.Copy(Values, g.Values, Count);
            return g;
        }

        static float Bell(Random r) => (float)((r.NextDouble() + r.NextDouble() + r.NextDouble()) / 1.5 - 1.0);

        /// <summary> Someone new. Most are near the average, as people are, and what goes together in people goes together here </summary>
        public static Genes Anyone(Random r)
        {
            var g = new Genes();
            for (int i = 0; i < Shape; i++) g.Values[i] = Clamp(0.5f + 0.5f * Bell(r));
            g[Gene.Shoulders] = 0.6f * g[Gene.Shoulders] + 0.4f * g[Gene.Muscle];
            g[Gene.Jaw] = 0.7f * g[Gene.Jaw] + 0.3f * g[Gene.Muscle];
            g[Gene.Cheeks] = 0.7f * g[Gene.Cheeks] + 0.3f * g[Gene.Weight];
            g[Gene.Head] = 0.8f * g[Gene.Head] + 0.2f * (1f - g[Gene.Height]);
            for (int i = Shape; i < Count; i++) g.Values[i] = (float)r.NextDouble();
            g.Hair = (Hair)r.Next(9);
            g.Beard = r.NextDouble() < 0.6 ? Beard.None : (Beard)r.Next(1, 5);
            g.Outfit = (Outfit)r.Next(5);
            return g;
        }

        /// <summary> A child of two: each thing from one, from the other or between, and now and then something of its own </summary>
        public static Genes Child(Genes a, Genes b, Random r)
        {
            var g = new Genes();
            for (int i = 0; i < Count; i++)
            {
                float t = (float)r.NextDouble() * 1.5f - 0.25f;
                g.Values[i] = Clamp(a.Values[i] + (b.Values[i] - a.Values[i]) * Clamp(t) + 0.06f * Bell(r));
            }
            g.Hair = r.Next(2) == 0 ? a.Hair : b.Hair;
            g.Beard = r.Next(2) == 0 ? a.Beard : b.Beard;
            g.Outfit = r.Next(2) == 0 ? a.Outfit : b.Outfit;
            return g;
        }

        static float Clamp(float v) => Math.Max(0f, Math.Min(1f, v));

        /// <summary> Everyone fits in 40 letters </summary>
        public string Code()
        {
            var b = new List<byte> { 1, (byte)Hair, (byte)Beard, (byte)Outfit };
            foreach (float v in Values) b.Add((byte)Math.Round(v * 255));
            b.Add(Check(b));
            return Convert.ToBase64String(b.ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        static byte Check(List<byte> b)
        {
            int h = 7;
            for (int i = 0; i < Count + 4; i++) h = (h * 31 + b[i]) % 251;
            return (byte)h;
        }

        public static Genes Read(string code)
        {
            string t = (code ?? "").Trim().Replace('-', '+').Replace('_', '/');
            byte[] b;
            try { b = Convert.FromBase64String(t.PadRight((t.Length + 3) / 4 * 4, '=')); }
            catch (FormatException) { return null; }
            if (b.Length != Count + 5 || b[0] != 1 || b[1] > 8 || b[2] > 4 || b[3] > 4 || b[Count + 4] != Check(new List<byte>(b))) return null;
            var g = new Genes { Hair = (Hair)b[1], Beard = (Beard)b[2], Outfit = (Outfit)b[3] };
            for (int i = 0; i < Count; i++) g.Values[i] = b[4 + i] / 255f;
            return g;
        }
    }
}

// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;

namespace Gameplay.Characters
{
    /// <summary>
    ///     Pulling on the body itself instead of on a slider. The surface is known as a formula, so it can be asked how far each gene
    ///     moves the point that was caught; the ones that move it most take up most of the pull
    /// </summary>
    public sealed class Grab
    {
        public Vector3 Point { get; private set; }
        public Vector3 Normal { get; private set; }
        public readonly float[] Moves = new float[Genes.Shape];

        /// <summary> Walks a ray to the skin, a distance at a time </summary>
        public static bool Hit(Body body, Ray ray, out Vector3 at)
        {
            float t = 0f;
            for (int i = 0; i < 160 && t < 12f; i++)
            {
                at = ray.GetPoint(t);
                float d = body.SkinAt(at);
                if (d < 0.0008f) return true;
                t += Mathf.Max(0.0006f, d * 0.75f);
            }
            at = default;
            return false;
        }

        public static Vector3 NormalAt(Body b, Vector3 p)
        {
            const float h = 0.002f;
            return new Vector3(b.SkinAt(p + Vector3.right * h) - b.SkinAt(p - Vector3.right * h), b.SkinAt(p + Vector3.up * h) - b.SkinAt(p - Vector3.up * h), b.SkinAt(p + Vector3.forward * h) - b.SkinAt(p - Vector3.forward * h)).normalized;
        }

        public Grab(Genes genes, Body body, Vector3 point)
        {
            Point = point;
            Normal = NormalAt(body, point);
            bool face = point.y > body.HeadBase.y - 0.05f;
            const float step = 0.06f;
            float here = body.SkinAt(point);
            for (int i = 0; i < Genes.Shape; i++)
            {
                // Those of the body barely answer on the face, or pulling a nose would make a giant
                bool ofFace = i >= (int)Gene.Jaw;
                if (ofFace != face) continue;
                var other = genes.Copy();
                float v = genes.Values[i], to = v > 0.5f ? v - step : v + step;
                other.Values[i] = to;
                Moves[i] = -(new Body(other).SkinAt(point) - here) / (to - v);
            }
        }

        /// <summary> Changes the genes so that the point goes where it is pulled, as far as they can take it </summary>
        public void Pull(Genes from, Genes to, Vector3 by)
        {
            float want = Vector3.Dot(by, Normal), goal = want;
            System.Array.Copy(from.Values, to.Values, Genes.Count);
            // The answer is only straight for small pulls: look where the skin went, and pull what is missing
            for (int look = 0; look < 3; look++)
            {
                Share(to, want);
                if (look < 2) want = Mathf.Clamp(new Body(to).SkinAt(Point + Normal * goal), -0.03f, 0.03f);
            }
        }

        void Share(Genes to, float want)
        {
            // Those that reach their end leave the rest of the pull to the others
            var free = new List<int>();
            for (int i = 0; i < Genes.Shape; i++) if (Mathf.Abs(Moves[i]) > 1e-4f) free.Add(i);
            for (int round = 0; round < 4 && Mathf.Abs(want) > 1e-5f && free.Count > 0; round++)
            {
                float sum = 1e-6f, left = want;
                foreach (int i in free) sum += Moves[i] * Moves[i];
                for (int k = free.Count - 1; k >= 0; k--)
                {
                    int i = free[k];
                    float before = to.Values[i], after = Mathf.Clamp01(before + want * Moves[i] / sum);
                    to.Values[i] = after;
                    left -= (after - before) * Moves[i];
                    if (after <= 0f || after >= 1f) free.RemoveAt(k);
                }
                want = left;
            }
        }

        public Gene Main
        {
            get
            {
                int best = 0;
                for (int i = 1; i < Moves.Length; i++) if (Mathf.Abs(Moves[i]) > Mathf.Abs(Moves[best])) best = i;
                return (Gene)best;
            }
        }
    }
}

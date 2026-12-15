// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;

namespace Gameplay.Bezier
{
    /// <summary>
    ///     Distance along a path. A Bézier parameter does not advance at constant speed (it bunches up where the
    ///     handles are short), so moving at a steady speed or placing points a set distance apart needs the arc
    ///     length s(t) and its inverse t(s). s(t) is integrated with 5-point Gauss-Legendre on small pieces of each
    ///     segment; t(s) is found in that table and polished with Newton steps, since ds/dt = |B′(t)|
    /// </summary>
    public sealed class ArcLength
    {
        public const int PiecesPerSegment = 32;

        readonly BezierPath path;
        int builtVersion = -1;
        // cumulative[k] = arc length at global parameter k / PiecesPerSegment
        readonly List<float> cumulative = new List<float>();

        static readonly float[] Nodes = { -0.9061798459f, -0.5384693101f, 0f, 0.5384693101f, 0.9061798459f };
        static readonly float[] Weights = { 0.2369268851f, 0.4786286705f, 0.5688888889f, 0.4786286705f, 0.2369268851f };

        public ArcLength(BezierPath path) => this.path = path;

        public float Length
        {
            get
            {
                Build();
                return cumulative[cumulative.Count - 1];
            }
        }

        void Build()
        {
            if (builtVersion == path.Version && cumulative.Count > 0) return;
            builtVersion = path.Version;
            cumulative.Clear();
            cumulative.Add(0f);
            float total = 0f;
            int pieces = path.SegmentCount * PiecesPerSegment;
            for (int k = 0; k < pieces; k++)
            {
                total += Integrate(k / (float)PiecesPerSegment, (k + 1) / (float)PiecesPerSegment);
                cumulative.Add(total);
            }
        }

        /// <summary> ∫ |B′(t)| dt between two global parameters in the same segment </summary>
        float Integrate(float from, float to)
        {
            float half = (to - from) / 2f, mid = (to + from) / 2f;
            float sum = 0f;
            for (int i = 0; i < 5; i++) sum += Weights[i] * path.Derivative(mid + half * Nodes[i]).magnitude;
            return sum * half;
        }

        /// <summary> Arc length from the start to global parameter t </summary>
        public float DistanceAt(float t)
        {
            Build();
            t = Mathf.Clamp(t, 0f, path.SegmentCount);
            int k = Mathf.Min((int)(t * PiecesPerSegment), cumulative.Count - 2);
            float start = k / (float)PiecesPerSegment;
            return cumulative[k] + Integrate(start, t);
        }

        /// <summary> Global parameter at a distance along the path </summary>
        public float ParameterAt(float distance)
        {
            Build();
            float length = cumulative[cumulative.Count - 1];
            if (path.Closed) distance = Mathf.Repeat(distance, length);
            distance = Mathf.Clamp(distance, 0f, length);

            // Binary search for the piece, then a linear guess inside it
            int lo = 0, hi = cumulative.Count - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (cumulative[mid] <= distance) lo = mid;
                else hi = mid;
            }
            float pieceLength = cumulative[hi] - cumulative[lo];
            float f = pieceLength > 1e-9f ? (distance - cumulative[lo]) / pieceLength : 0f;
            float a = lo / (float)PiecesPerSegment, b = hi / (float)PiecesPerSegment;
            float t = Mathf.Lerp(a, b, f);

            // Newton on s(t) − distance = 0, kept inside the piece
            for (int i = 0; i < 4; i++)
            {
                float error = cumulative[lo] + Integrate(a, t) - distance;
                float speed = path.Derivative(t).magnitude;
                if (speed < 1e-6f) break;
                t = Mathf.Clamp(t - error / speed, a, b);
                if (Mathf.Abs(error) < 1e-6f) break;
            }
            return t;
        }

        public Vector3 PointAtDistance(float distance) => path.Point(ParameterAt(distance));

        /// <summary>
        ///     Parameters of points <paramref name="spacing"/> apart along the curve, starting at the start. On a closed
        ///     path the spacing is adjusted a little so the gap across the seam matches the others
        /// </summary>
        public List<float> EvenlySpaced(float spacing, List<float> into = null)
        {
            into ??= new List<float>();
            into.Clear();
            float length = Length;
            if (spacing <= 0f || length <= 0f) return into;
            int count;
            if (path.Closed)
            {
                count = Mathf.Max(3, Mathf.RoundToInt(length / spacing));
                spacing = length / count;
            }
            else count = Mathf.FloorToInt(length / spacing + 1e-4f) + 1;
            for (int i = 0; i < count; i++) into.Add(ParameterAt(i * spacing));
            return into;
        }
    }
}

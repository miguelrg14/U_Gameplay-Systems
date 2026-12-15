// Miguel Rodríguez Gallego
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Gameplay.Bezier.Tests
{
    public class BezierTests
    {
        /// <summary> One segment with explicit control points </summary>
        static BezierPath Single(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3)
        {
            var path = new BezierPath(new[] { p0, p3 }, false, HandleMode.Free);
            path.Anchors[0] = new Anchor(p0, Vector3.zero, p1 - p0);
            path.Anchors[1] = new Anchor(p3, p2 - p3, Vector3.zero);
            path.Changed();
            return path;
        }

        // A segment whose handles are very unequal: t runs slowly at one end and fast at the other
        static BezierPath Skewed() => Single(Vector3.zero, new Vector3(0.2f, 0f, 0.1f), new Vector3(5f, 0f, 6f), new Vector3(10f, 0f, 2f));

        [Test]
        public void SegmentsStartEndAndLeaveAlongTheirHandles()
        {
            Vector3 p0 = new Vector3(1, 2, 3), p1 = new Vector3(4, 0, 1), p2 = new Vector3(-2, 5, 7), p3 = new Vector3(6, 6, 0);
            Assert.That(Vector3.Distance(BezierPath.Point(p0, p1, p2, p3, 0f), p0), Is.LessThan(1e-5f));
            Assert.That(Vector3.Distance(BezierPath.Point(p0, p1, p2, p3, 1f), p3), Is.LessThan(1e-5f));
            Assert.That(Vector3.Distance(BezierPath.Derivative(p0, p1, p2, p3, 0f), 3f * (p1 - p0)), Is.LessThan(1e-4f));
            Assert.That(Vector3.Distance(BezierPath.Derivative(p0, p1, p2, p3, 1f), 3f * (p3 - p2)), Is.LessThan(1e-4f));
            // The derivative is the slope of the curve
            const float h = 1e-3f;
            Vector3 numeric = (BezierPath.Point(p0, p1, p2, p3, 0.4f + h) - BezierPath.Point(p0, p1, p2, p3, 0.4f - h)) / (2 * h);
            Assert.That(Vector3.Distance(numeric, BezierPath.Derivative(p0, p1, p2, p3, 0.4f)), Is.LessThan(5e-3f));
        }

        [Test]
        public void ArcLengthOfALineAndOfACircle()
        {
            // A straight segment with uneven handles: t is not distance, but the length still is the chord
            var line = Single(Vector3.zero, new Vector3(0.5f, 0, 0), new Vector3(9f, 0, 0), new Vector3(10f, 0, 0));
            var arc = new ArcLength(line);
            Assert.AreEqual(10f, arc.Length, 1e-4f);
            for (float d = 0f; d <= 10f; d += 1.25f)
                Assert.AreEqual(d, arc.PointAtDistance(d).x, 1e-3f, "a point at distance d is d along the line");

            // Quarter circle of radius 5 with the usual handle length 0.5523 r
            const float r = 5f, k = 0.55228475f * r;
            var quarter = Single(new Vector3(r, 0, 0), new Vector3(r, 0, k), new Vector3(k, 0, r), new Vector3(0, 0, r));
            Assert.AreEqual(Mathf.PI / 2f * r, new ArcLength(quarter).Length, 3e-4f * r * Mathf.PI / 2f);
            // The cubic is not a true arc: its radius is off by 0.03 %, but its curvature by about 0.6 %
            Assert.AreEqual(1f / r, quarter.Curvature(0.5f), 0.01f / r, "curvature close to 1 / r");
        }

        [Test]
        public void DistanceAndParameterInvertEachOther()
        {
            var path = Skewed();
            var arc = new ArcLength(path);
            for (float t = 0f; t <= 1f; t += 0.05f)
                Assert.AreEqual(t, arc.ParameterAt(arc.DistanceAt(t)), 1e-4f);
            float previous = -1f;
            for (float d = 0f; d <= arc.Length; d += arc.Length / 50f)
            {
                float t = arc.ParameterAt(d);
                Assert.Greater(t, previous, "monotonic");
                previous = t;
            }
        }

        [Test]
        public void EvenSpacingIsEvenAlongTheCurveAndEqualStepsInTAreNot()
        {
            var path = Skewed();
            var arc = new ArcLength(path);
            var even = arc.EvenlySpaced(0.25f);
            Assert.Greater(even.Count, 40);
            for (int i = 1; i < even.Count; i++)
                Assert.AreEqual(0.25f, arc.DistanceAt(even[i]) - arc.DistanceAt(even[i - 1]), 0.25f * 1e-3f);

            float min = float.MaxValue, max = 0f;
            for (int i = 1; i <= even.Count; i++)
            {
                float gap = arc.DistanceAt(i / (float)even.Count) - arc.DistanceAt((i - 1) / (float)even.Count);
                min = Mathf.Min(min, gap);
                max = Mathf.Max(max, gap);
            }
            Assert.Greater(max / min, 3f, "equal steps in t bunch up where the handle is short");

            // On a closed path the spacing adjusts so the gap across the seam is the same
            var loop = new BezierPath(new[] { new Vector3(0, 0, 0), new Vector3(10, 0, 0), new Vector3(10, 0, 7), new Vector3(0, 0, 9) }, true);
            var loopArc = new ArcLength(loop);
            var points = loopArc.EvenlySpaced(1.3f);
            float expected = loopArc.Length / points.Count;
            Assert.AreEqual(expected, loopArc.Length - loopArc.DistanceAt(points[points.Count - 1]), expected * 1e-3f);
        }

        [Test]
        public void AutoAndAlignedHandlesKeepTheCurveSmooth()
        {
            var path = new BezierPath(new[] { new Vector3(0, 0, 0), new Vector3(5, 2, 3), new Vector3(9, 0, -2), new Vector3(14, 1, 4) }, false);
            path.MoveAnchor(1, new Vector3(4, 3, 6));
            for (int i = 1; i < path.Anchors.Count - 1; i++)
            {
                var a = path.Anchors[i];
                Assert.AreEqual(-1f, Vector3.Dot(a.In.normalized, a.Out.normalized), 1e-5f, $"anchor {i}: handles opposite");
                // The tangent arriving equals the one leaving, in direction
                Vector3 arriving = path.Derivative(i - 1e-4f).normalized, leaving = path.Derivative(i + 1e-4f).normalized;
                Assert.Greater(Vector3.Dot(arriving, leaving), 0.9999f);
            }

            path.SetMode(HandleMode.Aligned);
            float inLength = path.Anchors[2].In.magnitude;
            path.MoveHandle(2, true, new Vector3(0f, 4f, 1f));
            var moved = path.Anchors[2];
            Assert.AreEqual(-1f, Vector3.Dot(moved.In.normalized, moved.Out.normalized), 1e-5f, "the other handle turned to stay opposite");
            Assert.AreEqual(inLength, moved.In.magnitude, 1e-5f, "and kept its length");

            path.SetMode(HandleMode.Free);
            path.MoveHandle(2, false, new Vector3(3f, 0f, 0f));
            Assert.AreEqual(new Vector3(0f, 4f, 1f), path.Anchors[2].Out, "free handles move alone: a corner");
        }

        [Test]
        public void RotationMinimisingFramesDoNotFlipWhereFrenetDoes()
        {
            // An S-bend in the ground plane: the centre of curvature changes side at the inflection
            var s = Single(Vector3.zero, new Vector3(0, 0, 6), new Vector3(10, 0, 0), new Vector3(10, 0, 6));
            var parameters = new ArcLength(s).EvenlySpaced(0.2f);
            var frames = new List<Frame>();
            PathFrames.RotationMinimising(s, parameters, Vector3.up, frames);
            foreach (var f in frames)
            {
                Assert.AreEqual(1f, f.Normal.y, 1e-4f, "flat curve: the road stays flat");
                Assert.AreEqual(0f, Vector3.Dot(f.Normal, f.Tangent), 1e-4f);
                Assert.AreEqual(1f, f.Binormal.magnitude, 1e-4f);
            }
            var first = PathFrames.Frenet(s, 0.1f);
            var last = PathFrames.Frenet(s, 0.9f);
            Assert.Less(Vector3.Dot(first.Binormal, last.Binormal), -0.99f, "Frenet turns over across the inflection");
        }

        [Test]
        public void ALoopsLeftoverTwistIsSpreadOut()
        {
            // An irregular non-planar loop: carrying a frame round it does not bring it back to itself. (A symmetric
            // saddle would not do: its tangents enclose half the sphere and the twist comes back to zero.)
            var loop = new BezierPath(new[]
            {
                new Vector3(0, 0, 0), new Vector3(10, 0, 0), new Vector3(12, 6, 8), new Vector3(2, 3, 9), new Vector3(-2, 1, 4),
            }, true);
            var parameters = new ArcLength(loop).EvenlySpaced(0.3f);
            var raw = new List<Frame>();
            float twist = PathFrames.RotationMinimising(loop, parameters, Vector3.up, raw, closeLoop: false);
            Assert.Greater(Mathf.Abs(twist), 2f, "this loop has holonomy");

            var spread = new List<Frame>();
            PathFrames.RotationMinimising(loop, parameters, Vector3.up, spread);
            // Turning between neighbours, including back across the seam, stays small and even
            float largest = 0f;
            for (int i = 0; i < spread.Count; i++)
            {
                var a = spread[i];
                var b = spread[(i + 1) % spread.Count];
                // Compare normals after removing the bend of the tangent
                var align = Quaternion.FromToRotation(a.Tangent, b.Tangent);
                largest = Mathf.Max(largest, Vector3.Angle(align * a.Normal, b.Normal));
            }
            Assert.Less(largest, Mathf.Abs(twist) / spread.Count * 3f + 0.5f);
        }
    }
}

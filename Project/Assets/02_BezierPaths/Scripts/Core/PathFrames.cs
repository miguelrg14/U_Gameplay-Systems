// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;

namespace Gameplay.Bezier
{
    public struct Frame
    {
        public Vector3 Position, Tangent, Normal, Binormal;

        public Quaternion Rotation => Quaternion.LookRotation(Tangent, Normal);
    }

    /// <summary>
    ///     Orientation along a path, needed to lay a road or bank a follower. Two ways:
    ///     <list type="bullet">
    ///         <item>Frenet: normal toward the centre of curvature. Undefined on straight parts and flips at an
    ///         inflection, which twists a road over.</item>
    ///         <item>Rotation-minimising (Wang, Jüttler, Zheng and Liu, 2008, "double reflection"): each frame is the
    ///         previous one carried along with the least turning. On a closed path the frame may not come back to
    ///         itself; the leftover angle is spread evenly along the loop.</item>
    ///     </list>
    /// </summary>
    public static class PathFrames
    {
        public static Frame Frenet(BezierPath path, float t)
        {
            Vector3 d1 = path.Derivative(t), d2 = path.SecondDerivative(t);
            var frame = new Frame { Position = path.Point(t), Tangent = d1.normalized };
            Vector3 b = Vector3.Cross(d1, d2);
            if (b.sqrMagnitude < 1e-10f)
            {
                frame.Normal = Vector3.zero; // straight here: no centre of curvature
                frame.Binormal = Vector3.zero;
                return frame;
            }
            frame.Binormal = b.normalized;
            frame.Normal = Vector3.Cross(frame.Binormal, frame.Tangent);
            return frame;
        }

        /// <summary>
        ///     Rotation-minimising frames at the given parameters. <paramref name="up"/> sets the first normal (made
        ///     perpendicular to the tangent). Returns the loop's leftover twist in degrees (0 for an open path), which
        ///     has already been spread out when <paramref name="closeLoop"/> is set
        /// </summary>
        public static float RotationMinimising(BezierPath path, IReadOnlyList<float> parameters, Vector3 up, List<Frame> into, bool closeLoop = true)
        {
            into.Clear();
            if (parameters.Count == 0) return 0f;
            Vector3 x0 = path.Point(parameters[0]);
            Vector3 t0 = path.Derivative(parameters[0]).normalized;
            Vector3 r0 = Vector3.ProjectOnPlane(up, t0);
            if (r0.sqrMagnitude < 1e-8f) r0 = Vector3.ProjectOnPlane(Vector3.right, t0);
            r0.Normalize();
            into.Add(Make(x0, t0, r0));

            int count = parameters.Count + (path.Closed ? 1 : 0);
            Frame first = into[0];
            Frame last = first;
            for (int i = 1; i < count; i++)
            {
                float t = parameters[i % parameters.Count];
                if (path.Closed && i == parameters.Count) t = path.SegmentCount; // the end of the loop, back at the start
                Vector3 x1 = path.Point(t), t1 = path.Derivative(t).normalized;
                // Reflect across the plane bisecting the step, then across the plane that lines the tangents up
                Vector3 v1 = x1 - x0;
                float c1 = Vector3.Dot(v1, v1);
                if (c1 < 1e-12f)
                {
                    last = Make(x1, t1, last.Normal);
                    if (i < parameters.Count) into.Add(last);
                    continue;
                }
                Vector3 rL = last.Normal - 2f / c1 * Vector3.Dot(v1, last.Normal) * v1;
                Vector3 tL = last.Tangent - 2f / c1 * Vector3.Dot(v1, last.Tangent) * v1;
                Vector3 v2 = t1 - tL;
                float c2 = Vector3.Dot(v2, v2);
                Vector3 r1 = c2 < 1e-12f ? rL : rL - 2f / c2 * Vector3.Dot(v2, rL) * v2;
                last = Make(x1, t1, r1.normalized);
                x0 = x1;
                if (i < parameters.Count) into.Add(last);
            }
            if (!path.Closed) return 0f;

            // Leftover twist: the angle from the carried frame back to the first one, about the tangent
            float twist = Vector3.SignedAngle(last.Normal, first.Normal, first.Tangent);
            if (closeLoop)
                for (int i = 1; i < into.Count; i++)
                {
                    var f = into[i];
                    float angle = twist * i / into.Count;
                    var turn = Quaternion.AngleAxis(angle, f.Tangent);
                    into[i] = Make(f.Position, f.Tangent, turn * f.Normal);
                }
            return twist;
        }

        static Frame Make(Vector3 position, Vector3 tangent, Vector3 normal)
        {
            normal = Vector3.ProjectOnPlane(normal, tangent).normalized;
            return new Frame { Position = position, Tangent = tangent, Normal = normal, Binormal = Vector3.Cross(tangent, normal) };
        }
    }
}

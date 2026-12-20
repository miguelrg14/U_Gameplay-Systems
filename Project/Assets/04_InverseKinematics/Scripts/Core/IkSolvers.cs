// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Gameplay.InverseKinematics
{
    /// <summary> A 2D chain of rigid bones from a fixed base: joints[0] is the base, joints[n] the tip </summary>
    public sealed class Chain
    {
        public readonly List<Vector2> Joints = new List<Vector2>();
        public readonly List<float> Lengths = new List<float>();
        /// <summary> Largest bend at each joint, degrees, relative to the bone before it (the first bone to +y); ≥ 180 means free </summary>
        public float AngleLimit = 180f;

        public Chain(Vector2 basePoint, IEnumerable<float> lengths, Vector2 direction)
        {
            direction = direction.normalized;
            Joints.Add(basePoint);
            foreach (float l in lengths)
            {
                Lengths.Add(l);
                Joints.Add(Joints[Joints.Count - 1] + direction * l);
            }
        }

        public Vector2 Base => Joints[0];
        public Vector2 Tip => Joints[Joints.Count - 1];
        public int Bones => Lengths.Count;

        public float Reach
        {
            get
            {
                float sum = 0f;
                foreach (float l in Lengths) sum += l;
                return sum;
            }
        }

        public void CopyFrom(Chain other)
        {
            for (int i = 0; i < Joints.Count; i++) Joints[i] = other.Joints[i];
        }

        /// <summary> Bend at joint i (between bone i−1 and bone i), degrees; joint 0 is measured from +y </summary>
        public float Bend(int bone)
        {
            Vector2 previous = bone == 0 ? Vector2.up : Joints[bone] - Joints[bone - 1];
            return Vector2.SignedAngle(previous, Joints[bone + 1] - Joints[bone]);
        }

        public static Vector2 Rotate(Vector2 v, float degrees)
        {
            float r = degrees * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
            return new Vector2(c * v.x - s * v.y, s * v.x + c * v.y);
        }
    }

    public struct SolveResult
    {
        public int Iterations;
        public float Error;
        public bool Reached;
    }

    /// <summary>
    ///     FABRIK (Aristidou and Lasenby, 2011): drag the tip to the target and pull each joint along the line to the
    ///     next, then pin the base back and push forward the same way. Positions only, no angles; joint limits are
    ///     applied on the forward pass by clamping each bone's direction
    /// </summary>
    public static class Fabrik
    {
        public static SolveResult Solve(Chain chain, Vector2 target, float tolerance = 1e-3f, int maxIterations = 30)
        {
            var j = chain.Joints;
            int n = chain.Bones;
            Vector2 basePoint = j[0];

            // Out of reach: lay the chain straight toward the target (bounded by limits on the next passes)
            if (Vector2.Distance(basePoint, target) >= chain.Reach && chain.AngleLimit >= 180f)
            {
                Vector2 dir = (target - basePoint).normalized;
                for (int i = 1; i <= n; i++) j[i] = j[i - 1] + dir * chain.Lengths[i - 1];
                return new SolveResult { Iterations = 1, Error = Vector2.Distance(j[n], target), Reached = false };
            }

            var result = new SolveResult();
            for (int iteration = 1; iteration <= maxIterations; iteration++)
            {
                result.Iterations = iteration;
                // Backward: tip on the target, each joint pulled toward the one after it
                j[n] = target;
                for (int i = n - 1; i >= 0; i--) j[i] = j[i + 1] + (j[i] - j[i + 1]).normalized * chain.Lengths[i];
                // Forward: base back in place, each joint pulled toward the one before it, bends clamped
                j[0] = basePoint;
                for (int i = 0; i < n; i++)
                {
                    Vector2 dir = (j[i + 1] - j[i]).normalized;
                    if (chain.AngleLimit < 180f)
                    {
                        Vector2 previous = i == 0 ? Vector2.up : (j[i] - j[i - 1]).normalized;
                        float bend = Vector2.SignedAngle(previous, dir);
                        if (Mathf.Abs(bend) > chain.AngleLimit) dir = Chain.Rotate(previous, Mathf.Sign(bend) * chain.AngleLimit);
                    }
                    j[i + 1] = j[i] + dir * chain.Lengths[i];
                }
                result.Error = Vector2.Distance(j[n], target);
                if (result.Error <= tolerance)
                {
                    result.Reached = true;
                    break;
                }
            }
            return result;
        }
    }

    /// <summary>
    ///     Cyclic coordinate descent: from the last joint back to the base, turn each joint so the tip points at the
    ///     target, clamping the bend. Every turn rotates the rest of the chain with it, so lengths never change
    /// </summary>
    public static class Ccd
    {
        public static SolveResult Solve(Chain chain, Vector2 target, float tolerance = 1e-3f, int maxIterations = 30)
        {
            var j = chain.Joints;
            int n = chain.Bones;
            var result = new SolveResult();
            for (int iteration = 1; iteration <= maxIterations; iteration++)
            {
                result.Iterations = iteration;
                for (int i = n - 1; i >= 0; i--)
                {
                    Vector2 toTip = j[n] - j[i], toTarget = target - j[i];
                    if (toTip.sqrMagnitude < 1e-12f || toTarget.sqrMagnitude < 1e-12f) continue;
                    float turn = Vector2.SignedAngle(toTip, toTarget);
                    if (chain.AngleLimit < 180f)
                    {
                        // Keep the bend at this joint inside the limit
                        float bend = chain.Bend(i);
                        float wanted = Mathf.Clamp(bend + turn, -chain.AngleLimit, chain.AngleLimit);
                        turn = wanted - bend;
                    }
                    for (int k = i + 1; k <= n; k++) j[k] = j[i] + Chain.Rotate(j[k] - j[i], turn);
                }
                result.Error = Vector2.Distance(j[n], target);
                if (result.Error <= tolerance)
                {
                    result.Reached = true;
                    break;
                }
            }
            return result;
        }
    }

    /// <summary> Two bones solved exactly with the law of cosines: the knee for a leg, the elbow for an arm </summary>
    public static class TwoBone
    {
        /// <summary>
        ///     Knee position for a root, a target and the two lengths. <paramref name="bendSign"/> picks which side
        ///     the knee goes (+1 to the left of root → target). Returns false when the target is out of reach, in
        ///     which case the leg points straight at it
        /// </summary>
        public static bool Solve(Vector2 root, Vector2 target, float upper, float lower, float bendSign, out Vector2 knee, out Vector2 end)
        {
            Vector2 to = target - root;
            float d = to.magnitude;
            Vector2 dir = d > 1e-6f ? to / d : Vector2.down;
            float max = upper + lower, min = Mathf.Abs(upper - lower);
            bool reachable = d <= max && d >= min;
            d = Mathf.Clamp(d, min + 1e-5f, max - 1e-5f);
            // Angle at the root between the line to the target and the upper bone
            float cos = (upper * upper + d * d - lower * lower) / (2f * upper * d);
            float angle = Mathf.Acos(Mathf.Clamp(cos, -1f, 1f)) * Mathf.Rad2Deg;
            knee = root + Chain.Rotate(dir, angle * Mathf.Sign(bendSign)) * upper;
            end = reachable ? target : root + dir * d;
            if (!reachable) end = knee + (end - knee).normalized * lower;
            return reachable;
        }
    }
}

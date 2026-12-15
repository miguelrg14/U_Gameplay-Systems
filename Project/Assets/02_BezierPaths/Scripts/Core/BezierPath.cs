// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Gameplay.Bezier
{
    public enum HandleMode
    {
        /// <summary> Each handle moves on its own: corners are allowed </summary>
        Free,
        /// <summary> The two handles of an anchor stay on one line (smooth tangent), each keeping its own length </summary>
        Aligned,
        /// <summary> Handles are placed from the neighbouring anchors: smooth curves with no handles to touch </summary>
        Auto,
    }

    [Serializable]
    public struct Anchor
    {
        public Vector3 Position;
        /// <summary> Handle toward the previous anchor, as an offset from <see cref="Position"/> </summary>
        public Vector3 In;
        /// <summary> Handle toward the next anchor, as an offset </summary>
        public Vector3 Out;

        public Anchor(Vector3 position, Vector3 inHandle, Vector3 outHandle)
        {
            Position = position;
            In = inHandle;
            Out = outHandle;
        }
    }

    /// <summary> A chain of cubic Bézier segments through anchors, open or closed </summary>
    public sealed class BezierPath
    {
        public readonly List<Anchor> Anchors = new List<Anchor>();
        public bool Closed;
        public HandleMode Mode = HandleMode.Auto;
        /// <summary> Auto handles reach this fraction of the distance to the neighbouring anchor </summary>
        public float AutoTension = 0.35f;

        /// <summary> Bumped on every change, so caches know to rebuild </summary>
        public int Version { get; private set; }

        public int SegmentCount => Anchors.Count < 2 ? 0 : Closed ? Anchors.Count : Anchors.Count - 1;

        public BezierPath(IEnumerable<Vector3> points, bool closed, HandleMode mode = HandleMode.Auto)
        {
            foreach (var p in points) Anchors.Add(new Anchor(p, Vector3.zero, Vector3.zero));
            Closed = closed;
            Mode = mode;
            AutoSetAll(force: true);
        }

        public void Changed() => Version++;

        public void Segment(int i, out Vector3 p0, out Vector3 p1, out Vector3 p2, out Vector3 p3)
        {
            var a = Anchors[i];
            var b = Anchors[(i + 1) % Anchors.Count];
            p0 = a.Position;
            p1 = a.Position + a.Out;
            p2 = b.Position + b.In;
            p3 = b.Position;
        }

        // ------------------------------------------------------------------ evaluation

        public static Vector3 Point(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float u = 1f - t;
            return u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
        }

        public static Vector3 Derivative(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float u = 1f - t;
            return 3f * u * u * (p1 - p0) + 6f * u * t * (p2 - p1) + 3f * t * t * (p3 - p2);
        }

        public static Vector3 SecondDerivative(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t) =>
            6f * (1f - t) * (p2 - 2f * p1 + p0) + 6f * t * (p3 - 2f * p2 + p1);

        /// <summary> Position at a global parameter: the integer part picks the segment </summary>
        public Vector3 Point(float t)
        {
            Locate(t, out int i, out float local);
            Segment(i, out var a, out var b, out var c, out var d);
            return Point(a, b, c, d, local);
        }

        public Vector3 Derivative(float t)
        {
            Locate(t, out int i, out float local);
            Segment(i, out var a, out var b, out var c, out var d);
            return Derivative(a, b, c, d, local);
        }

        public Vector3 SecondDerivative(float t)
        {
            Locate(t, out int i, out float local);
            Segment(i, out var a, out var b, out var c, out var d);
            return SecondDerivative(a, b, c, d, local);
        }

        /// <summary> Curvature |B′ × B″| / |B′|³, in 1 / metres </summary>
        public float Curvature(float t)
        {
            Vector3 d1 = Derivative(t), d2 = SecondDerivative(t);
            float speed = d1.magnitude;
            return speed < 1e-6f ? 0f : Vector3.Cross(d1, d2).magnitude / (speed * speed * speed);
        }

        public void Locate(float t, out int segment, out float local)
        {
            int n = SegmentCount;
            t = Mathf.Clamp(t, 0f, n);
            segment = Mathf.Min((int)t, n - 1);
            local = t - segment;
        }

        // ------------------------------------------------------------------ editing

        /// <summary> Moves an anchor; its handles move with it, and auto handles nearby are placed again </summary>
        public void MoveAnchor(int i, Vector3 position)
        {
            var a = Anchors[i];
            a.Position = position;
            Anchors[i] = a;
            if (Mode == HandleMode.Auto) AutoSetAround(i);
            Changed();
        }

        /// <summary> Moves one handle (offset from its anchor); in aligned mode the other turns to stay opposite </summary>
        public void MoveHandle(int i, bool outHandle, Vector3 offset)
        {
            if (Mode == HandleMode.Auto) Mode = HandleMode.Aligned; // touching a handle takes it out of auto
            var a = Anchors[i];
            if (outHandle) a.Out = offset;
            else a.In = offset;
            if (Mode == HandleMode.Aligned && offset.sqrMagnitude > 1e-10f)
            {
                Vector3 dir = -offset.normalized;
                if (outHandle) a.In = dir * a.In.magnitude;
                else a.Out = dir * a.Out.magnitude;
            }
            Anchors[i] = a;
            Changed();
        }

        public void AddAnchor(Vector3 position)
        {
            Anchors.Add(new Anchor(position, Vector3.zero, Vector3.zero));
            AutoSetAll(force: Mode == HandleMode.Auto);
            if (Mode != HandleMode.Auto) AutoSet(Anchors.Count - 1);
            if (Mode != HandleMode.Auto && Anchors.Count > 1) AutoSet(Anchors.Count - 2);
            Changed();
        }

        public void RemoveAnchor(int i)
        {
            if (Anchors.Count <= 2) return;
            Anchors.RemoveAt(i);
            if (Mode == HandleMode.Auto) AutoSetAll(force: true);
            Changed();
        }

        public void SetMode(HandleMode mode)
        {
            Mode = mode;
            if (mode == HandleMode.Auto) AutoSetAll(force: true);
            if (mode == HandleMode.Aligned)
                for (int i = 0; i < Anchors.Count; i++)
                {
                    var a = Anchors[i];
                    if (a.Out.sqrMagnitude > 1e-10f) a.In = -a.Out.normalized * a.In.magnitude;
                    Anchors[i] = a;
                }
            Changed();
        }

        public void SetClosed(bool closed)
        {
            Closed = closed;
            AutoSetAll(force: Mode == HandleMode.Auto);
            Changed();
        }

        void AutoSetAround(int i)
        {
            for (int k = i - 1; k <= i + 1; k++)
            {
                int j = Closed ? (k + Anchors.Count) % Anchors.Count : k;
                if (j >= 0 && j < Anchors.Count) AutoSet(j);
            }
        }

        void AutoSetAll(bool force)
        {
            if (!force) return;
            for (int i = 0; i < Anchors.Count; i++) AutoSet(i);
        }

        /// <summary>
        ///     Handle direction: from the previous anchor to the next (the Catmull-Rom tangent); each handle's length is
        ///     a fraction of the distance to its own neighbour, so short and long gaps both stay smooth
        /// </summary>
        void AutoSet(int i)
        {
            int n = Anchors.Count;
            var a = Anchors[i];
            bool hasPrev = Closed || i > 0, hasNext = Closed || i < n - 1;
            Vector3 prev = hasPrev ? Anchors[(i - 1 + n) % n].Position : a.Position;
            Vector3 next = hasNext ? Anchors[(i + 1) % n].Position : a.Position;
            Vector3 direction = next - prev;
            if (direction.sqrMagnitude < 1e-10f) direction = Vector3.forward;
            direction.Normalize();
            a.Out = hasNext ? direction * (Vector3.Distance(a.Position, next) * AutoTension) : Vector3.zero;
            a.In = hasPrev ? -direction * (Vector3.Distance(a.Position, prev) * AutoTension) : Vector3.zero;
            // An open end points its single handle straight at its neighbour
            if (!hasPrev && hasNext) a.Out = (next - a.Position) * AutoTension;
            if (!hasNext && hasPrev) a.In = (prev - a.Position) * AutoTension;
            Anchors[i] = a;
        }
    }
}

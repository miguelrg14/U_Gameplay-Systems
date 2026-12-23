// Miguel Rodríguez Gallego
using UnityEngine;

namespace Gameplay.Parkour
{
    /// <summary> Turns in plain C#, so the core also runs outside the engine </summary>
    public static class Q
    {
        public static Quaternion Axis(Vector3 axis, float degrees) { float a = degrees * Mathf.Deg2Rad * 0.5f; var v = axis.normalized * Mathf.Sin(a); return new Quaternion(v.x, v.y, v.z, Mathf.Cos(a)); }
        public static Quaternion X(float d) => Axis(Vector3.right, d);
        public static Quaternion Y(float d) => Axis(Vector3.up, d);
        public static Quaternion Z(float d) => Axis(Vector3.forward, d);
        /// <summary> Pitch (+ bends forward), yaw, roll </summary>
        public static Quaternion E(Vector3 e) => Y(e.y) * X(e.x) * Z(e.z);
        public static Quaternion Inv(Quaternion q) => new Quaternion(-q.x, -q.y, -q.z, q.w);

        /// <summary> The turn that takes +z to forward and +y as near to up as it can </summary>
        public static Quaternion Look(Vector3 forward, Vector3 up)
        {
            var z = forward.normalized; var x = Vector3.Cross(up, z);
            if (x.sqrMagnitude < 1e-8f) x = Vector3.Cross(Mathf.Abs(z.y) < 0.9f ? Vector3.up : Vector3.forward, z);
            x.Normalize(); var y = Vector3.Cross(z, x);
            float t = x.x + y.y + z.z; Quaternion q;
            if (t > 0f) { float s = Mathf.Sqrt(t + 1f) * 2f; q = new Quaternion((y.z - z.y) / s, (z.x - x.z) / s, (x.y - y.x) / s, 0.25f * s); }
            else if (x.x > y.y && x.x > z.z) { float s = Mathf.Sqrt(1f + x.x - y.y - z.z) * 2f; q = new Quaternion(0.25f * s, (y.x + x.y) / s, (z.x + x.z) / s, (y.z - z.y) / s); }
            else if (y.y > z.z) { float s = Mathf.Sqrt(1f + y.y - x.x - z.z) * 2f; q = new Quaternion((y.x + x.y) / s, 0.25f * s, (z.y + y.z) / s, (z.x - x.z) / s); }
            else { float s = Mathf.Sqrt(1f + z.z - x.x - y.y) * 2f; q = new Quaternion((z.x + x.z) / s, (z.y + y.z) / s, 0.25f * s, (x.y - y.x) / s); }
            return q;
        }

        /// <summary> The turn that takes one pair of directions to another </summary>
        public static Quaternion To(Vector3 dir, Vector3 side, Vector3 toDir, Vector3 toSide) => Look(toDir, toSide) * Inv(Look(dir, side));

        public static Quaternion Between(Vector3 a, Vector3 b)
        {
            a.Normalize(); b.Normalize(); var c = Vector3.Cross(a, b); float d = Vector3.Dot(a, b);
            if (d < -0.9999f) return Axis(Vector3.Cross(a, Mathf.Abs(a.x) < 0.9f ? Vector3.right : Vector3.up), 180f);
            var q = new Quaternion(c.x, c.y, c.z, 1f + d); return Normal(q);
        }

        public static Quaternion Normal(Quaternion q) { float m = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w); return new Quaternion(q.x / m, q.y / m, q.z / m, q.w / m); }
        public static Quaternion Half(Quaternion a, Quaternion b) => Mix(a, b, 0.5f);
        public static Quaternion Mix(Quaternion a, Quaternion b, float t)
        {
            float s = a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w < 0f ? -1f : 1f;
            return Normal(new Quaternion(Mathf.Lerp(a.x, s * b.x, t), Mathf.Lerp(a.y, s * b.y, t), Mathf.Lerp(a.z, s * b.z, t), Mathf.Lerp(a.w, s * b.w, t)));
        }

        /// <summary> A turn as an axis times its angle in radians, the short way </summary>
        public static Vector3 Vector(Quaternion q)
        {
            if (q.w < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w); var v = new Vector3(q.x, q.y, q.z); float s = v.magnitude;
            return s < 1e-6f ? v * 2f : v * (2f * Mathf.Atan2(s, q.w) / s);
        }
        public static Quaternion From(Vector3 v) { float a = v.magnitude; return a < 1e-6f ? Quaternion.identity : Axis(v / a, a * Mathf.Rad2Deg); }
    }
}

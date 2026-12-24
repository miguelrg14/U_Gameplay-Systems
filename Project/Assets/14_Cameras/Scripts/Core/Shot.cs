// Miguel Rodríguez Gallego
using UnityEngine;

namespace Gameplay.Cameras
{
    /// <summary> What a camera proposes: where it stands, where it looks and its lens. Looking is yaw and pitch, so the horizon stays level </summary>
    public struct Shot
    {
        public Vector3 At; public float Yaw, Pitch, Roll, Field;

        public Quaternion Turn => Mathq.Euler(Pitch, Yaw, Roll);
        public Vector3 Forward => Mathq.Ahead(Yaw, Pitch);
        public Vector3 Right { get { float y = Yaw * Mathf.Deg2Rad; return new Vector3(Mathf.Cos(y), 0f, -Mathf.Sin(y)); } }
        public Vector3 Up => Vector3.Cross(Forward, Right);

        /// <summary> Where a point falls on the picture: -1 to 1 each way inside it; z is how far ahead </summary>
        public Vector3 See(Vector3 point, float aspect)
        {
            var d = point - At; float z = Vector3.Dot(d, Forward), t = Mathf.Tan(Field * 0.5f * Mathf.Deg2Rad) * Mathf.Max(z, 1e-4f);
            return new Vector3(Vector3.Dot(d, Right) / (t * aspect), Vector3.Dot(d, Up) / t, z);
        }

        public void LookAt(Vector3 point) { var d = point - At; Yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; Pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg; Roll = 0f; }

        /// <summary> Turns, without tilting, so that a point falls at a given place of the picture </summary>
        public void Place(Vector3 point, float x, float y, float aspect)
        {
            float t = Mathf.Tan(Field * 0.5f * Mathf.Deg2Rad); var c = new Vector3(x * t * aspect, y * t, 1f).normalized; var d = (point - At).normalized;
            float r = Mathf.Sqrt(c.y * c.y + c.z * c.z), phase = Mathf.Atan2(c.z, c.y), pitch = Mathf.Acos(Mathf.Clamp(d.y / r, -1f, 1f)) - phase;
            float z = c.y * Mathf.Sin(pitch) + c.z * Mathf.Cos(pitch);
            Pitch = pitch * Mathf.Rad2Deg; Yaw = (Mathf.Atan2(d.x, d.z) - Mathf.Atan2(c.x, z)) * Mathf.Rad2Deg; Roll = 0f;
        }
    }

    /// <summary> Turns in plain C#, so the core also runs outside the engine </summary>
    public static class Mathq
    {
        public static Vector3 Ahead(float yaw, float pitch)
        {
            float y = yaw * Mathf.Deg2Rad, p = pitch * Mathf.Deg2Rad; return new Vector3(Mathf.Sin(y) * Mathf.Cos(p), -Mathf.Sin(p), Mathf.Cos(y) * Mathf.Cos(p));
        }
        public static Quaternion Axis(Vector3 axis, float degrees) { float a = degrees * Mathf.Deg2Rad * 0.5f; var v = axis * Mathf.Sin(a); return new Quaternion(v.x, v.y, v.z, Mathf.Cos(a)); }
        public static Quaternion Euler(float pitch, float yaw, float roll) => Axis(Vector3.up, yaw) * Axis(Vector3.right, pitch) * Axis(Vector3.forward, roll);
        public static float Yaw(Vector3 way) => Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
        public static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * t * (t * (6f * t - 15f) + 10f); }

        /// <summary>
        ///     How to stand, looking with this yaw and pitch, so that every point is inside the picture: the nearest such place.
        ///     Each point is a ball of the given radius
        /// </summary>
        public static Vector3 Fit(Vector3[] points, int count, float radius, float yaw, float pitch, float field, float aspect, float margin, float least, out float back)
        {
            var f = Ahead(yaw, pitch); float y = yaw * Mathf.Deg2Rad; var right = new Vector3(Mathf.Cos(y), 0f, -Mathf.Sin(y)); var up = Vector3.Cross(f, right);
            var mid = Vector3.zero; for (int i = 0; i < count; i++) mid += points[i]; mid /= count;
            float v = Mathf.Tan(field * 0.5f * Mathf.Deg2Rad) * margin, h = v * aspect;
            // each side of the picture asks: the point furthest past it decides
            float l = float.MinValue, r = float.MinValue, d = float.MinValue, u = float.MinValue;
            float grow = radius * Mathf.Sqrt(1f + h * h), tall = radius * Mathf.Sqrt(1f + v * v);
            for (int i = 0; i < count; i++)
            {
                var p = points[i] - mid; float x = Vector3.Dot(p, right), z = Vector3.Dot(p, up), w = Vector3.Dot(p, f);
                l = Mathf.Max(l, -x - h * w + grow); r = Mathf.Max(r, x - h * w + grow); d = Mathf.Max(d, -z - v * w + tall); u = Mathf.Max(u, z - v * w + tall);
            }
            back = Mathf.Max(least, Mathf.Max((l + r) / (2f * h), (d + u) / (2f * v)));
            return mid - f * back + right * ((r - l) * 0.5f) + up * ((u - d) * 0.5f);
        }
    }
}

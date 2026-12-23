// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;

namespace Gameplay.Portals
{
    /// <summary> An arch that leads to another one. z comes out of it and y goes up it. The other one can be of another size or stand on a wall </summary>
    public sealed class Door
    {
        public const float Slim = 0.56f; static readonly Matrix4x4 Turn = Matrix4x4.Rotate(new Quaternion(0f, 1f, 0f, 0f));

        public string Name; public Vector3 At; public Quaternion Rot; public float High; public Door Other; public bool Turns; public int Hall; public Color Color; public readonly HashSet<int> Hosts = new HashSet<int>();
        public float Wide => High * Slim; public Vector3 Out => Rot * Vector3.forward; public Vector3 Up => Rot * Vector3.up; public float Scale => Other.High / High; public bool Open => Other != null;

        public Vector3 Local(Vector3 p) => Quaternion.Inverse(Rot) * (p - At);
        public Vector3 World(Vector3 p) => At + Rot * p;

        /// <summary> Takes a point in front of this door to where it is seen from the other one </summary>
        public Vector3 Point(Vector3 p) { var q = Local(p) * Scale; return Other.World(new Vector3(-q.x, q.y, -q.z)); }
        public Quaternion Rotation => Other.Rot * new Quaternion(0f, 1f, 0f, 0f) * Quaternion.Inverse(Rot);
        public Matrix4x4 Map => Matrix4x4.TRS(Other.At, Other.Rot, Vector3.one * Scale) * Turn * Matrix4x4.TRS(At, Rot, Vector3.one).inverse;

        /// <summary> Inside the arch, straight at the sides and round at the top </summary>
        public bool Within(float x, float y, float margin = 0f) { float w = Wide * 0.5f, top = High * 0.5f - w; if (y > top) return x * x + (y - top) * (y - top) < (w - margin) * (w - margin); return Mathf.Abs(x) < w - margin && y > -High * 0.5f; }

        /// <summary> The nearest point of the edge of the arch </summary>
        public Vector2 Edge(float x, float y)
        {
            float w = Wide * 0.5f, top = High * 0.5f - w; var foot = new Vector2(Mathf.Clamp(x, -w, w), -High * 0.5f); Vector2 best = foot; float d = ((Vector2)new Vector2(x, y) - foot).sqrMagnitude;
            void Try(Vector2 q) { float e = (new Vector2(x, y) - q).sqrMagnitude; if (e < d) { d = e; best = q; } } Try(new Vector2(x >= 0f ? w : -w, Mathf.Clamp(y, -High * 0.5f, top))); if (y > top) { var r = new Vector2(x, y - top); Try(new Vector2(0f, top) + (r.sqrMagnitude < 1e-8f ? Vector2.up : r.normalized) * w); } return best;
        }

        /// <summary> Whether going from one point to another crosses the arch from the front </summary>
        public bool Crossed(Vector3 from, Vector3 to) { if (!Open) return false; var a = Local(from); var b = Local(to); if (a.z < 0f || b.z >= 0f) return false; float t = a.z / (a.z - b.z); return Within(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t); }
        public static void Join(Door a, Door b) { a.Other = b; b.Other = a; }
    }
}

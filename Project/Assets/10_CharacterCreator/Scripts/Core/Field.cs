// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Gameplay.Characters
{
    /// <summary>
    ///     A shape made of round pieces that melt into each other, given as the distance to its surface (negative inside). Pieces are
    ///     only looked at when close enough to change the answer
    /// </summary>
    public sealed class Field
    {
        struct Piece
        {
            public bool Cone, Cut;
            public Vector3 A, B; // ends of a cone, or centre and radii of an ellipsoid
            public float Ra, Rb, Melt;
            public Vector3 Middle;
            public float Reach;
        }

        readonly List<Piece> list = new List<Piece>();
        Piece[] pieces;

        /// <summary> A limb: from one ball to another </summary>
        public Field Limb(Vector3 a, Vector3 b, float ra, float rb, float melt)
        {
            pieces = null;
            list.Add(new Piece { Cone = true, A = a, B = b, Ra = ra, Rb = rb, Melt = melt, Middle = (a + b) * 0.5f, Reach = (b - a).magnitude * 0.5f + Mathf.Max(ra, rb) });
            return this;
        }

        public Field Egg(Vector3 centre, Vector3 radii, float melt, bool cut = false)
        {
            pieces = null;
            list.Add(new Piece { A = centre, B = radii, Melt = melt, Cut = cut, Middle = centre, Reach = Mathf.Max(radii.x, Mathf.Max(radii.y, radii.z)) });
            return this;
        }

        public Field Cut(Vector3 centre, Vector3 radii, float melt) => Egg(centre, radii, melt, true);

        public static float Join(float a, float b, float melt)
        {
            float h = Mathf.Max(melt - Mathf.Abs(a - b), 0f) / melt;
            return Mathf.Min(a, b) - h * h * melt * 0.25f;
        }

        public static float Less(float a, float b, float melt) => -Join(-a, b, melt);

        public static float Limb(Vector3 p, Vector3 a, Vector3 b, float ra, float rb)
        {
            Vector3 ab = b - a, ap = p - a;
            float t = Mathf.Clamp01(Vector3.Dot(ap, ab) / Mathf.Max(1e-8f, ab.sqrMagnitude));
            return (ap - ab * t).magnitude - Mathf.Lerp(ra, rb, t);
        }

        public static float Egg(Vector3 p, Vector3 c, Vector3 r)
        {
            float x = (p.x - c.x) / r.x, y = (p.y - c.y) / r.y, z = (p.z - c.z) / r.z;
            float k0 = Mathf.Sqrt(x * x + y * y + z * z);
            if (k0 < 1e-4f) return -Mathf.Min(r.x, Mathf.Min(r.y, r.z));
            x /= r.x; y /= r.y; z /= r.z;
            return k0 * (k0 - 1f) / Mathf.Sqrt(x * x + y * y + z * z);
        }

        public float At(Vector3 p)
        {
            float d = 10f;
            var all = pieces ??= list.ToArray();
            for (int i = 0; i < all.Length; i++)
            {
                ref var s = ref all[i];
                float x = p.x - s.Middle.x, y = p.y - s.Middle.y, z = p.z - s.Middle.z, reach = (s.Cut ? s.Melt - d : d + s.Melt) + s.Reach;
                if (reach < 0f || x * x + y * y + z * z > reach * reach) continue;
                float e = s.Cone ? Limb(p, s.A, s.B, s.Ra, s.Rb) : Egg(p, s.A, s.B);
                d = s.Cut ? Less(d, e, s.Melt) : Join(d, e, s.Melt);
            }
            return d;
        }
    }
}

// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;

namespace Gameplay.Cameras
{
    /// <summary> Triangles being gathered: rounded blocks, eggs, tubes and flat tiles. Alpha of a colour is what shines by itself </summary>
    public sealed class Pile
    {
        public readonly List<Vector3> Points = new List<Vector3>(), Normals = new List<Vector3>();
        public readonly List<Color> Colours = new List<Color>(); public readonly List<int> Faces = new List<int>();

        public int Point(Vector3 p, Vector3 n, Color c) { Points.Add(p); Normals.Add(n); Colours.Add(c); return Points.Count - 1; }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Color colour)
        {
            int k = Point(a, n, colour); Point(b, n, colour); Point(c, n, colour); Point(d, n, colour);
            Faces.Add(k); Faces.Add(k + 1); Faces.Add(k + 2); Faces.Add(k); Faces.Add(k + 2); Faces.Add(k + 3);
        }

        static float Power(float v, float e) => Mathf.Sign(v) * Mathf.Pow(Mathf.Abs(v), e);

        /// <summary> A superellipsoid: round 1 is an egg, towards 0 a block with soft edges. Taper narrows it downwards </summary>
        public void Egg(Vector3 at, Vector3 half, Color colour, float round = 1f, Quaternion? turn = null, int sides = 16, int rings = 10, float taper = 0f)
        {
            var q = turn ?? Quaternion.identity; int k = Points.Count;
            for (int j = 0; j <= rings; j++)
            {
                float v = -Mathf.PI * 0.5f + Mathf.PI * j / rings, cv = Mathf.Cos(v), sv = Mathf.Sin(v);
                for (int i = 0; i <= sides; i++)
                {
                    float u = Mathf.PI * 2f * i / sides, cu = Mathf.Cos(u), su = Mathf.Sin(u);
                    var p = new Vector3(Power(cv, round) * Power(cu, round), Power(sv, round), Power(cv, round) * Power(su, round));
                    var n = new Vector3(Power(cv, 2f - round) * Power(cu, 2f - round) / half.x, Power(sv, 2f - round) / half.y, Power(cv, 2f - round) * Power(su, 2f - round) / half.z);
                    if (j == 0 || j == rings) n = new Vector3(0f, Mathf.Sign(sv), 0f);
                    float narrow = 1f - taper * (0.5f - 0.5f * p.y);
                    Point(at + q * new Vector3(p.x * half.x * narrow, p.y * half.y, p.z * half.z * narrow), q * n.normalized, colour);
                }
            }
            for (int j = 0; j < rings; j++)
                for (int i = 0; i < sides; i++)
                {
                    int a = k + j * (sides + 1) + i, b = a + sides + 1;
                    Faces.Add(a); Faces.Add(b); Faces.Add(a + 1); Faces.Add(a + 1); Faces.Add(b); Faces.Add(b + 1);
                }
        }

        /// <summary> A rounded tube from a to b that goes from one thickness to another </summary>
        public void Tube(Vector3 a, Vector3 b, float thickA, float thickB, Color colour, int sides = 10)
        {
            var d = b - a; float length = d.magnitude; if (length < 1e-5f) return;
            var turn = Quaternion.FromToRotation(Vector3.up, d / length); int k = Points.Count; const int Cap = 3;
            int rings = Cap * 2 + 1;
            for (int j = 0; j <= rings; j++)
            {
                bool top = j > Cap; float angle = top ? (j - Cap - 1) * Mathf.PI * 0.5f / Cap : -Mathf.PI * 0.5f + j * Mathf.PI * 0.5f / Cap;
                float thick = top ? thickB : thickA, y = (top ? length : 0f) + Mathf.Sin(angle) * thick;
                for (int i = 0; i <= sides; i++)
                {
                    float u = Mathf.PI * 2f * i / sides; var n = new Vector3(Mathf.Cos(u) * Mathf.Cos(angle), Mathf.Sin(angle), Mathf.Sin(u) * Mathf.Cos(angle));
                    Point(a + turn * new Vector3(n.x * thick, y, n.z * thick), turn * n, colour);
                }
            }
            for (int j = 0; j < rings; j++)
                for (int i = 0; i < sides; i++)
                {
                    int p = k + j * (sides + 1) + i, q = p + sides + 1;
                    Faces.Add(p); Faces.Add(q); Faces.Add(p + 1); Faces.Add(p + 1); Faces.Add(q); Faces.Add(q + 1);
                }
        }

        public Mesh Mesh(string name)
        {
            var m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, hideFlags = HideFlags.DontSave };
            m.SetVertices(Points); m.SetNormals(Normals); m.SetColors(Colours); m.SetTriangles(Faces, 0); return m;
        }
    }
}

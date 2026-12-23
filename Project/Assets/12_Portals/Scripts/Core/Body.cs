// Miguel Rodríguez Gallego
using UnityEngine;

namespace Gameplay.Portals
{
    /// <summary> Somebody or a ball: a few spheres hanging from one point, which is the one that has to go through a door. It carries its own size and its own down </summary>
    public sealed class Body
    {
        public const float Dt = 1f / 120f, Gravity = 13f, Smallest = 1f / 40f, Biggest = 1.5f; const float Fastest = 32f;
        public Vector3 At, Speed, Up = Vector3.up; public float Size = 1f; public bool Ball; public Color Color; public Quaternion Rot = Quaternion.identity; public bool Grounded; public int Crossings; public Door Last;
        readonly House house; float[] down, wide; public float Radius => (Ball ? 0.17f : 0.3f) * Size; public const float Eye = 1.6f;

        public Body(House house, bool ball) { this.house = house; Ball = ball; if (ball) { down = new[] { 0f }; wide = new[] { 0.17f }; } else { down = new[] { 0.02f, 0.5f, 0.95f, 1.3f }; wide = new[] { 0.2f, 0.28f, 0.3f, 0.3f }; } }

        /// <summary> A door that would leave it too small or too big is a wall </summary>
        bool Fits(Door d) => d.Open && Size * d.Scale > Smallest && Size * d.Scale < Biggest;

        /// <summary> Moves it one step. Says which door it has gone through, if any </summary>
        public Door Step(Vector3 want, bool jump)
        {
            if (!Ball)
            {
                var flat = Speed - Up * Vector3.Dot(Speed, Up); var goal = want * (4.6f * Size); float grip = Grounded ? 12f : want.sqrMagnitude > 0.01f && Vector3.Dot(flat, want.normalized) < goal.magnitude ? 2.2f : 0f; Speed += (goal - flat) * Mathf.Min(1f, grip * Dt); if (jump && Grounded) { Speed += Up * (5.1f * Size - Vector3.Dot(Speed, Up)); Grounded = false; }
            }
            Speed -= Up * (Gravity * Size * Dt); float most = Fastest * Mathf.Max(Size, 0.05f); if (Speed.sqrMagnitude > most * most) Speed = Speed.normalized * most;
            var from = At; At += Speed * Dt; Door crossed = null; foreach (var d in house.Doors) if (Fits(d) && d.Crossed(from, At)) { crossed = d; break; } if (crossed != null) Go(crossed);
            Grounded = false; for (int k = 0; k < 4; k++) if (!Push()) break; return crossed;
        }

        void Go(Door d) { At = d.Point(At); var r = d.Rotation; Speed = r * Speed * d.Scale; Rot = r * Rot; Size *= d.Scale; if (d.Turns) Up = Snap(r * Up); Crossings++; Last = d; }
        static Vector3 Snap(Vector3 v) => new Vector3(Mathf.Round(v.x), Mathf.Round(v.y), Mathf.Round(v.z)).normalized;

        bool Push()
        {
            bool any = false;
            for (int s = 0; s < down.Length; s++)
            {
                var c = At - Up * (down[s] * Size); float r = wide[s] * Size; Door hole = null; Vector3 q = default;
                foreach (var d in house.Doors)
                {
                    if (!Fits(d) || (d.At - c).sqrMagnitude > (d.High + r + 1.8f * Size) * (d.High + r + 1.8f * Size)) continue; var l = d.Local(c); if (l.z > r || !d.Within(l.x, l.y) || d.Local(At).z < -0.001f) continue;
                    hole = d; q = l; break;
                }
                for (int i = 0; i < house.Blocks.Count; i++)
                {
                    if (hole != null && hole.Hosts.Contains(i)) continue; var b = house.Blocks[i]; var near = new Vector3(Mathf.Clamp(c.x, b.Min.x, b.Max.x), Mathf.Clamp(c.y, b.Min.y, b.Max.y), Mathf.Clamp(c.z, b.Min.z, b.Max.z)); var away = c - near; float m = away.sqrMagnitude; if (m >= r * r) continue;
                    if (hole != null && q.z < 0f) continue; // what is behind the plane of a door is somewhere else
                    Vector3 n; float deep; if (m > 1e-12f) { m = Mathf.Sqrt(m); n = away / m; deep = r - m; } else { n = Vector3.up; deep = 1e9f; for (int k = 0; k < 3; k++) { float lo = c[k] - b.Min[k], hi = b.Max[k] - c[k]; if (lo < deep) { deep = lo; n = Vector3.zero; n[k] = -1f; } if (hi < deep) { deep = hi; n = Vector3.zero; n[k] = 1f; } } deep += r; }
                    Hit(n, deep); c += n * deep; any = true;
                }
                if (hole == null) continue;
                // The wall around the opening: its nearest point is on the edge of the arch
                q = hole.Local(c); var e = hole.Edge(q.x, q.y); var gap = new Vector3(q.x - e.x, q.y - e.y, Mathf.Max(0f, q.z)); float g = gap.magnitude; if (g >= r || g < 1e-6f) continue; float half = hole.Wide * 0.5f; if (half < r) continue; Hit(hole.Rot * (gap / g), r - g); any = true;
            }
            return any;
        }

        void Hit(Vector3 n, float deep)
        {
            At += n * deep; float into = Vector3.Dot(Speed, n); if (Vector3.Dot(n, Up) > 0.6f) Grounded = true; if (into >= 0f) return;
            float back = Ball && into < -0.6f * Size ? 0.62f : 0f; Speed -= n * (into * (1f + back)); if (Ball) { var along = Speed - n * Vector3.Dot(Speed, n); Speed -= along * Mathf.Min(1f, 0.6f * Dt); Rot = Quaternion.AngleAxis(Vector3.Dot(along, along) < 1e-8f ? 0f : along.magnitude * Dt / Radius * Mathf.Rad2Deg, Vector3.Cross(n, along).normalized) * Rot; }
        }

        /// <summary> Two balls, or a ball and the feet of somebody </summary>
        public static void Bump(Body a, Body b)
        {
            for (int i = 0; i < a.down.Length; i++) for (int j = 0; j < b.down.Length; j++) { var p = a.At - a.Up * (a.down[i] * a.Size); var q = b.At - b.Up * (b.down[j] * b.Size); float r = a.wide[i] * a.Size + b.wide[j] * b.Size; var d = p - q; float m = d.magnitude; if (m >= r || m < 1e-6f) continue; d /= m; float A = a.Size * a.Size * a.Size * (a.Ball ? 1f : 12f), B = b.Size * b.Size * b.Size * (b.Ball ? 1f : 12f), s = A + B; a.At += d * ((r - m) * B / s); b.At -= d * ((r - m) * A / s); float v = Vector3.Dot(a.Speed - b.Speed, d); if (v < 0f) { a.Speed -= d * (v * 1.5f * B / s); b.Speed += d * (v * 1.5f * A / s); } }
        }
    }
}

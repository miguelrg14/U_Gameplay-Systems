// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;

namespace Gameplay.Parkour
{
    /// <summary> Everything small that moves, in one mesh built again each frame: ropes, gulls, dust, falling leaves and puffs off the stone </summary>
    public sealed class Air
    {
        struct Gull { public Vector3 Perch, At, Speed, Centre; public float Radius, Phase, Wait; public bool Up; }
        struct Puff { public Vector3 At, Speed; public float Life, Size; }

        readonly List<Vector3> points = new List<Vector3>(), normals = new List<Vector3>(); readonly List<Color32> colours = new List<Color32>(); readonly List<int> faces = new List<int>(); readonly List<Vector2> uv = new List<Vector2>();
        readonly Mesh mesh; readonly Gull[] gulls = new Gull[30]; readonly Puff[] puffs = new Puff[160]; int next; readonly System.Random random = new System.Random(9); float time;
        static readonly Color Feather = new Color(0.62f, 0.60f, 0.58f), Tip = new Color(0.06f, 0.055f, 0.06f), Dust = new Color(0.42f, 0.33f, 0.22f), Mote = new Color(0.8f, 0.6f, 0.34f),
            Dead = new Color(0.36f, 0.16f, 0.035f), Hemp = new Color(0.22f, 0.14f, 0.065f);

        float R(float a, float b) => a + (float)random.NextDouble() * (b - a);

        public Air(Transform parent, Material material, bool birds)
        {
            mesh = new Mesh { name = "Air" }; mesh.MarkDynamic();
            var go = new GameObject("Air"); go.transform.SetParent(parent, false); go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = material; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            for (int i = 0; i < gulls.Length; i++)
            {
                var g = new Gull { Centre = new Vector3(R(0f, 80f), R(16f, 34f), R(-34f, -14f)), Radius = R(5f, 16f), Phase = R(0f, 6.28f), Up = !birds || i >= 20 };
                g.Perch = i < 7 ? new Vector3(R(8.6f, 10.9f), 1.9f, R(-4.9f, -4.3f)) : i < 13 ? new Vector3(R(43.2f, 46.4f), 10f, R(-7.9f, -7.2f)) : new Vector3(R(73.6f, 78.4f), 25.8f, R(-1.9f, -1.2f));
                g.At = g.Up ? g.Centre + new Vector3(g.Radius, 0f, 0f) : g.Perch; gulls[i] = g;
            }
        }

        /// <summary> A burst of grit off the stone </summary>
        public void Burst(Vector3 at, int count, float spread)
        {
            for (int i = 0; i < count; i++)
            {
                var d = new Vector3(R(-1f, 1f), R(-0.2f, 0.8f), R(-1f, 1f));
                puffs[next] = new Puff { At = at + d * spread * 0.4f, Speed = d * spread * 2.2f, Life = R(0.4f, 1f), Size = R(0.012f, 0.035f) }; next = (next + 1) % puffs.Length;
            }
        }

        void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 n, Color colour)
        {
            int k = points.Count; points.Add(a); points.Add(b); points.Add(c); Color32 q = colour; q.a = 255;
            for (int i = 0; i < 3; i++) { normals.Add(n); colours.Add(q); uv.Add(Vector2.zero); faces.Add(k + i); }
        }

        void Fleck(Vector3 p, float size, float turn, Vector3 face, Color colour)
        {
            var right = Vector3.Cross(Vector3.up, face).normalized; var up = Vector3.Cross(face, right);
            var a = (right * Mathf.Cos(turn) + up * Mathf.Sin(turn)) * size; var b = (up * Mathf.Cos(turn) - right * Mathf.Sin(turn)) * size;
            Tri(p - a, p + b, p + a, face, colour); Tri(p - a, p + a, p - b, face, colour);
        }

        public void Step(Transform eye, Vector3 hero, IReadOnlyList<Rope> ropes, bool startle, float dt)
        {
            time += dt; points.Clear(); normals.Clear(); colours.Clear(); faces.Clear(); uv.Clear();
            var at = eye.position; var back = -eye.forward;
            // Ropes: six-sided tubes along their links
            foreach (var r in ropes)
                for (int i = 1; i < r.Points.Length; i++)
                {
                    Vector3 a = r.Points[i - 1], b = r.Points[i], d = (b - a).normalized, u = Vector3.Cross(d, Vector3.forward).normalized * 0.024f, v = Vector3.Cross(d, u);
                    for (int j = 0; j < 5; j++)
                    {
                        float t = j * 1.2566f, s = t + 1.2566f; var n = u * Mathf.Cos(t) + v * Mathf.Sin(t); var m = u * Mathf.Cos(s) + v * Mathf.Sin(s);
                        Tri(a + n, b + n, b + m, n.normalized, Hemp * (i % 2 == 0 ? 1.15f : 0.85f)); Tri(a + n, b + m, a + m, m.normalized, Hemp * (i % 2 == 0 ? 1.15f : 0.85f));
                    }
                }
            for (int i = 0; i < gulls.Length; i++)
            {
                var g = gulls[i];
                if (!g.Up && (startle || (hero - g.Perch).sqrMagnitude < 70f)) { g.Up = true; g.Wait = R(0f, 0.6f); g.Speed = new Vector3(R(-1.5f, 1.5f), R(2.5f, 4f), R(-5f, -2.5f)); g.Phase = R(0f, 6.28f); }
                float flap = 0f; var head = new Vector3(-1f, 0f, -0.3f).normalized;
                if (g.Up)
                {
                    if (g.Wait > 0f) g.Wait -= dt;
                    else
                    {
                        float angle = time * 6f / g.Radius + g.Phase;
                        var want = g.Centre + new Vector3(Mathf.Cos(angle) * g.Radius, Mathf.Sin(angle * 2.3f) * 1.2f, Mathf.Sin(angle) * g.Radius);
                        g.Speed = Vector3.ClampMagnitude(g.Speed + (want - g.At) * (0.5f * dt), 9f); g.Speed *= 1f - 0.12f * dt; g.At += g.Speed * dt;
                    }
                    if (g.Speed.sqrMagnitude > 0.1f) head = g.Speed.normalized;
                    flap = Mathf.Sin(time * (g.Speed.y > 0.6f ? 16f : 6f) + g.Phase * 7f) * (g.Speed.y > 0.6f ? 0.9f : 0.45f);
                }
                gulls[i] = g;
                // one that flies into the lens is only a white slab: left out
                if (g.Up && (g.At - at).sqrMagnitude < 25f) continue;
                var p = g.At + Vector3.up * (g.Up ? 0f : 0.1f); var side = Vector3.Cross(Vector3.up, head).normalized;
                Tri(p + head * 0.2f, p + side * 0.06f, p - head * 0.22f, Vector3.up, Feather); Tri(p + head * 0.2f, p - head * 0.22f, p - side * 0.06f, Vector3.up, Feather);
                Tri(p + head * 0.2f, p + Vector3.up * 0.07f, p - head * 0.22f, side, Feather);
                for (int s = -1; s <= 1; s += 2)
                {
                    var o = side * (s * (g.Up ? 1f : 0.14f)); var lift = Vector3.up * (g.Up ? flap : 0.04f);
                    var mid = p + o * 0.34f + lift * 0.18f; var end = p + o * 0.68f + lift * 0.26f - head * 0.14f;
                    Tri(p + head * 0.09f, mid + head * 0.05f, p - head * 0.1f, Vector3.up, Feather); Tri(p - head * 0.1f, mid + head * 0.05f, mid - head * 0.1f, Vector3.up, Feather);
                    Tri(mid + head * 0.05f, end, mid - head * 0.1f, Vector3.up, Tip);
                }
            }
            // Motes in the low sun, and dry leaves coming down, both kept in a box that goes with the camera
            var centre = at + eye.forward * 7f;
            for (int i = 0; i < 150; i++)
            {
                bool leaf = i < 26; float fall = leaf ? 0.55f : 0.05f;
                var p = new Vector3(Masonry.Hash(i, 1f, 0f) * 14f + time * (leaf ? 0.7f : 0.15f) + Mathf.Sin(time * 0.6f + i) * 0.4f, Masonry.Hash(i, 2f, 0f) * 8f - time * fall * (0.7f + 0.6f * Masonry.Hash(i, 4f, 0f)), Masonry.Hash(i, 3f, 0f) * 14f + Mathf.Cos(time * 0.5f + i * 2f) * 0.4f);
                p.x = centre.x - 7f + Mathf.Repeat(p.x - centre.x, 14f); p.y = centre.y - 4f + Mathf.Repeat(p.y - centre.y, 8f); p.z = centre.z - 7f + Mathf.Repeat(p.z - centre.z, 14f);
                if ((p - at).sqrMagnitude < 2f) continue;
                Fleck(p, leaf ? 0.035f : 0.006f, time * (leaf ? 2.5f : 0.4f) + i, leaf ? (back + Vector3.up * Mathf.Sin(time * 2f + i)).normalized : back, leaf ? Dead : Mote);
            }
            for (int i = 0; i < puffs.Length; i++)
            {
                var p = puffs[i]; if (p.Life <= 0f) continue;
                p.Life -= dt; p.Speed *= 1f - 3f * dt; p.Speed.y -= 2.4f * dt; p.At += p.Speed * dt; puffs[i] = p;
                Fleck(p.At, p.Size * Mathf.Clamp01(p.Life * 2.5f), i, back, Dust);
            }
            mesh.Clear(); mesh.SetVertices(points); mesh.SetNormals(normals); mesh.SetColors(colours); mesh.SetUVs(0, uv); mesh.SetTriangles(faces, 0);
            mesh.bounds = new Bounds(centre, Vector3.one * 2000f);
        }

        public void Dispose() => Object.Destroy(mesh);
    }
}

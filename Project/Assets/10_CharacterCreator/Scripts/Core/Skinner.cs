// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Gameplay.Characters
{
    public sealed class Patch
    {
        public readonly List<Vector3> Points = new List<Vector3>();
        public readonly List<Vector3> Normals = new List<Vector3>();
        public readonly List<int> Triangles = new List<int>();
        /// <summary> Where the same point is on the other side, if that is the one worked out; itself otherwise </summary>
        public readonly List<int> Twin = new List<int>();
        public int Asked;
    }

    /// <summary>
    ///     Turns a distance into triangles (surface nets): one point in each cell the surface crosses, at the mean of its crossings.
    ///     Both sides of a body are the same, so only one is worked out; whole blocks far from the surface are skipped
    /// </summary>
    public static class Skinner
    {
        const int Block = 4;

        public static Patch Cover(Func<Vector3, float> field, Bounds box, float cell)
        {
            var patch = new Patch();
            int half = Mathf.CeilToInt(box.extents.x / cell) + 1, nx = half * 2 + 1;
            int ny = Mathf.CeilToInt(box.size.y / cell) + 3, nz = Mathf.CeilToInt(box.size.z / cell) + 3;
            Vector3 origin = new Vector3(-half * cell, box.min.y - cell, box.min.z - cell);
            var f = new float[nx * ny * nz];
            float reach = Block * cell * 0.87f * 1.5f + cell;
            for (int bz = 0; bz < nz; bz += Block)
                for (int by = 0; by < ny; by += Block)
                    for (int bx = half; bx < nx; bx += Block)
                    {
                        float middle = (Block - 1) * 0.5f;
                        float at = field(origin + new Vector3(bx + middle, by + middle, bz + middle) * cell);
                        patch.Asked++;
                        bool near = Mathf.Abs(at) < reach;
                        for (int z = bz; z < Math.Min(nz, bz + Block); z++)
                            for (int y = by; y < Math.Min(ny, by + Block); y++)
                                for (int x = bx; x < Math.Min(nx, bx + Block); x++)
                                {
                                    float v = near ? field(origin + new Vector3(x, y, z) * cell) : at;
                                    if (near) patch.Asked++;
                                    f[x + nx * (y + ny * z)] = v;
                                    f[2 * half - x + nx * (y + ny * z)] = v;
                                }
                    }

            var index = new int[f.Length];
            var cells = new List<int>();
            for (int z = 0; z < nz - 1; z++)
                for (int y = 0; y < ny - 1; y++)
                    for (int x = 0; x < nx - 1; x++)
                    {
                        int i = x + nx * (y + ny * z), mask = 0;
                        for (int c = 0; c < 8; c++) if (f[Corner(i, c, nx, ny)] < 0f) mask |= 1 << c;
                        index[i] = -1;
                        if (mask == 0 || mask == 255) continue;
                        Vector3 sum = Vector3.zero;
                        int crossings = 0;
                        for (int e = 0; e < 12; e++)
                        {
                            int a = EdgeA[e], b = EdgeB[e];
                            if ((mask >> a & 1) == (mask >> b & 1)) continue;
                            float fa = f[Corner(i, a, nx, ny)], fb = f[Corner(i, b, nx, ny)];
                            sum += Vector3.Lerp(Offset(a), Offset(b), fa / (fa - fb));
                            crossings++;
                        }
                        index[i] = patch.Points.Count;
                        cells.Add(x < half ? i - x + 2 * half - 1 - x : i);
                        patch.Points.Add(origin + (new Vector3(x, y, z) + sum / crossings) * cell);
                    }

            // A face across each edge of the grid that goes in or out
            for (int z = 1; z < nz - 1; z++)
                for (int y = 1; y < ny - 1; y++)
                    for (int x = 1; x < nx - 1; x++)
                    {
                        int i = x + nx * (y + ny * z);
                        bool inside = f[i] < 0f;
                        if (inside != f[i + 1] < 0f) Face(patch, index, i, nx, nx * ny, inside);
                        if (inside != f[i + nx] < 0f) Face(patch, index, i, nx * ny, 1, inside);
                        if (inside != f[i + nx * ny] < 0f) Face(patch, index, i, 1, nx, inside);
                    }

            foreach (int i in cells) patch.Twin.Add(index[i]);
            float h = cell * 0.5f;
            for (int i = 0; i < patch.Points.Count; i++)
            {
                patch.Normals.Add(Vector3.zero);
                if (patch.Twin[i] != i) continue;
                var p = patch.Points[i];
                // Four questions are enough for a slope, at the corners of a tetrahedron
                float a = field(p + new Vector3(h, -h, -h)), b = field(p + new Vector3(-h, -h, h)), c = field(p + new Vector3(-h, h, -h)), d = field(p + new Vector3(h, h, h));
                var n = new Vector3(a - b - c + d, c - a - b + d, b - a - c + d);
                patch.Normals[i] = n.sqrMagnitude > 1e-14f ? n.normalized : Vector3.up;
            }
            for (int i = 0; i < patch.Points.Count; i++)
            {
                var n = patch.Normals[patch.Twin[i]];
                if (patch.Twin[i] != i) patch.Normals[i] = new Vector3(-n.x, n.y, n.z);
            }
            return patch;
        }

        static void Face(Patch patch, int[] index, int i, int u, int v, bool inside)
        {
            int a = index[i], b = index[i - u], c = index[i - u - v], d = index[i - v];
            if (a < 0 || b < 0 || c < 0 || d < 0) return;
            if (!inside) (b, d) = (d, b);
            patch.Triangles.Add(a); patch.Triangles.Add(b); patch.Triangles.Add(c);
            patch.Triangles.Add(a); patch.Triangles.Add(c); patch.Triangles.Add(d);
        }

        static int Corner(int i, int c, int nx, int ny) => i + (c & 1) + nx * (c >> 1 & 1) + nx * ny * (c >> 2 & 1);
        static Vector3 Offset(int c) => new Vector3(c & 1, c >> 1 & 1, c >> 2 & 1);
        static readonly int[] EdgeA = { 0, 2, 4, 6, 0, 1, 4, 5, 0, 1, 2, 3 };
        static readonly int[] EdgeB = { 1, 3, 5, 7, 2, 3, 6, 7, 4, 5, 6, 7 };
    }
}

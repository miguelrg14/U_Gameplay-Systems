// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Gameplay.Portals
{
    /// <summary>
    ///     Draws what is seen, and through each door what is seen from the other one, and so on. All in one picture: the stencil
    ///     counts the doors crossed at each pixel, so nothing is drawn twice and there is no loss of sharpness however deep it goes.
    /// </summary>
    public sealed class Eyes : IDisposable
    {
        public const int Deepest = 14; const int Most = 48;
        struct Item { public Mesh Mesh; public Matrix4x4 At; public Color Ink; public float Glow; public Vector4 Slice; public bool Self; }

        public int Depth = 8; public bool Tinted, Cutting = true; public int Views { get; private set; } public int Draws { get; private set; } public RenderTexture Picture { get; private set; }
        readonly House house; readonly Bake bake; readonly CommandBuffer cmd = new CommandBuffer { name = "Doors" }; readonly Material[] stuff = new Material[Deepest + 2]; readonly Material show; readonly List<Item>[] items; readonly List<Vector4>[] dark; readonly Mesh frame, hole, quad; readonly MaterialPropertyBlock block = new MaterialPropertyBlock(); Matrix4x4 lens; readonly Vector4[] a = new Vector4[8], b = new Vector4[8], c = new Vector4[8], lamps = new Vector4[8], shade = new Vector4[12]; float size;

        static readonly Color[] Levels = { Color.white, new Color(1f, 0.6f, 0.6f), new Color(1f, 0.85f, 0.45f), new Color(0.6f, 1f, 0.55f), new Color(0.45f, 0.95f, 1f), new Color(0.6f, 0.65f, 1f), new Color(1f, 0.6f, 1f) };

        public Eyes(House house, Bake bake)
        {
            this.house = house; this.bake = bake; var shader = Resources.Load<Shader>("Portals"); for (int i = 0; i < stuff.Length; i++) { stuff[i] = new Material(shader) { hideFlags = HideFlags.HideAndDontSave }; stuff[i].SetFloat("_Level", i); } show = new Material(Resources.Load<Shader>("Portals-Show")) { hideFlags = HideFlags.HideAndDontSave };
            items = new List<Item>[house.Halls.Count]; dark = new List<Vector4>[items.Length]; for (int i = 0; i < items.Length; i++) { items[i] = new List<Item>(); dark[i] = new List<Vector4>(); } frame = Frame(); hole = Hole(); quad = new Mesh { hideFlags = HideFlags.HideAndDontSave, vertices = new[] { Vector3.zero, Vector3.right, new Vector3(1f, 1f), Vector3.up }, triangles = new[] { 0, 1, 2, 0, 2, 3 }, bounds = new Bounds(Vector3.zero, Vector3.one * 1e6f) };
        }

        public void Dispose() { cmd.Release(); foreach (var m in stuff) UnityEngine.Object.Destroy(m); UnityEngine.Object.Destroy(show); UnityEngine.Object.Destroy(frame); UnityEngine.Object.Destroy(hole); UnityEngine.Object.Destroy(quad); if (Picture != null) { Picture.Release(); UnityEngine.Object.Destroy(Picture); } }

        // ───────────────────────────── What there is this frame ─────────────────────────────

        public void Begin() { foreach (var l in items) l.Clear(); foreach (var l in dark) l.Clear(); }

        /// <summary> Something that moves. If it is halfway through a door it is cut in two, one part on each side </summary>
        public void Add(int hall, Mesh mesh, Matrix4x4 at, Color ink, float glow, Door through, bool self)
        {
            if (hall < 0) return; var slice = new Vector4(0f, 0f, 0f, 1f); if (through != null) { slice = Plane(through); items[through.Other.Hall].Add(new Item { Mesh = mesh, At = through.Map * at, Ink = ink, Glow = glow, Slice = Plane(through.Other), Self = self }); } items[hall].Add(new Item { Mesh = mesh, At = at, Ink = ink, Glow = glow, Slice = slice, Self = self });
        }
        public void Shade(int hall, Vector3 at, float r) { if (hall >= 0) dark[hall].Add(new Vector4(at.x, at.y, at.z, r)); }
        static Vector4 Plane(Door d) { var n = d.Out; return new Vector4(n.x, n.y, n.z, -Vector3.Dot(n, d.At) + 0.0005f * d.High); }

        // ───────────────────────────── Looking ─────────────────────────────

        public void Look(Camera cam, Vector3 eye, Quaternion rot, float size, int hall, Matrix4x4 lens)
        {
            this.lens = lens; this.size = size; int w = Mathf.Max(8, Screen.width), h = Mathf.Max(8, Screen.height); if (Picture == null || Picture.width != w || Picture.height != h) { if (Picture != null) { Picture.Release(); UnityEngine.Object.Destroy(Picture); } Picture = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4, hideFlags = HideFlags.HideAndDontSave }; Picture.Create(); show.SetTexture("_Screen", Picture); }
            cmd.Clear(); cmd.SetRenderTarget(Picture); cmd.ClearRenderTarget(RTClearFlags.All, Color.black, 1f, 0); cmd.SetGlobalTexture("_Baked", bake.Light); cmd.SetGlobalFloat("_Air", 0.006f); Views = Draws = 0; if (hall >= 0) See(Matrix4x4.TRS(eye, rot, new Vector3(1f, 1f, -1f)).inverse, eye, 1f, hall, 0, new Vector4(0f, 0f, 0f, 1f), new Rect(-1f, -1f, 2f, 2f), null); Graphics.ExecuteCommandBuffer(cmd); Graphics.DrawMesh(quad, Matrix4x4.identity, show, 0, cam, 0, null, false, false);
        }

        void See(Matrix4x4 view, Vector3 eye, float grown, int hall, int level, Vector4 cut, Rect seen, Door from)
        {
            Views++; var H = house.Halls[hall]; Settle(view, eye, grown, hall, level, cut); var m = stuff[level]; block.Clear(); block.SetVector("_Slice", new Vector4(0f, 0f, 0f, 1f)); cmd.DrawMesh(bake.Meshes[hall], Matrix4x4.identity, m, 0, 0, block); Draws++;
            foreach (var i in items[hall]) { if (i.Self && level == 0) continue; block.SetVector("_Slice", i.Slice); block.SetColor("_Ink", i.Ink); block.SetFloat("_Glow", i.Glow); cmd.DrawMesh(i.Mesh, i.At, m, 0, 1, block); Draws++; }
            block.SetVector("_Slice", new Vector4(0f, 0f, 0f, 1f)); foreach (var d in house.Doors) { if (d.Hall != hall) continue; block.SetColor("_Ink", d.Color.linear); block.SetFloat("_Glow", d.Name == "By hand" ? 0.9f : 0.12f); cmd.DrawMesh(frame, At(d), m, 0, 1, block); Draws++; }

            foreach (var d in house.Doors)
            {
                if (d.Hall != hall || d == from || Vector3.Dot(eye - d.At, d.Out) <= -1e-4f * d.High) continue; var there = Bounds(lens * view, d); there = Rect.MinMaxRect(Mathf.Max(there.xMin, seen.xMin), Mathf.Max(there.yMin, seen.yMin), Mathf.Min(there.xMax, seen.xMax), Mathf.Min(there.yMax, seen.yMax)); if (there.width <= 3f / Screen.width || there.height <= 3f / Screen.height) continue;
                var at = At(d); if (!d.Open || level > 3 && there.width * there.height < 0.0015f || level >= Depth || level >= Deepest || Views >= Most) { cmd.DrawMesh(hole, at, m, 0, 5); Draws++; continue; }
                cmd.DrawMesh(hole, at, m, 0, 2); cmd.DrawMesh(hole, at, stuff[level + 1], 0, 3); var map = d.Map; See(view * map.inverse, map.MultiplyPoint3x4(eye), grown * d.Scale, d.Other.Hall, level + 1, Cutting ? Plane(d.Other) : new Vector4(0f, 0f, 0f, 1f), there, d.Other);
                cmd.SetViewProjectionMatrices(view, lens); cmd.DrawMesh(hole, at, stuff[level + 1], 0, 4); Settle(view, eye, grown, hall, level, cut); Draws += 3;
            }
        }

        void Settle(Matrix4x4 view, Vector3 eye, float grown, int hall, int level, Vector4 cut)
        {
            var H = house.Halls[hall]; cmd.SetViewProjectionMatrices(view, lens); cmd.SetGlobalVector("_Eye", new Vector4(eye.x, eye.y, eye.z, grown)); cmd.SetGlobalVector("_Cut", cut); cmd.SetGlobalVector("_Light", H.Light.linear); cmd.SetGlobalVector("_Fog", (H.Wall * 0.55f).linear); var t = Levels[level == 0 ? 0 : 1 + (level - 1) % (Levels.Length - 1)]; t.a = Tinted && level > 0 ? 0.75f : 0f; cmd.SetGlobalVector("_Tint", t);
            int n = 0; foreach (var d in house.Doors) if (d.Hall == hall && n < 8) { a[n] = new Vector4(d.At.x, d.At.y, d.At.z, d.High); b[n] = d.Out; c[n++] = d.Up; } cmd.SetGlobalFloat("_Doors", n - 0.5f); cmd.SetGlobalVectorArray("_Door", a); cmd.SetGlobalVectorArray("_DoorOut", b); cmd.SetGlobalVectorArray("_DoorUp", c);
            for (int i = 0; i < 8; i++) lamps[i] = i < H.Lamps.Count ? H.Lamps[i] : Vector4.zero; cmd.SetGlobalVectorArray("_Lamps", lamps); for (int i = 0; i < 12; i++) shade[i] = i < dark[hall].Count ? dark[hall][i] : Vector4.zero; cmd.SetGlobalVectorArray("_Dark", shade);
        }

        static Matrix4x4 At(Door d) => Matrix4x4.TRS(d.At, d.Rot, Vector3.one * d.High);

        /// <summary> The part of the screen where a door can be. Everything, if some of it is behind the eye </summary>
        static Rect Bounds(Matrix4x4 vp, Door d)
        {
            float x0 = 9f, y0 = 9f, x1 = -9f, y1 = -9f; int behind = 0; for (int i = 0; i < 4; i++) { var p = d.World(new Vector3((i & 1) == 0 ? -d.Wide * 0.5f : d.Wide * 0.5f, (i & 2) == 0 ? -d.High * 0.5f : d.High * 0.5f, 0f)); var q = vp * new Vector4(p.x, p.y, p.z, 1f); if (q.w <= 1e-5f) { behind++; continue; } x0 = Mathf.Min(x0, q.x / q.w); x1 = Mathf.Max(x1, q.x / q.w); y0 = Mathf.Min(y0, q.y / q.w); y1 = Mathf.Max(y1, q.y / q.w); }
            return behind == 4 ? default : behind > 0 ? new Rect(-1f, -1f, 2f, 2f) : Rect.MinMaxRect(x0, y0, x1, y1);
        }

        // ───────────────────────────── Shapes, for a door one metre high ─────────────────────────────

        static List<Vector2> Outline(float more, float lower = 0f) { float w = Door.Slim * 0.5f, top = 0.5f - w; var l = new List<Vector2> { new Vector2(w + more, -0.5f - lower) }; for (int i = 0; i <= 24; i++) { float t = i / 24f * Mathf.PI; l.Add(new Vector2(Mathf.Cos(t) * (w + more), top + Mathf.Sin(t) * (w + more))); } l.Add(new Vector2(-w - more, -0.5f - lower)); return l; }

        static Mesh Hole()
        {
            // The front and, behind it, a shallow box: with the eye on the threshold the front is already too near to be drawn
            var o = Outline(0.001f, 0.004f); var v = new List<Vector3>(); var t = new List<int>(); foreach (float z in new[] { 0f, -0.14f }) { int c = v.Count; v.Add(new Vector3(0f, 0f, z)); foreach (var p in o) v.Add(new Vector3(p.x, p.y, z)); for (int i = 0; i < o.Count; i++) { t.Add(c); t.Add(c + 1 + i); t.Add(c + 1 + (i + 1) % o.Count); } } int n = o.Count + 1; for (int i = 0; i < o.Count; i++) { int p = 1 + i, q = 1 + (i + 1) % o.Count; t.AddRange(new[] { p, q, n + p, q, n + q, n + p }); }
            var m = new Mesh { hideFlags = HideFlags.HideAndDontSave }; m.SetVertices(v); m.SetTriangles(t, 0); return m;
        }

        static Mesh Frame()
        {
            var v = new List<Vector3>(); var t = new List<int>(); var i0 = Outline(0f); var i1 = Outline(0.045f); void Strip(List<Vector2> p, float zp, List<Vector2> q, float zq) { for (int i = 0; i + 1 < p.Count; i++) { int k = v.Count; v.Add(new Vector3(p[i].x, p[i].y, zp)); v.Add(new Vector3(q[i].x, q[i].y, zq)); v.Add(new Vector3(p[i + 1].x, p[i + 1].y, zp)); v.Add(new Vector3(q[i + 1].x, q[i + 1].y, zq)); t.AddRange(new[] { k, k + 1, k + 2, k + 2, k + 1, k + 3 }); } }
            Strip(i0, -0.02f, i0, 0.022f); Strip(i0, 0.022f, i1, 0.022f); Strip(i1, 0.022f, i1, -0.002f); var m = new Mesh { hideFlags = HideFlags.HideAndDontSave }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); return m;
        }
    }
}

// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Gameplay.Parkour
{
    /// <summary>
    ///     What is seen of a level: the masonry and the ruin merged by 20 m stretches, the stones that move on their own, the sea, the sky,
    ///     the low sun with its one shadow map and the small things in the air
    /// </summary>
    public sealed class Scenery
    {
        public static readonly Vector3 Sun = new Vector3(0.6201f, 0.3001f, -0.7201f);

        readonly Material stone, leaf, sky, sea, blob; readonly Texture2D noise; readonly List<Object> made = new List<Object>();
        readonly List<(Stone stone, Transform at, Quaternion turn, int version, float touched)> loose = new List<(Stone, Transform, Quaternion, int, float)>();
        Transform root, bell; Air air; Blobs blobs; public Sound Sound; float rung = -1f; State was;

        public Scenery()
        {
            blob = Make("PK-Blob"); stone = Make("PK-Stone"); leaf = Make("PK-Leaf"); sky = Make("PK-Sky"); sea = Make("PK-Sea");
            noise = Noise(); Shader.SetGlobalTexture("_PkNoise", noise); Shader.SetGlobalFloat("_PkFade", 0f);
            var light = new GameObject("Sun").AddComponent<Light>(); made.Add(light.gameObject);
            foreach (var other in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) if (other != light) other.enabled = false;
            light.type = LightType.Directional; light.color = new Color(1f, 0.72f, 0.45f); light.intensity = 1.6f; light.shadows = LightShadows.Soft; light.shadowStrength = 1f;
            light.transform.rotation = Quaternion.LookRotation(-Sun); RenderSettings.sun = light;
        }

        Material Make(string name) { var m = new Material(Resources.Load<Shader>(name)) { name = name }; made.Add(m); return m; }

        /// <summary> Four tiling noises: fine grain, mid stains, long streaks and clouds </summary>
        static Texture2D Noise()
        {
            const int n = 128; var t = new Texture2D(n, n, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
            float Value(int x, int y, int cells, int salt)
            {
                float u = x * cells / (float)n, v = y * cells / (float)n; int i = (int)u, j = (int)v; u -= i; v -= j; u = u * u * (3f - 2f * u); v = v * v * (3f - 2f * v);
                float At(int a, int b) => Masonry.Hash(a % cells, b % cells, salt);
                return Mathf.Lerp(Mathf.Lerp(At(i, j), At(i + 1, j), u), Mathf.Lerp(At(i, j + 1), At(i + 1, j + 1), u), v);
            }
            var pixels = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    pixels[y * n + x] = new Color(Value(x, y, 32, 1) * 0.6f + Value(x, y, 64, 2) * 0.4f, Value(x, y, 8, 3) * 0.65f + Value(x, y, 16, 4) * 0.35f,
                        Value(x, y, 16, 5) * 0.7f + Value(x, y, 4, 6) * 0.3f, Value(x, y, 4, 7) * 0.5f + Value(x, y, 8, 8) * 0.3f + Value(x, y, 16, 9) * 0.2f);
            t.SetPixels(pixels); t.Apply(true, true); return t;
        }

        Mesh Upload(Pile s, string name, bool still = true)
        {
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 }; made.Add(mesh);
            var colours = new List<Color32>(s.Colours.Count); foreach (var c in s.Colours) colours.Add(c);
            mesh.SetVertices(s.Points); mesh.SetNormals(s.Normals); mesh.SetColors(colours); mesh.SetUVs(0, s.Uv); mesh.SetTriangles(s.Faces, 0); mesh.RecalculateBounds(); mesh.UploadMeshData(still);
            return mesh;
        }

        Transform Hang(string name, Mesh mesh, Material material, bool shadow)
        {
            var go = new GameObject(name); go.transform.SetParent(root, false); go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = material; r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; return go.transform;
        }

        public void Build(Transform parent, Place place, List<Ledge> ledges, bool monastery)
        {
            if (root != null) Object.Destroy(root.gameObject); root = new GameObject("Scenery").transform; root.SetParent(parent, false); loose.Clear(); bell = null; rung = -1f; air?.Dispose(); blobs?.Dispose();
            var ruin = monastery ? Dressing.Monastery(ledges) : null;
            var chunks = ruin != null ? ruin.Stone : new Dictionary<int, Pile>();
            foreach (var s in place.World.Stones)
            {
                var soup = new Pile(); Masonry.Dress(place.World, s, ledges, soup);
                if (s.Crumbles || s.Role == Role.Slab)
                {
                    var back = Quaternion.Inverse(s.Rot);
                    for (int i = 0; i < soup.Points.Count; i++) { soup.Points[i] = back * (soup.Points[i] - s.At); soup.Normals[i] = back * soup.Normals[i]; }
                    var t = Hang(s.Name, Upload(soup, s.Name), stone, true); t.SetPositionAndRotation(s.At, s.Rot); loose.Add((s, t, s.Rot, s.Version, s.Touched));
                }
                else if (Masonry.Natural(s)) Hang(s.Name, Upload(soup, s.Name), stone, false);
                else
                {
                    int key = Mathf.Clamp(Mathf.FloorToInt(s.At.x / 20f), -3, 9);
                    if (!chunks.TryGetValue(key, out var chunk)) chunks[key] = chunk = new Pile();
                    chunk.Add(soup);
                }
            }
            foreach (var pair in chunks) Hang("Stone " + pair.Key, Upload(pair.Value, "Stone " + pair.Key), stone, true);
            if (ruin != null) foreach (var pair in ruin.Leaf) Hang("Leaf " + pair.Key, Upload(pair.Value, "Leaf " + pair.Key), leaf, false);
            foreach (var r in place.Ropes)
            {
                var beam = new Pile(); beam.Block(r.Pivot + new Vector3(2.5f, 0.15f, 0f), new Vector3(2.75f, 0.16f, 0.16f), Quaternion.identity, Masonry.Wood);
                beam.Block(r.Pivot + new Vector3(5f, -0.7f, 0f), new Vector3(0.11f, 1.2f, 0.11f), Quaternion.Euler(0f, 0f, -52f), Masonry.Wood);
                Hang("Beam", Upload(beam, "Beam"), stone, true);
            }
            if (place.HasBell)
            {
                var s = new Pile(); var bronze = new Color(0.45f, 0.28f, 0.08f);
                s.Lathe(Vector3.zero, new[] { new Vector2(0.56f, -1.15f), new Vector2(0.5f, -1f), new Vector2(0.36f, -0.8f), new Vector2(0.31f, -0.35f), new Vector2(0.24f, -0.12f), new Vector2(0f, -0.04f) }, 16, bronze);
                s.Lathe(Vector3.zero, new[] { new Vector2(0.05f, -0.08f), new Vector2(0.05f, 0.1f) }, 6, Masonry.Wood);
                s.Lathe(Vector3.zero, new[] { new Vector2(0.025f, -2.5f), new Vector2(0.025f, -1.1f) }, 5, new Color(0.3f, 0.2f, 0.09f));
                bell = Hang("Bell", Upload(s, "Bell"), stone, true); bell.position = place.Bell + Vector3.up * 3.6f;
            }
            Hang("Sea", Sea(place, ruin), sea, false);
            var box = new Pile(); box.Block(Vector3.zero, Vector3.one, Quaternion.identity, Color.white);
            var skybox = Upload(box, "Sky", false); skybox.bounds = new Bounds(Vector3.zero, Vector3.one * 4000f); Hang("Sky", skybox, sky, false);
            air = new Air(root, leaf, monastery); blobs = new Blobs(root, blob);
        }

        /// <summary> A sheet of water, fine near the walls and coarse to the horizon; each point knows how near a shore it is </summary>
        Mesh Sea(Place place, Dressing ruin)
        {
            static List<float> Line(float from, float a, float b, float to, float step)
            {
                var list = new List<float>(); for (float d = a - from; d > step; d *= 0.72f) list.Add(a - d);
                for (float x = a; x < b; x += step) list.Add(x);
                list.Add(b); var far = new List<float>(); for (float d = to - b; d > step; d *= 0.72f) far.Add(b + d); far.Reverse(); list.AddRange(far); return list;
            }
            var xs = Line(-600f, -40f, 110f, 700f, 1.6f); var zs = Line(-700f, -56f, 4f, 700f, 1.6f); var s = new Pile();
            foreach (float z in zs)
                foreach (float x in xs)
                {
                    float near = 100f;
                    if (ruin != null) foreach (var f in ruin.Shores) near = Mathf.Min(near, new Vector2(Mathf.Max(Mathf.Abs(x - f.x) - f.z, 0f), Mathf.Max(Mathf.Abs(z - f.y) - f.w, 0f)).magnitude);
                    s.Point(new Vector3(x, place.Sea, z), Vector3.up, Color.white, new Vector2(Mathf.Clamp01(1f - near / 4f), 0f));
                }
            int w = xs.Count;
            for (int j = 0; j + 1 < zs.Count; j++) for (int i = 0; i + 1 < w; i++) { int k = j * w + i; s.Tri(k, k + 1, k + w + 1); s.Tri(k, k + w + 1, k + w); }
            return Upload(s, "Sea");
        }

        public void Step(Place place, Climber c, Vector3 feet, Transform eye, float dt, Skeleton body)
        {
            blobs.Step(place.World, body);
            for (int i = 0; i < loose.Count; i++)
            {
                var (s, t, turn, version, touched) = loose[i];
                if (s.Touched != touched && s.Touched >= 0f) { air.Burst(s.At + Vector3.up * s.Half.y, s.Crumbles ? 12 : 30, s.Half.x); Sound?.Crack(!s.Crumbles); }
                if (s.Version != version) { t.SetPositionAndRotation(s.At, s.Rot); t.gameObject.SetActive(s.At.y > s.Home.y - 30f); }
                // a hold about to give way shivers
                if (s.Crumbles && s.Touched >= 0f && s.Version == 0 && c.World.Time - s.Touched > 1f) t.position = s.At + new Vector3(Mathf.Sin(Time.time * 90f), Mathf.Sin(Time.time * 71f), 0f) * 0.002f;
                loose[i] = (s, t, turn, s.Version, s.Touched);
            }
            if (c.State != was)
            {
                if (was == State.Air && (c.State == State.Ground || c.State == State.Roll)) air.Burst(feet + Vector3.up * 0.05f, 16, 0.3f);
                if (c.State == State.Catch && c.Hold != null) air.Burst(feet + Vector3.up * 1.95f - c.Hold.Normal * 0.3f, 8, 0.25f);
                was = c.State;
            }
            if (c.Rang && rung < 0f) rung = 0f;
            if (!c.Rang) rung = -1f;
            if (bell != null)
            {
                if (rung >= 0f) rung += dt;
                bell.rotation = Quaternion.Euler(0f, 0f, rung >= 0f ? Mathf.Sin(rung * 2.6f) * 34f * Mathf.Exp(-rung * 0.18f) : 0f);
            }
            air.Step(eye, feet, place.Ropes, c.Rang, dt);
        }

        public void Dispose() { air?.Dispose(); blobs?.Dispose(); foreach (var o in made) if (o != null) Object.Destroy(o); made.Clear(); }
    }
}

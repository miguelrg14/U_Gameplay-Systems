// Miguel Rodríguez Gallego
using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Gameplay.Characters
{
    public enum Pose { Rest, Stand, Walk, Wave, Proud }

    /// <summary> A body made into meshes that bend with its bones. The work is cut into pieces, so that the page keeps drawing meanwhile </summary>
    public sealed class Figure
    {
        public readonly Transform Root;
        public Genes Genes { get; private set; } = new Genes();
        public Body Body { get; private set; }
        public Pose Pose = Pose.Stand;
        public int Points { get; private set; }
        public float BuildMs { get; private set; }
        public float Phase;
        /// <summary> Where to look, in world space; ahead if there is nothing </summary>
        public Vector3? Look;

        readonly Transform[] bones = new Transform[17];
        readonly Quaternion[] pose = new Quaternion[17];
        readonly Dictionary<string, SkinnedMeshRenderer> shown = new Dictionary<string, SkinnedMeshRenderer>();
        readonly Transform[] eyes = new Transform[2], lids = new Transform[2];
        readonly Mesh eyeMesh = new Mesh(), lidMesh = new Mesh();
        readonly List<Material> materials = new List<Material>();
        static Shader shader;
        Transform hips;
        float blink = 2f;

        public Figure(Transform parent, string name)
        {
            Root = new GameObject(name).transform;
            Root.SetParent(parent, false);
            hips = new GameObject("Bones").transform;
            hips.SetParent(Root, false);
            for (int b = 0; b < bones.Length; b++) bones[b] = new GameObject(((Bone)b).ToString()).transform;
            for (int b = 0; b < bones.Length; b++) bones[b].SetParent(Body.ParentOf((Bone)b) is Bone up ? bones[(int)up] : hips, false);
            for (int e = 0; e < 2; e++)
            {
                eyes[e] = Thing("Eye", eyeMesh, 0.95f, bones[(int)Bone.Head]);
                lids[e] = Thing("Lid", lidMesh, 0.12f, bones[(int)Bone.Head]);
            }
        }

        public void Dispose()
        {
            foreach (var s in shown.Values) UnityEngine.Object.Destroy(s.sharedMesh);
            foreach (var m in materials) UnityEngine.Object.Destroy(m);
            UnityEngine.Object.Destroy(eyeMesh);
            UnityEngine.Object.Destroy(lidMesh);
            UnityEngine.Object.Destroy(Root.gameObject);
        }

        Material Paint(float shine, bool soft)
        {
            if (shader == null) shader = Resources.Load<Shader>("Gameplay-Character");
            var m = new Material(shader) { hideFlags = HideFlags.DontSave };
            m.SetFloat("_Shine", shine);
            m.SetFloat("_Soft", soft ? 1f : 0f);
            materials.Add(m);
            return m;
        }

        Transform Thing(string name, Mesh mesh, float shine, Transform parent)
        {
            var t = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)).transform;
            t.SetParent(parent, false);
            t.GetComponent<MeshFilter>().sharedMesh = mesh;
            t.GetComponent<MeshRenderer>().sharedMaterial = Paint(shine, name == "Lid");
            return t;
        }

        /// <summary> Works everything out again. <paramref name="coarse"/> makes the pieces bigger: twice is four times fewer </summary>
        public IEnumerator Build(Genes genes, float coarse)
        {
            float ms = 0f;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var body = new Body(genes);
            var made = new List<(Layer layer, Mesh mesh)>();
            int points = 0;
            var works = new Task<Worked>[body.Layers.Count];
            // Each layer by itself, all at once where there are threads; the web has only one
            if (Application.platform != RuntimePlatform.WebGLPlayer)
                for (int i = 0; i < works.Length; i++) { var one = body.Layers[i]; works[i] = Task.Run(() => Work(body, one, coarse)); }
            for (int l = 0; l < works.Length; l++)
            {
                var layer = body.Layers[l];
                while (works[l] != null && !works[l].IsCompleted) yield return null;
                var (patch, colours, weights) = works[l] != null ? works[l].Result : Work(body, layer, coarse);
                points += patch.Points.Count;
                var mesh = new Mesh { name = layer.Name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.SetVertices(patch.Points);
                mesh.SetNormals(patch.Normals);
                mesh.SetColors(colours);
                mesh.boneWeights = weights;
                mesh.SetTriangles(patch.Triangles, 0);
                made.Add((layer, mesh));
                if (clock.Elapsed.TotalMilliseconds < 9f) continue;
                ms += (float)clock.Elapsed.TotalMilliseconds;
                yield return null;
                clock.Restart();
            }

            Genes = genes;
            Body = body;
            Points = points;
            var bind = new Matrix4x4[bones.Length];
            for (int b = 0; b < bones.Length; b++)
            {
                bones[b].localRotation = Quaternion.identity;
                Vector3 from = body.Of((Bone)b).from;
                bones[b].localPosition = from - (Body.ParentOf((Bone)b) is Bone up ? body.Of(up).from : Vector3.zero);
                bind[b] = Matrix4x4.Translate(-from);
            }
            hips.localPosition = Vector3.zero;
            foreach (var s in shown.Values) s.gameObject.SetActive(false);
            foreach (var (layer, mesh) in made)
            {
                if (!shown.TryGetValue(layer.Name, out var skin))
                {
                    skin = new GameObject(layer.Name).AddComponent<SkinnedMeshRenderer>();
                    skin.transform.SetParent(Root, false);
                    skin.sharedMaterial = Paint(layer.Shine, layer.Name == "Head" || layer.Name == "Arms");
                    skin.updateWhenOffscreen = true;
                    shown[layer.Name] = skin;
                }
                else UnityEngine.Object.Destroy(skin.sharedMesh);
                mesh.bindposes = bind;
                skin.bones = bones;
                skin.rootBone = bones[0];
                skin.sharedMesh = mesh;
                skin.sharedMaterial.SetFloat("_Shine", layer.Shine);
                skin.gameObject.SetActive(true);
            }
            MakeEyes(body);
            Move(0f);
            BuildMs = ms + (float)clock.Elapsed.TotalMilliseconds;
        }

        static Worked Work(Body body, Layer layer, float coarse)
        {
            // What is thinner than a cell would tear, so thin things are never made that coarse
            var patch = Skinner.Cover(layer.Field, layer.Box, layer.Cell * (layer.Name == "Brows" || layer.Name == "Buckle" ? 1f : layer.Name == "Cape" ? Mathf.Min(coarse, 1.15f) : coarse));
            var colours = new Color[patch.Points.Count];
            var weights = new BoneWeight[colours.Length];
            for (int i = 0; i < colours.Length; i++)
            {
                if (patch.Twin[i] != i) continue;
                Vector3 p = patch.Points[i];
                var c = layer.Colour(p).linear;
                c.a = Mathf.Clamp01(0.3f + 0.7f * Open(body, p, patch.Normals[i]));
                colours[i] = c;
                weights[i] = layer.Only is Bone only ? new BoneWeight { boneIndex0 = (int)only, weight0 = 1f } : body.Weigh(p);
            }
            for (int i = 0; i < colours.Length; i++)
            {
                int twin = patch.Twin[i];
                if (twin == i) continue;
                colours[i] = colours[twin];
                weights[i] = Body.Mirror(weights[twin]);
            }
            return new Worked { Patch = patch, Colours = colours, Weights = weights };
        }

        sealed class Worked
        {
            public Patch Patch;
            public Color[] Colours;
            public BoneWeight[] Weights;
            public void Deconstruct(out Patch p, out Color[] c, out BoneWeight[] w) { p = Patch; c = Colours; w = Weights; }
        }

        /// <summary> How much of the sky a point sees, asked to the distance: near a fold, going out does not take one away from the body </summary>
        static float Open(Body body, Vector3 p, Vector3 n)
        {
            float a = Mathf.Clamp01(body.SkinAt(p + n * 0.018f) / 0.018f), b = Mathf.Clamp01(body.SkinAt(p + n * 0.06f) / 0.06f);
            return Mathf.Clamp01(0.5f * a + 0.5f * b);
        }

        void MakeEyes(Body body)
        {
            // Rings around the line of sight, so that the edge of the iris is an edge of the mesh
            const int Around = 28;
            float[] ring = { 0f, 0.155f, 0.155f, 0.3f, 0.42f, 0.42f, 0.47f, 0.47f, 0.9f, 1.4f, 2f, 2.7f, Mathf.PI };
            Color iris = body.IrisColour.linear, white = new Color(0.86f, 0.86f, 0.88f), black = new Color(0.012f, 0.012f, 0.016f), rim = iris * 0.22f;
            Color[] tone = { black, black, iris * 1.5f, iris * 1.1f, iris * 0.6f, rim, rim, white, white, white * 0.92f, white * 0.7f, white * 0.6f, white * 0.6f };
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var colours = new List<Color>();
            var faces = new List<int>();
            for (int r = 0; r < ring.Length; r++)
                for (int i = 0; i <= Around; i++)
                {
                    float a = i * Mathf.PI * 2f / Around;
                    var n = new Vector3(Mathf.Sin(ring[r]) * Mathf.Cos(a), Mathf.Sin(ring[r]) * Mathf.Sin(a), Mathf.Cos(ring[r]));
                    points.Add(n * (body.EyeRadius * (1f + (ring[r] < 0.45f ? 0.02f : 0f))));
                    normals.Add(n);
                    var c = tone[r];
                    c.a = 0.9f;
                    colours.Add(c);
                    if (r == 0 || i == 0) continue;
                    int k = points.Count - 1, up = k - Around - 1;
                    faces.AddRange(new[] { k, up, up - 1, k, up - 1, k - 1 });
                }
            Fill(eyeMesh, points, normals, colours, faces);

            points.Clear(); normals.Clear(); colours.Clear(); faces.Clear();
            var skin = body.SkinColour.linear * 0.86f;
            skin.a = 0.9f;
            for (int r = 0; r <= 10; r++)
                for (int i = 0; i <= 20; i++)
                {
                    // Half a ball, over the top
                    float u = Mathf.Lerp(-1.5f, 1.5f, i / 20f), v = r / 10f * 1.9f;
                    var n = new Vector3(Mathf.Sin(u), Mathf.Cos(u) * Mathf.Sin(v), Mathf.Cos(u) * Mathf.Cos(v));
                    points.Add(n * (body.EyeRadius * 1.055f));
                    normals.Add(n);
                    colours.Add(r == 0 ? skin * 0.35f + new Color(0, 0, 0, 0.6f) : skin);
                    if (r == 0 || i == 0) continue;
                    int k = points.Count - 1, up = k - 21;
                    faces.AddRange(new[] { k, up, up - 1, k, up - 1, k - 1 });
                }
            Fill(lidMesh, points, normals, colours, faces);
            for (int e = 0; e < 2; e++)
            {
                var at = body.Eye - body.HeadBase;
                if (e == 1) at.x = -at.x;
                eyes[e].localPosition = lids[e].localPosition = at;
            }
        }

        static void Fill(Mesh m, List<Vector3> p, List<Vector3> n, List<Color> c, List<int> f)
        {
            m.Clear();
            m.SetVertices(p);
            m.SetNormals(n);
            m.SetColors(c);
            m.SetTriangles(f, 0);
        }

        // ───────────────────────────── Moving ─────────────────────────────

        static Quaternion E(float x, float y = 0f, float z = 0f) => Quaternion.Euler(x, y, z);

        void Both(Bone right, Bone left, float x, float y, float z)
        {
            pose[(int)right] = E(x, y, z);
            pose[(int)left] = E(x, -y, -z);
        }

        public void Move(float dt)
        {
            if (Body == null) return;
            Phase += dt;
            for (int b = 0; b < pose.Length; b++) pose[b] = Quaternion.identity;
            float t = Phase, breath = Mathf.Sin(t * 1.7f), heavy = 6f * Mathf.Max(0f, Body.Genes.Off(Gene.Weight)) + 3f * Mathf.Max(0f, Body.Genes.Off(Gene.Muscle));
            if (Pose != Pose.Rest)
            {
                float down = -31f + heavy + (Body.Genes.Outfit == Outfit.Mage || Body.Genes.Outfit == Outfit.Ranger ? 7f : 0f);
                Both(Bone.ArmR, Bone.ArmL, 2f, 0f, down + breath * 0.7f);
                Both(Bone.ForearmR, Bone.ForearmL, -14f, 0f, -5f);
                pose[(int)Bone.Chest] = E(breath * 0.9f);
                pose[(int)Bone.Head] = E(-breath * 0.6f, 3f * Mathf.Sin(t * 0.43f), 0f);
            }
            if (Pose == Pose.Stand)
            {
                // The weight on one leg, and the shoulders the other way
                float lean = Mathf.Sin(t * 0.37f) * 2.2f + 2.5f;
                pose[(int)Bone.Hips] = E(0f, 0f, lean);
                pose[(int)Bone.Spine] = E(0f, 0f, -lean * 1.5f);
                pose[(int)Bone.ThighR] = E(-6f, 9f, -lean + 1f);
                pose[(int)Bone.ShinR] = E(9f);
                pose[(int)Bone.ThighL] = E(1f, -7f, -lean - 1f);
            }
            else if (Pose == Pose.Walk)
            {
                float w = t * 5.6f, s = Mathf.Sin(w);
                for (int side = 0; side < 2; side++)
                {
                    float a = w + side * Mathf.PI, lift = Mathf.Max(0f, Mathf.Cos(a));
                    pose[(int)Bone.ThighR + side * -3] = E(-27f * Mathf.Sin(a) - 9f * lift);
                    pose[(int)Bone.ShinR + side * -3] = E(8f + 52f * lift * lift);
                    pose[(int)Bone.FootR + side * -3] = E(16f * Mathf.Sin(a + 2.4f) - 6f);
                }
                var r = pose[(int)Bone.ArmR];
                pose[(int)Bone.ArmR] = E(24f * s) * r;
                pose[(int)Bone.ArmL] = E(-24f * s) * pose[(int)Bone.ArmL];
                pose[(int)Bone.ForearmR] = E(-26f + 12f * s);
                pose[(int)Bone.ForearmL] = E(-26f - 12f * s);
                pose[(int)Bone.Hips] = E(3f, 6f * s, 2.5f * Mathf.Cos(w));
                pose[(int)Bone.Chest] = E(1f, -11f * s, -2.5f * Mathf.Cos(w));
                pose[(int)Bone.Neck] = E(-3f, 5f * s, 0f);
            }
            else if (Pose == Pose.Wave)
            {
                pose[(int)Bone.ArmR] = E(0f, -12f, 62f);
                pose[(int)Bone.ForearmR] = E(-12f, 0f, 58f + 17f * Mathf.Sin(t * 7f));
                pose[(int)Bone.HandR] = E(0f, 0f, 14f * Mathf.Sin(t * 7f - 0.8f));
                pose[(int)Bone.Head] = E(-3f, -4f, 7f + 2f * Mathf.Sin(t * 3.5f));
                pose[(int)Bone.Spine] = E(0f, 0f, -3f);
            }
            else if (Pose == Pose.Proud)
            {
                Both(Bone.ArmR, Bone.ArmL, 16f, -22f, 9f + heavy * 0.5f);
                Both(Bone.ForearmR, Bone.ForearmL, -28f, -20f, -86f);
                Both(Bone.HandR, Bone.HandL, 0f, 0f, -30f);
                Both(Bone.ThighR, Bone.ThighL, -1f, 10f, 5f);
                pose[(int)Bone.Chest] = E(-5f + breath);
                pose[(int)Bone.Head] = E(-4f, 6f * Mathf.Sin(t * 0.5f), 0f);
            }
            float k = dt <= 0f ? 1f : 1f - Mathf.Exp(-dt * (Pose == Pose.Walk ? 30f : 10f));
            for (int b = 0; b < bones.Length; b++) bones[b].localRotation = Quaternion.Slerp(bones[b].localRotation, pose[b], k);

            // Feet on the floor, whatever the legs do
            float low = 10f;
            foreach (var b in new[] { Bone.FootR, Bone.FootL })
            {
                var foot = bones[(int)b];
                Vector3 toe = Body.Toe - Body.Ankle;
                if (b == Bone.FootL) toe.x = -toe.x;
                low = Mathf.Min(low, Mathf.Min(Root.InverseTransformPoint(foot.position).y - Body.Ankle.y, Root.InverseTransformPoint(foot.TransformPoint(toe)).y - Body.Toe.y));
            }
            hips.localPosition -= new Vector3(0f, low, 0f);

            blink -= dt;
            float shut = blink < 0f ? Mathf.Sin(Mathf.Clamp01(-blink / 0.16f) * Mathf.PI) : 0f;
            if (blink < -0.16f) blink = UnityEngine.Random.Range(1.2f, 4.5f);
            for (int e = 0; e < 2; e++)
            {
                lids[e].localRotation = E(Mathf.Lerp(-62f, 36f, shut));
                lids[e].gameObject.SetActive(shut > 0.02f);
                var to = Quaternion.identity;
                if (Look is Vector3 at)
                {
                    Vector3 way = bones[(int)Bone.Head].InverseTransformPoint(at) - eyes[e].localPosition;
                    if (way.z > 0.1f) to = Quaternion.RotateTowards(Quaternion.identity, Quaternion.LookRotation(way), 17f);
                }
                eyes[e].localRotation = Quaternion.Slerp(eyes[e].localRotation, to, dt <= 0f ? 1f : 1f - Mathf.Exp(-dt * 14f));
            }
        }
    }
}

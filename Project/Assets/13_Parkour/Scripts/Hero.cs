// Miguel Rodríguez Gallego
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using Gameplay.Characters;

namespace Gameplay.Parkour
{
    /// <summary> The courier's meshes: made once from distance fields, worn by as many figures as asked </summary>
    public sealed class Hero
    {
        public Rig Rig { get; private set; }
        public int Points { get; private set; }
        /// <summary> Meshes still to be worked out: each job does its sums and hands back what to do with them on the main thread </summary>
        readonly List<System.Func<System.Action>> jobs = new List<System.Func<System.Action>>();
        readonly List<(Mesh mesh, Material paint)> pieces = new List<(Mesh, Material)>();
        readonly List<Object> made = new List<Object>();
        Matrix4x4[] bind; readonly Mesh[] eyeMesh = new Mesh[2]; Face face; Material eyePaint; Shader shader, skinShader, hairShader; Material ribbon;

        static Color C(int r, int g, int b) => new Color32((byte)r, (byte)g, (byte)b, 255);
        static readonly Color Teal = C(30, 92, 98), Ochre = C(204, 142, 52), Linen = C(176, 156, 126), Leather = C(96, 62, 40), Dark = C(66, 58, 58);

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        public IEnumerator Build(float coarse)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew(); var body = new Body(Rig.Courier()); Rig = new Rig(body); shader = Resources.Load<Shader>("PK-Hero"); skinShader = Resources.Load<Shader>("Parkour-Skin"); hairShader = Resources.Load<Shader>("Parkour-Hair");
            face = new Face(body);
            for (int side = 0; side < 2; side++)
                for (int f = 0; f < 5; f++)
                {
                    Hand.Joints(f, side == 0 ? 1 : -1, 0f, 0f, out var knuckle, out var middle, out _);
                    int first = (side == 0 ? Bones.FingersR : Bones.FingersL) + f * 2, wrist = side == 0 ? Bones.HandR : Bones.HandL;
                    Rig.Rest[first] = Rig.Rest[wrist] + knuckle; Rig.Rest[first + 1] = Rig.Rest[wrist] + middle;
                }
            bind = new Matrix4x4[Bones.Count]; for (int b = 0; b < Bones.Count; b++) bind[b] = Matrix4x4.Translate(-Rig.Rest[b]);
            yield return null;

            foreach (var layer in body.Layers)
            {
                Color? colour = null; float size = coarse;
                switch (layer.Name)
                {
                    case "Shirt": colour = Linen; break;
                    case "Vest": colour = Teal; break;
                    case "Trousers": colour = Dark; break;
                    case "Boots": case "Belt": colour = Leather; break;
                    case "Bracers": colour = C(122, 82, 50); break;
                    default: continue;   // the head is our own; the arms and their stiff fingers, the skirt, collar and buckle stay off
                }
                var paint = colour.HasValue ? _ => colour.Value : layer.Colour;
                // A hair proud of the shirt, or their surfaces cross and the edge comes out torn
                System.Func<Vector3, float> field = layer.Name == "Vest" ? p => layer.Field(p) - 0.0035f : layer.Field;
                // and the shirt draws back under the vest, so that the only edge to be seen is the vest's own
                if (layer.Name == "Shirt")
                {
                    var vest = body.Layers.Find(l => l.Name == "Vest").Field;
                    field = p => Sleeve(body, p, layer.Field(p)) + 0.007f * Mathf.InverseLerp(0.014f, 0.002f, vest(p));
                    size = 1.1f;
                }
                if (layer.Name == "Vest") size = 1f;
                Add(layer.Name, field, paint, layer.Box, layer.Cell * size, layer.Shine, false, layer.Only is Bone only ? p => One((int)only) : p => Split(body, p), p => Open(body, p.point, p.normal));
            }

            // The head was sculpted in the editor: skin, brows with lashes, and hair
            var head = Resources.Load<HeadStore>("Courier-Head");
            Keep(head.Skin, skinShader); Keep(head.Brows, skinShader); Keep(head.Hair, hairShader);

            // Hands: a palm and five fingers of two bones each
            var skin = body.SkinColour;
            for (int side = 0; side < 2; side++)
            {
                int mirror = side == 0 ? 1 : -1, wrist = side == 0 ? Bones.HandR : Bones.HandL, first = side == 0 ? Bones.FingersR : Bones.FingersL;
                Vector3 origin = Rig.Rest[wrist];
                float Palm(Vector3 p)
                {
                    float d = Field.Limb(p, V(0f, 0f, -0.04f), V(0f, 0f, 0.012f), 0.025f, 0.024f);
                    for (int f = 0; f < 4; f++) d = Field.Join(d, Field.Limb(p, V(Hand.Knuckle[f].x * mirror * 0.55f, 0f, 0.016f), Hand.Base(f, mirror), 0.017f, 0.0112f), 0.012f);
                    return Field.Join(d, Field.Limb(p, V(-0.012f * mirror, -0.006f, 0.014f), Hand.Base(4, mirror) + V(-0.008f * mirror, 0f, 0.008f), 0.019f, 0.0135f), 0.012f);
                }
                float Finger(Vector3 p, int f)
                {
                    Hand.Joints(f, mirror, 0f, 0f, out var k, out var m, out var tip); float t = Hand.Thick[f];
                    return Field.Join(Field.Limb(p, k, m, t, t * 0.9f), Field.Limb(p, m, tip, t * 0.93f, t * 0.82f), 0.002f);
                }
                var box = new Bounds(); box.SetMinMax(V(-0.085f, -0.04f, -0.07f), V(0.085f, 0.03f, 0.175f));
                Color nail = Color.Lerp(skin, C(232, 186, 176), 0.55f);
                Color Paint(Vector3 p)
                {
                    for (int f = 0; f < 5; f++)
                    {
                        Hand.Joints(f, mirror, 0f, 0f, out _, out var m, out var tip);
                        if (p.y > 0.003f + tip.y && (p - Vector3.Lerp(m, tip, 0.8f) - V(0f, Hand.Thick[f] * 0.8f, 0f)).magnitude < 0.0085f) return nail;
                    }
                    return Color.Lerp(skin, C(150, 82, 66), p.y < -0.006f ? 0.12f : 0f);
                }
                // Each finger on its own mesh, so that neighbours do not fuse
                Part("Palm", Palm, Paint, box, 0.0046f, origin, p => One(wrist));
                for (int f = 0; f < 5; f++)
                {
                    Hand.Joints(f, mirror, 0f, 0f, out var k, out var m, out var tip);
                    var around = new Bounds(k, Vector3.zero); around.Encapsulate(tip); around.Expand(0.034f); int digit = f;
                    Part("Finger", p => Finger(p, digit), Paint, around, 0.0034f, origin, p =>
                    {
                        float along = Vector3.Dot(p - k, (m - k).normalized) / (m - k).magnitude;
                        float b = Mathf.InverseLerp(-0.1f, 0.2f, along), c = Mathf.InverseLerp(0.82f, 1.18f, along);
                        return c > 0f ? Two(first + digit * 2, first + digit * 2 + 1, c) : Two(wrist, first + digit * 2, b);
                    });
                }
            }

            // Scarf round the neck, with folds; the hood lies down on the back
            var neck = body.NeckBase;
            var round = new Bounds(); round.SetMinMax(neck + V(-0.17f, -0.09f, -0.17f), neck + V(0.17f, 0.1f, 0.17f));
            Add("Scarf", p =>
            {
                var q = p - neck - V(0f, 0.002f, 0.004f); float a = Mathf.Atan2(q.x, q.z);
                float ring = Mathf.Sqrt(q.x * q.x + q.z * q.z * 0.92f) - 0.077f - 0.12f * Mathf.Max(0f, -q.y);
                var d = new Vector2(ring, (q.y + 0.3f * q.z + 0.008f * Mathf.Sin(a * 3f + 1f)) * 0.78f);
                return d.magnitude - 0.028f - 0.0025f * Mathf.Sin(a * 5f + q.y * 75f);
            }, _ => Ochre, round, 0.0065f, 0.05f, false, p => Two(Bones.Chest, Bones.Neck, Mathf.InverseLerp(neck.y - 0.02f, neck.y + 0.05f, p.y)), _ => 1f);
            var hood = new Bounds(); hood.SetMinMax(V(-0.16f, neck.y - 0.24f, -0.26f), V(0.16f, neck.y + 0.06f, -0.06f));
            Add("Hood", p =>
            {
                float t = Mathf.Clamp01((neck.y - p.y) / 0.2f);
                float d = Field.Egg(p, neck + V(0f, -0.07f, -0.125f - 0.01f * t), V(0.12f - 0.05f * t, 0.12f, 0.046f));
                // Its mouth, a fold that gapes on top
                return Mathf.Max(d, -Field.Egg(p, neck + V(0f, 0.02f, -0.11f), V(0.08f, 0.07f, 0.03f))) - 0.002f * Mathf.Sin(p.x * 130f + p.y * 40f);
            }, _ => Teal * 0.85f, hood, 0.007f, 0.05f, false, p => One(Bones.Chest), _ => 0.85f);

            // Satchel on the left hip, and its strap across the chest to the right shoulder
            var bag = Rig.Rest[Bones.Satchel];
            var bagBox = new Bounds(); bagBox.SetMinMax(V(-0.07f, -0.11f, -0.13f), V(0.07f, 0.1f, 0.13f));
            Part("Satchel", p =>
            {
                float Box(Vector3 q, Vector3 half, float r) { var d = V(Mathf.Abs(q.x), Mathf.Abs(q.y), Mathf.Abs(q.z)) - half + V(r, r, r); return V(Mathf.Max(d.x, 0f), Mathf.Max(d.y, 0f), Mathf.Max(d.z, 0f)).magnitude + Mathf.Min(0f, Mathf.Max(d.x, Mathf.Max(d.y, d.z))) - r; }
                return Mathf.Min(Box(p - V(0f, -0.012f, 0f), V(0.043f, 0.078f, 0.1f), 0.03f), Box(p - V(-0.008f, 0.038f, 0f), V(0.046f, 0.04f, 0.106f), 0.018f));
            }, p => p.y > 0f ? Leather : Leather * 0.82f + Color.black * 0.18f, bagBox, 0.0075f, bag, p => One(Bones.Satchel), 0.2f);
            Strap(body);
            // All at once where there are threads; the web has only one, and takes them frame by frame
            bool threads = Application.platform != RuntimePlatform.WebGLPlayer; var works = new Task<System.Action>[jobs.Count];
            if (threads) for (int i = 0; i < works.Length; i++) works[i] = Task.Run(jobs[i]);
            for (int i = 0; i < works.Length; i++)
            {
                while (threads && !works[i].IsCompleted) yield return null;
                (threads ? works[i].Result : jobs[i]())();
                if (!threads) yield return null;
            }
            jobs.Clear();

            MakeEyes();
            ribbon = Paint(0.05f, false); made.Add(ribbon);
            Debug.Log($"Courier made in {clock.ElapsedMilliseconds} ms, {Points} points");
        }

        /// <summary> One smooth sleeve over the muscles of demo 10, which through cloth look like a string of beads </summary>
        static float Sleeve(Body body, Vector3 p, float d)
        {
            var q = V(Mathf.Abs(p.x), p.y, p.z);
            var high = Vector3.Lerp(body.Shoulder, body.Elbow, 0.12f); var cuff = Vector3.Lerp(body.Elbow, body.Wrist, 0.6f);
            float tube = Field.Join(Field.Limb(q, high, body.Elbow, 0.063f, 0.049f), Field.Limb(q, body.Elbow, cuff, 0.049f, 0.038f), 0.02f);
            return Field.Join(d, tube, 0.012f);
        }

        // ───────────────────────────── Meshing ─────────────────────────────

        Material Paint(float shine, bool soft) { var m = new Material(shader) { hideFlags = HideFlags.DontSave }; m.SetFloat("_Shine", shine); m.SetFloat("_Soft", soft ? 1f : 0f); return m; }

        static BoneWeight One(int b) => new BoneWeight { boneIndex0 = b, weight0 = 1f };
        static BoneWeight Two(int a, int b, float t) => t <= 0.5f ? new BoneWeight { boneIndex0 = a, weight0 = 1f - t, boneIndex1 = b, weight1 = t } : new BoneWeight { boneIndex0 = b, weight0 = t, boneIndex1 = a, weight1 = 1f - t };

        static float Open(Body body, Vector3 p, Vector3 n) => Mathf.Clamp01(0.5f * Mathf.Clamp01(body.SkinAt(p + n * 0.018f) / 0.018f) + 0.5f * Mathf.Clamp01(body.SkinAt(p + n * 0.06f) / 0.06f));

        /// <summary> A layer that is the same on both sides </summary>
        void Add(string name, System.Func<Vector3, float> field, System.Func<Vector3, Color> colour, Bounds box, float cell, float shine, bool soft,
            System.Func<Vector3, BoneWeight> weigh, System.Func<(Vector3 point, Vector3 normal), float> open)
        {
            jobs.Add(() =>
            {
            var patch = Skinner.Cover(field, box, cell);
            var colours = new Color[patch.Points.Count]; var weights = new BoneWeight[colours.Length];
            for (int i = 0; i < colours.Length; i++)
            {
                if (patch.Twin[i] != i) continue;
                var p = patch.Points[i]; var c = colour(p).linear; c.a = Mathf.Clamp01(0.3f + 0.7f * open((p, patch.Normals[i]))); colours[i] = c; weights[i] = weigh(p);
            }
            for (int i = 0; i < colours.Length; i++) { int twin = patch.Twin[i]; if (twin == i) continue; colours[i] = colours[twin]; weights[i] = Sides(weights[twin]); }
            return () => Keep(name, patch.Points, patch.Normals, colours, weights, patch.Triangles, Paint(shine, soft));
            });
        }

        /// <summary> A piece that is on one side only: covered twice over, mirrored about x = 0.3, and one half kept </summary>
        void Part(string name, System.Func<Vector3, float> field, System.Func<Vector3, Color> colour, Bounds box, float cell, Vector3 origin, System.Func<Vector3, BoneWeight> weigh, float shine = 0.14f)
        {
            jobs.Add(() =>
            {
            const float Aside = 0.3f; var shift = V(Aside, 0f, 0f);
            var wide = new Bounds(); wide.SetMinMax(V(-Aside - box.max.x, box.min.y, box.min.z), V(Aside + box.max.x, box.max.y, box.max.z));
            var patch = Skinner.Cover(p => p.x < 0.3f + box.min.x - 0.02f ? 0.02f : field(V(p.x - Aside, p.y, p.z)), wide, cell);
            var points = new List<Vector3>(); var normals = new List<Vector3>(); var colours = new List<Color>(); var weights = new List<BoneWeight>(); var faces = new List<int>(); var index = new int[patch.Points.Count];
            for (int i = 0; i < index.Length; i++)
            {
                var p = patch.Points[i] - shift; index[i] = -1; if (patch.Points[i].x <= 0f) continue;
                index[i] = points.Count; points.Add(origin + p); normals.Add(patch.Normals[i]); var c = colour(p).linear; c.a = 0.9f; colours.Add(c); weights.Add(weigh(p));
            }
            for (int i = 0; i + 2 < patch.Triangles.Count; i += 3)
            {
                int a = index[patch.Triangles[i]], b = index[patch.Triangles[i + 1]], c = index[patch.Triangles[i + 2]];
                if (a >= 0 && b >= 0 && c >= 0) { faces.Add(a); faces.Add(b); faces.Add(c); }
            }
            return () => Keep(name, points, normals, colours.ToArray(), weights.ToArray(), faces, Paint(shine, name != "Satchel"));
            });
        }

        void Keep(string name, List<Vector3> points, List<Vector3> normals, Color[] colours, BoneWeight[] weights, List<int> faces, Material paint)
        {
            var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(points); mesh.SetNormals(normals); mesh.SetColors(colours); mesh.boneWeights = weights; mesh.SetTriangles(faces, 0); mesh.bindposes = bind;
            pieces.Add((mesh, paint)); made.Add(mesh); made.Add(paint); Points += points.Count;
        }

        /// <summary> A stored mesh: the asset stays, only its paint is ours to throw away </summary>
        void Keep(Mesh mesh, Shader look)
        {
            var paint = new Material(look) { hideFlags = HideFlags.DontSave };
            pieces.Add((mesh, paint)); made.Add(paint); Points += mesh.vertexCount;
        }

        /// <summary> Left for right and right for left </summary>
        static BoneWeight Sides(BoneWeight w)
        {
            int O(int b) => b < 5 ? b : b < 17 ? ((b - 5) / 3 % 2 == 0 ? b + 3 : b - 3) : b < 19 ? 35 - b : b < Bones.Satchel ? (b % 2 == 1 ? b + 1 : b - 1) : b;
            w.boneIndex0 = O(w.boneIndex0); w.boneIndex1 = O(w.boneIndex1); w.boneIndex2 = O(w.boneIndex2); w.boneIndex3 = O(w.boneIndex3); return w;
        }

        /// <summary> The weights of demo 10, with a share for the collarbone and for the half bone of each joint, so that joints keep their bulk </summary>
        static BoneWeight Split(Body body, Vector3 p)
        {
            var w = body.Weigh(p); var all = new float[Bones.Count];
            all[w.boneIndex0] += w.weight0; all[w.boneIndex1] += w.weight1; all[w.boneIndex2] += w.weight2; all[w.boneIndex3] += w.weight3;
            int side = p.x >= 0f ? 0 : 1, arm = side == 0 ? Bones.ArmR : Bones.ArmL, thigh = side == 0 ? Bones.ThighR : Bones.ThighL;
            float high = Mathf.InverseLerp(0.05f, 0.14f, Mathf.Abs(p.x)) * Mathf.InverseLerp(body.Shoulder.y - 0.12f, body.Shoulder.y - 0.02f, p.y), clav = all[Bones.Chest] * high * 0.7f;
            all[Bones.Chest] -= clav; all[Bones.ClavR + side] += clav;
            void Half(int a, int b, int half) { float m = Mathf.Min(all[a], all[b]); all[a] -= m; all[b] -= m; all[half] += 2f * m; }
            Half(Bones.Chest, arm, Bones.HalfShoulder + side); Half(arm, arm + 1, Bones.HalfElbow + side); Half(Bones.Hips, thigh, Bones.HalfHip + side); Half(thigh, thigh + 1, Bones.HalfKnee + side);
            var best = new int[4]; var most = new float[4]; float sum = 0f;
            for (int k = 0; k < 4; k++) { for (int b = 0; b < Bones.Count; b++) if (all[b] > most[k]) { most[k] = all[b]; best[k] = b; } all[best[k]] = 0f; sum += most[k]; }
            return new BoneWeight { boneIndex0 = best[0], weight0 = most[0] / sum, boneIndex1 = best[1], weight1 = most[1] / sum, boneIndex2 = best[2], weight2 = most[2] / sum, boneIndex3 = best[3], weight3 = most[3] / sum };
        }

        /// <summary> A band laid over the clothes: each point pushed out from the middle of the body until it is clear of it </summary>
        void Strap(Body body)
        {
            var points = new List<Vector3>(); var normals = new List<Vector3>(); var colours = new List<Color>(); var weights = new List<BoneWeight>(); var faces = new List<int>();
            const int Steps = 40;
            Vector3 top = V(body.Shoulder.x * 0.62f, body.Shoulder.y + 0.05f, -0.005f), low = V(-(body.Hip.x + 0.085f), body.Hip.y + 0.09f, -0.005f);
            var colour = (Leather * 0.8f).linear; colour.a = 0.85f;
            for (int i = 0; i <= Steps * 2; i++)
            {
                // Down the front, then back up behind
                bool front = i <= Steps; float t = front ? i / (float)Steps : (2 * Steps - i) / (float)Steps;
                var on = Vector3.Lerp(top, low, t); var middle = V(on.x, on.y, 0f); var out_ = V(on.x * 0.25f, Mathf.Max(0f, 0.12f - t) * 6f, front ? 1f : -1f).normalized;
                float r = 0.03f; while (r < 0.3f && body.SkinAt(middle + out_ * r) < 0.029f) r += 0.003f;
                var p = middle + out_ * r; var along = (low - top).normalized; var across = Vector3.Cross(out_, along).normalized * 0.018f;
                for (int e = 0; e < 2; e++) { var q = p + across * (e == 0 ? -1f : 1f); points.Add(q); normals.Add(out_); colours.Add(colour); weights.Add(Split(body, q)); }
                if (i > 0) { int k = points.Count - 4; faces.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 }); }
            }
            // Over the top of the shoulder from the back end to the front one, or it ends in two square cuts in the air
            {
                var middle = V(top.x, top.y, 0f); var across = (low - top).normalized;
                Vector3 front = V(top.x * 0.25f, 0.72f, 1f).normalized, rear = V(top.x * 0.25f, 0.72f, -1f).normalized;
                int start = points.Count - 2;
                for (int i = 1; i <= 10; i++)
                {
                    var out_ = Vector3.Slerp(rear, front, i / 10f); float r = 0.03f; while (r < 0.3f && body.SkinAt(middle + out_ * r) < 0.022f) r += 0.003f;
                    var p = middle + out_ * r; var wide = Vector3.Cross(out_, across).normalized * 0.018f * (out_.z >= 0f ? 1f : -1f);
                    for (int e = 0; e < 2; e++) { var q = p + wide * (e == 0 ? -1f : 1f); points.Add(q); normals.Add(out_); colours.Add(colour); weights.Add(Split(body, q)); }
                    int k = points.Count - 4, a = i == 1 ? start : k;
                    faces.AddRange(new[] { a, k + 2, a + 1, a + 1, k + 2, k + 3 });
                }
            }
            Keep("Strap", points, normals, colours.ToArray(), weights.ToArray(), faces, Paint(0.02f, false));
        }

        void MakeEyes()
        {
            for (int e = 0; e < 2; e++) { var (points, normals, colours, faces) = face.Ball(e == 0 ? 1 : -1); eyeMesh[e] = Fill(points, normals, colours, faces); }
            eyePaint = Paint(0.95f, false); made.Add(eyePaint);
        }

        Mesh Fill(List<Vector3> p, List<Vector3> n, List<Color> c, List<int> f) { var m = new Mesh(); m.SetVertices(p); m.SetNormals(n); m.SetColors(c); m.SetTriangles(f, 0); made.Add(m); return m; }

        public void Dispose() { foreach (var o in made) if (o != null) Object.Destroy(o); made.Clear(); pieces.Clear(); }

        // ───────────────────────────── A figure ─────────────────────────────

        public Figure Spawn(Transform parent) => new Figure(this, parent);

        /// <summary> One courier in the scene: bones that are set each frame, the eyes and the loose tails of the scarf </summary>
        public sealed class Figure
        {
            public readonly Transform Root; readonly Transform[] bones = new Transform[Bones.Count], eyes = new Transform[2];
            readonly List<SkinnedMeshRenderer> lidded = new List<SkinnedMeshRenderer>();
            readonly Mesh tails = new Mesh(); float blink = 2f;
            readonly Vector3[] cloth = new Vector3[Threads.Points * 4], folds = new Vector3[Threads.Points * 4];

            internal Figure(Hero hero, Transform parent)
            {
                Root = new GameObject("Courier").transform; Root.SetParent(parent, false);
                for (int b = 0; b < bones.Length; b++) { bones[b] = new GameObject("Bone" + b).transform; bones[b].SetParent(Root, false); bones[b].localPosition = hero.Rig.Rest[b]; }
                foreach (var (mesh, paint) in hero.pieces)
                {
                    var skin = new GameObject(mesh.name).AddComponent<SkinnedMeshRenderer>(); skin.transform.SetParent(Root, false);
                    skin.sharedMaterial = paint; skin.bones = bones; skin.rootBone = bones[0]; skin.sharedMesh = mesh; skin.localBounds = new Bounds(Vector3.up, Vector3.one * 4f);
                    if (mesh.name == "Hair" || mesh.name == "Brows" || mesh.name == "Finger" || mesh.name == "Strap") skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    if (mesh.blendShapeCount > 0) lidded.Add(skin);
                }
                var body = hero.Rig.Body;
                for (int e = 0; e < 2; e++) eyes[e] = Thing("Eye", hero.eyeMesh[e], hero.eyePaint, bones[Bones.Head], hero.face.Eye(e == 0 ? 1 : -1) - body.HeadBase);
                var colours = new Color[cloth.Length]; var faces = new List<int>();
                for (int t = 0; t < 2; t++)
                    for (int i = 0; i < Threads.Points; i++)
                    {
                        int k = (t * Threads.Points + i) * 2; var c = (i > Threads.Points - 3 ? Ochre * 0.7f : Ochre).linear; c.a = 0.9f; colours[k] = colours[k + 1] = c;
                        if (i > 0) faces.AddRange(new[] { k - 2, k - 1, k, k - 1, k + 1, k });
                    }
                tails.SetVertices(cloth); tails.colors = colours; tails.SetTriangles(faces, 0); tails.MarkDynamic();
                hero.made.Add(tails); Thing("Tails", tails, hero.ribbon, Root, Vector3.zero);
            }

            static Transform Thing(string name, Mesh mesh, Material paint, Transform parent, Vector3 at)
            {
                var t = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)).transform; t.SetParent(parent, false); t.localPosition = at;
                t.GetComponent<MeshFilter>().sharedMesh = mesh; t.GetComponent<MeshRenderer>().sharedMaterial = paint; return t;
            }

            /// <summary> Puts the bones where the skeleton says; the tails come with their own points </summary>
            public void Pose(Skeleton s, Vector3[][] loose, float dt)
            {
                for (int b = 0; b < bones.Length; b++) bones[b].SetPositionAndRotation(s.At[b], s.Turn[b]);
                if (loose != null)
                {
                    for (int t = 0; t < 2; t++)
                        for (int i = 0; i < Threads.Points; i++)
                        {
                            var p = loose[t]; var along = (p[Mathf.Min(i + 1, Threads.Points - 1)] - p[Mathf.Max(i - 1, 0)]).normalized;
                            // always broad side to whoever follows, so that the ribbon never twists on itself
                            // leaning, so that it shows from the side as well
                            var side = s.Turn[Bones.Chest] * new Vector3(0.72f, 0.7f * (t == 0 ? 1f : -1f), 0f); var across = (side - along * Vector3.Dot(side, along)).normalized * Mathf.Lerp(Threads.Wide, Threads.End, i / (Threads.Points - 1f));
                            int k = (t * Threads.Points + i) * 2; cloth[k] = p[i] - across; cloth[k + 1] = p[i] + across; folds[k] = folds[k + 1] = Vector3.Cross(across, along).normalized;
                        }
                    tails.SetVertices(cloth); tails.SetNormals(folds); tails.RecalculateBounds();
                }
                blink -= dt; float shut = blink < 0f ? Mathf.Sin(Mathf.Clamp01(-blink / 0.16f) * Mathf.PI) : 0f;
                if (blink < -0.16f) blink = Random.Range(1.2f, 4.5f);
                foreach (var skin in lidded) skin.SetBlendShapeWeight(0, shut);
                for (int e = 0; e < 2; e++)
                {
                    var to = Quaternion.identity;
                    if (s.Looks)
                    {
                        var way = bones[Bones.Head].InverseTransformPoint(s.Look) - eyes[e].localPosition;
                        if (way.z > 0.1f) to = Quaternion.RotateTowards(Quaternion.identity, Quaternion.LookRotation(way), 17f);
                    }
                    eyes[e].localRotation = Quaternion.Slerp(eyes[e].localRotation, to, dt <= 0f ? 1f : 1f - Mathf.Exp(-dt * 14f));
                }
            }
        }
    }
}

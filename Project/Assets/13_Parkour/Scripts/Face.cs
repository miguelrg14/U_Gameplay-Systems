// Miguel Rodríguez Gallego
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using Gameplay.Characters;

namespace Gameplay.Parkour
{
    /// <summary> The courier's head, sculpted by Sculpt and put on the skeleton: skin, eyes, brows, lashes and cropped hair </summary>
    public sealed class Face
    {
        public sealed class Piece
        {
            public string Name;
            public List<Vector3> Points = new List<Vector3>(), Normals = new List<Vector3>();
            public List<Color> Colours = new List<Color>();
            public List<BoneWeight> Weights = new List<BoneWeight>();
            public List<int> Triangles;
            /// <summary> Only the hair: across and along each lock and a number of its own, and the way it runs </summary>
            public List<Vector4> Uv, Tangents;
            /// <summary> How far each point goes when the lids close </summary>
            public Vector3[] Shut;
        }

        /// <summary> Metres for each centimetre of the sculpture, and where its middle goes </summary>
        public readonly float Scale;
        public readonly Vector3 Origin;
        readonly Sculpt sculpt, bare;
        readonly Color skin, hair;
        readonly float neck;

        /// <summary> Cell of the mesh of the head, in centimetres </summary>
        const float Cell = 0.31f;

        public Face(Body body)
        {
            Scale = 0.01f * body.U; Origin = body.HeadMiddle + new Vector3(0f, -0.004f, 0.004f); neck = body.NeckBase.y;
            var iris = body.IrisColour.linear;
            var who = new Person { Jaw = 0.6f, Chin = 0.25f, NoseW = 0.9f, NoseL = 0f, Lips = 0.95f, Brow = 0.6f, Cheek = 0.9f, Tilt = 0.65f, Neck = 1f, BrowThick = 1.05f, LashLength = 0.7f, Iris = new Vector3(iris.r, iris.g, iris.b) };
            sculpt = new Sculpt(who); bare = new Sculpt(who) { NoEars = true };
            skin = body.SkinColour.linear; hair = body.HairColour.linear;
        }

        public Vector3 Eye(int side) => Origin + new Vector3(side * Sculpt.Eye.x, Sculpt.Eye.y, Sculpt.Eye.z) * Scale;

        static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }
        static float Bump(float x) => Mathf.Exp(-x * x);
        static float Rand(int a, int b) { float v = Mathf.Sin(a * 127.1f + b * 311.7f) * 43758.5453f; return v - Mathf.Floor(v); }

        BoneWeight Weigh(Vector3 p)
        {
            float head = Smooth(-12f, -8f, p.y + 0.35f * p.z), chest = 1f - Smooth(-15.5f, -13f, p.y);
            if (head >= 0.999f) return new BoneWeight { boneIndex0 = Bones.Head, weight0 = 1f };
            float low = (1f - head) * chest, mid = 1f - head - low;
            return head >= mid ? new BoneWeight { boneIndex0 = Bones.Head, weight0 = head, boneIndex1 = Bones.Neck, weight1 = mid, boneIndex2 = Bones.Chest, weight2 = low }
                : new BoneWeight { boneIndex0 = Bones.Neck, weight0 = mid, boneIndex1 = Bones.Head, weight1 = head, boneIndex2 = Bones.Chest, weight2 = low };
        }

        /// <summary> Where a point near the upper lid goes when the eye is closed </summary>
        Vector3 Lid(Vector3 p)
        {
            var e = new Vector3(Mathf.Abs(p.x) - Sculpt.Eye.x, p.y - Sculpt.Eye.y, p.z - Sculpt.Eye.z);
            if (e.z < 0.85f || e.x < Sculpt.InX - 0.35f || e.x > Sculpt.OutX + 0.35f || e.y > 2f) return Vector3.zero;
            float up = sculpt.LidUp(e.x), low = sculpt.LidLow(e.x);
            if (e.y < up - 0.14f) return Vector3.zero;
            float w = (1f - Smooth(0.05f, 1.1f, e.y - up)) * Smooth(Sculpt.InX - 0.35f, Sculpt.InX + 0.1f, e.x) * Smooth(Sculpt.OutX + 0.35f, Sculpt.OutX - 0.1f, e.x);
            float y = e.y - (up - low + 0.04f) * w, ball = 1.25f * 1.062f, z = Mathf.Sqrt(Mathf.Max(0.2f, ball * ball - 0.6f * e.x * e.x - y * y)) + 0.14f;
            return new Vector3(0f, y - e.y, Mathf.Max(0f, z - e.z) * w);
        }

        /// <summary> The height where hair begins, at a place on the skull; 9 where there is none </summary>
        static float Above(Vector3 p)
        {
            var q = new Vector3(p.x / 7.45f, (p.y - 3.55f) / 8.25f, (p.z + 1.2f) / 8.7f);
            float ax = Mathf.Min(Mathf.Abs(q.x), 1f);
            float front = 0.41f - 0.03f * Mathf.Exp(-q.x * q.x / 0.012f) - 0.22f * ax * ax * ax + 0.016f * Mathf.Sin(q.x * 23f) + 0.012f * Mathf.Sin(q.x * 57f);
            float side = Mathf.Lerp(-0.66f, -0.1f, Mathf.Clamp01((q.z + 0.6f) / 0.7f));
            // Behind the ears it goes on down to the nape
            side = Mathf.Lerp(side, -1.02f + 0.035f * Mathf.Sin(q.x * 31f), Smooth(-0.12f, -0.42f, q.z));
            return q.y - Mathf.Lerp(side, front, Smooth(0f, 1f, (q.z - 0.15f) / 0.6f));
        }

        public Piece Skin()
        {
            var box = new Bounds(); box.SetMinMax(new Vector3(-10f, -16.5f, -11.5f), new Vector3(10f, 12.5f, 12f));
            var patch = Gameplay.Characters.Skinner.Cover(sculpt.Head, box, Cell);
            int count = patch.Points.Count;
            var piece = new Piece { Name = "Head", Triangles = patch.Triangles, Shut = new Vector3[count] };
            var points = patch.Points.ToArray(); var normals = patch.Normals.ToArray(); var colours = new Color[count];
            var flushed = new Color(skin.r * 0.95f, skin.g * 0.56f, skin.b * 0.54f);
            var lips = new Color(skin.r * 0.82f, skin.g * 0.46f, skin.b * 0.47f);
            Parallel.For(0, count, i =>
            {
                if (patch.Twin[i] != i) return;
                var p = points[i];
                // Surface nets leaves small steps along thin grooves: bring each point onto the surface
                if (p.y > -15.7f)
                {
                    for (int q = 0; q < 3; q++) p -= sculpt.Normal(p) * Mathf.Clamp(sculpt.Head(p), -0.06f, 0.06f);
                    points[i] = p; normals[i] = sculpt.Normal(p, 0.06f);
                }
                var n = normals[i];
                float open = sculpt.Open(p, n) * sculpt.Shade(p), x = Mathf.Abs(p.x);
                var c = Color.Lerp(skin, flushed, sculpt.Flush(p));
                c = Color.Lerp(c, lips, sculpt.LipMask(p) * 0.85f);
                // The shadow of a shaved beard: jaw, chin and above the lips
                float beard = Smooth(-4.4f, -6f, p.y - 0.12f * x) * Smooth(-12f, -10.4f, p.y) * Smooth(0.5f, 3.5f, p.z) * (1f - sculpt.LipMask(p));
                c = Color.Lerp(c, Color.Lerp(skin, hair, 0.7f), beard * 0.3f);
                // Roots darken the skin where hair grows
                c = Color.Lerp(c, Color.Lerp(hair, skin, 0.18f), Smooth(-0.02f, 0.1f, Above(p)) * 0.92f);
                c *= Mathf.Lerp(0.5f, 1f, Mathf.Clamp01(open * 1.8f));
                c.a = Mathf.Clamp01(open); colours[i] = c;
            });
            for (int i = 0; i < count; i++)
            {
                int t = patch.Twin[i];
                if (t != i) { var p = points[t]; var n = normals[t]; points[i] = new Vector3(-p.x, p.y, p.z); normals[i] = new Vector3(-n.x, n.y, n.z); colours[i] = colours[t]; }
            }
            for (int i = 0; i < count; i++)
            {
                piece.Points.Add(Origin + points[i] * Scale); piece.Weights.Add(Weigh(points[i])); piece.Shut[i] = Lid(points[i]) * Scale;
            }
            piece.Normals.AddRange(normals); piece.Colours.AddRange(colours);
            return piece;
        }

        public Piece Brows()
        {
            var soup = sculpt.Brows();
            var piece = new Piece { Name = "Brows", Triangles = soup.Triangles, Shut = new Vector3[soup.Points.Count] };
            var dark = hair * 0.55f;
            for (int i = 0; i < soup.Points.Count; i++)
            {
                var p = soup.Points[i]; var c = dark * Mathf.Clamp01(soup.Colours[i].x + 0.15f); c.a = 0.8f;
                piece.Points.Add(Origin + p * Scale); piece.Normals.Add(soup.Normals[i]); piece.Colours.Add(c);
                piece.Weights.Add(new BoneWeight { boneIndex0 = Bones.Head, weight0 = 1f });
                // only the lashes, which stand ahead of the eye, go with the lid
                if (p.y < 0.9f) piece.Shut[i] = Lid(new Vector3(p.x, Mathf.Min(p.y, sculpt.LidUp(Mathf.Abs(p.x) - Sculpt.Eye.x) + 0.05f), p.z)) * Scale;
            }
            return piece;
        }

        /// <summary> An eye about its own middle, in metres </summary>
        public (List<Vector3> points, List<Vector3> normals, List<Color> colours, List<int> faces) Ball(int side)
        {
            var soup = sculpt.Eye1(side);
            var points = new List<Vector3>(); var colours = new List<Color>();
            for (int i = 0; i < soup.Points.Count; i++) { var c = soup.Colours[i]; points.Add(soup.Points[i] * Scale); colours.Add(new Color(c.x * 0.8f, c.y * 0.8f, c.z * 0.8f, 0.9f)); }
            return (points, soup.Normals, colours, soup.Triangles);
        }

        Vector3 Onto(Vector3 p, float lift, out Vector3 n)
        {
            for (int k = 0; k < 5; k++) { n = bare.Normal(p); p -= n * (bare.Head(p) - lift); }
            n = bare.Normal(p); return p;
        }

        /// <summary> Short locks from roots spread over the skull, combed back from a lifted front, each a tapering ribbon </summary>
        public Piece Hair()
        {
            const int Roots = 4300, Steps = 3;
            var middle = new Vector3(0f, 3.55f, -1.2f);
            var ways = new Vector3[Roots][]; var up = new Vector3[Roots][];
            Parallel.For(0, Roots, k =>
            {
                // Evenly over a ball, a golden turn apart
                float y = 1f - 1.93f * (k + 0.5f) / Roots, ring = Mathf.Sqrt(1f - y * y), a = k * 2.39996f;
                var way = new Vector3(ring * Mathf.Sin(a), y, ring * Mathf.Cos(a));
                if (Above(middle + Vector3.Scale(way, new Vector3(7.45f, 8.25f, 8.7f))) < -0.06f) return;
                float far = 13f; while (far > 3f && bare.Head(middle + way * far) > 0.05f) far -= Mathf.Max(0.05f, bare.Head(middle + way * far) * 0.6f);
                var p = Onto(middle + way * far, 0.03f, out var n);
                float above = Above(p);
                if (above < 0.005f) return;
                // How much this is the front of the top, where it stands up
                float front = Smooth(0.5f, 5f, p.z) * Smooth(5.5f, 9f, p.y), top = Smooth(4f, 10f, p.y), edge = Smooth(0f, 0.18f, above);
                // Short and flat at the nape, combed straight down
                float nape = Smooth(1f, -3f, p.y) * Smooth(-2f, -5f, p.z);
                float clump = Rand(k / 3, 5);
                var comb = new Vector3(Mathf.Sign(p.x + 2.2f) * (0.25f + 0.5f * (1f - top)), -0.45f - 0.5f * (1f - top), -1f);
                comb = Vector3.Lerp(comb, new Vector3(0.55f, 0.5f, -0.8f), front);
                comb = Vector3.Lerp(comb, new Vector3(0f, -1f, -0.1f), nape);
                comb += new Vector3(Rand(k, 1) - 0.5f, Rand(k, 2) - 0.5f, Rand(k, 3) - 0.5f) * 0.55f + new Vector3(Mathf.Sin(clump * 40f), Mathf.Cos(clump * 27f), 0f) * 0.25f;
                float length = (1.1f + 1.7f * top + 1.6f * front) * (0.75f + 0.55f * Rand(k, 4)) * (0.35f + 0.65f * edge);
                float rise = (0.12f + 0.42f * top + 1.25f * front) * (0.5f + 0.9f * clump) * (0.3f + 0.7f * edge);
                var at = new Vector3[Steps + 1]; var ns = new Vector3[Steps + 1]; at[0] = p; ns[0] = n;
                for (int i = 1; i <= Steps; i++)
                {
                    float f = i / (float)Steps;
                    var d = comb - ns[i - 1] * Vector3.Dot(comb, ns[i - 1]);
                    at[i] = Onto(at[i - 1] + d.normalized * (length / Steps), 0.03f + rise * Mathf.Sin(f * 2.2f), out ns[i]);
                }
                ways[k] = at; up[k] = ns;
            });
            var piece = new Piece { Name = "Hair", Triangles = new List<int>(), Uv = new List<Vector4>(), Tangents = new List<Vector4>() };
            for (int k = 0; k < Roots; k++)
            {
                var at = ways[k]; if (at == null) continue;
                float tone = 0.7f + 0.7f * Rand(k / 3, 8) + 0.25f * Rand(k, 9), seed = Rand(k, 7), width = 0.46f + 0.32f * Rand(k, 6);
                width *= 0.22f + 0.78f * Smooth(0f, 0.2f, Above(at[0]));
                for (int i = 0; i <= Steps; i++)
                {
                    float f = i / (float)Steps;
                    var along = (at[Mathf.Min(i + 1, Steps)] - at[Mathf.Max(i - 1, 0)]).normalized;
                    var side = Vector3.Cross(up[k][i], along).normalized * (width * 0.5f * (1f - 0.75f * f * f));
                    for (int e = -1; e <= 1; e += 2)
                    {
                        var c = hair * tone * (0.75f + 0.45f * f); c.a = 0.45f + 0.55f * Smooth(0f, 0.6f, f);
                        piece.Points.Add(Origin + (at[i] + side * e) * Scale); piece.Normals.Add(up[k][i]); piece.Colours.Add(c);
                        piece.Weights.Add(new BoneWeight { boneIndex0 = Bones.Head, weight0 = 1f });
                        piece.Uv.Add(new Vector4(e * 0.5f + 0.5f, f, seed, 0f)); piece.Tangents.Add(new Vector4(along.x, along.y, along.z, 1f));
                    }
                    if (i == 0) continue;
                    int q = piece.Points.Count - 2;
                    piece.Triangles.Add(q - 2); piece.Triangles.Add(q - 1); piece.Triangles.Add(q); piece.Triangles.Add(q - 1); piece.Triangles.Add(q + 1); piece.Triangles.Add(q);
                }
            }
            return piece;
        }
    }
}

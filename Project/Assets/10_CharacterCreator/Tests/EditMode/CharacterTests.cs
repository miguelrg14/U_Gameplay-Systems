// Miguel Rodríguez Gallego
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Gameplay.Characters.Tests
{
    public class CharacterTests
    {
        static IEnumerable<Genes> People()
        {
            var r = new System.Random(3);
            yield return new Genes();
            var small = new Genes();
            var big = new Genes();
            for (int i = 0; i < Genes.Shape; i++) { small.Values[i] = 0f; big.Values[i] = 1f; }
            yield return small;
            yield return big;
            for (int i = 0; i < 4; i++) yield return Genes.Anyone(r);
        }

        [Test]
        public void ABall_IsCoveredByAClosedSurfaceOfItsSize()
        {
            var patch = Skinner.Cover(p => (p - new Vector3(0f, 1f, 0f)).magnitude - 0.3f, new Bounds(new Vector3(0f, 1f, 0f), Vector3.one * 0.7f), 0.03f);
            float volume = 0f;
            var edges = new Dictionary<(int, int), int>();
            for (int i = 0; i < patch.Triangles.Count; i += 3)
            {
                int a = patch.Triangles[i], b = patch.Triangles[i + 1], c = patch.Triangles[i + 2];
                volume += Vector3.Dot(patch.Points[a], Vector3.Cross(patch.Points[b], patch.Points[c])) / 6f;
                foreach (var (u, v) in new[] { (a, b), (b, c), (c, a) }) edges[(u, v)] = edges.TryGetValue((u, v), out int n) ? n + 1 : 1;
            }
            foreach (var e in edges) Assert.IsTrue(e.Value == 1 && edges.ContainsKey((e.Key.Item2, e.Key.Item1)), "Each edge joins two faces that turn the same way");
            Assert.AreEqual(4f / 3f * Mathf.PI * 0.027f, Mathf.Abs(volume), 0.0025f);
            foreach (var p in patch.Points) Assert.AreEqual(0.3f, (p - Vector3.up).magnitude, 0.003f);
        }

        [Test]
        public void SkippingBlocks_LosesNothing()
        {
            var body = new Body(new Genes());
            foreach (var layer in body.Layers)
            {
                if (layer.Name != "Head" && layer.Name != "Shirt" && layer.Name != "Boots") continue;
                float cell = layer.Cell * 2f;
                var patch = Skinner.Cover(layer.Field, layer.Box, cell);
                int all = Mathf.CeilToInt(layer.Box.size.x / cell) * Mathf.CeilToInt(layer.Box.size.y / cell) * Mathf.CeilToInt(layer.Box.size.z / cell);
                // Twice as many blocks looked at must find the same surface
                var careful = Skinner.Cover(p => layer.Field(p) * 0.4f, layer.Box, cell);
                Assert.AreEqual(careful.Points.Count, patch.Points.Count, layer.Name);
                TestContext.WriteLine($"{layer.Name}: asked {patch.Asked} times of {all}");
            }
        }

        [Test]
        public void EveryoneIsAsTallAsTheirGenesSay_AndStandsOnTheFloor()
        {
            foreach (var g in People())
            {
                var b = new Body(g);
                Assert.Less(b.SkinAt(new Vector3(0f, b.Height - 0.012f, 0f)), 0f);
                Assert.Greater(b.SkinAt(new Vector3(0f, b.Height + 0.02f, 0f)), 0f);
                Assert.Less(b.SkinAt(new Vector3(b.Ankle.x, 0.02f, 0.02f)), 0f);
                Assert.Greater(b.SkinAt(new Vector3(b.Ankle.x, -0.02f, 0.02f)), 0f);
            }
        }

        [Test]
        public void ClothesFitEveryone_NoSkinComesThrough()
        {
            foreach (var g in People())
                foreach (Outfit o in System.Enum.GetValues(typeof(Outfit)))
                {
                    g.Outfit = o;
                    var b = new Body(g);
                    var shirt = b.Layers.Find(l => l.Name == "Shirt" || l.Name == "Mail" || l.Name == "Robe");
                    var trousers = b.Layers.Find(l => l.Name == "Trousers");
                    for (int i = 0; i < 40; i++)
                    {
                        // From outside in towards the trunk, cloth comes before skin
                        float a = i * 0.7f, y = Mathf.Lerp(b.Hip.y + 0.06f, b.Shoulder.y - 0.14f, i / 40f);
                        Vector3 way = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)), from = new Vector3(0f, y, 0f);
                        float t = 0.05f;
                        while (t < 0.5f && b.SkinAt(from + way * t) < 0f) t += 0.004f;
                        Assert.Less(shirt.Field(from + way * t), 0f, $"{o} at {y:0.00}, {a:0.0}");
                    }
                    if (trousers == null) continue;
                    Vector3 shin = Vector3.Lerp(b.Hip, b.Knee, 0.6f);
                    float r = 0f;
                    while (r < 0.2f && b.SkinAt(shin + Vector3.right * r) < 0f) r += 0.003f;
                    Assert.Less(trousers.Field(shin + Vector3.right * r), 0f, o.ToString());
                }
        }

        [Test]
        public void EveryPointHangsFromBones_AndOnesOfItsOwnSide()
        {
            var b = new Body(new Genes());
            foreach (var layer in b.Layers)
                foreach (var p in Skinner.Cover(layer.Field, layer.Box, layer.Cell * 2.2f).Points)
                {
                    var w = b.Weigh(p);
                    Assert.AreEqual(1f, w.weight0 + w.weight1 + w.weight2 + w.weight3, 1e-3f);
                    if (Mathf.Abs(p.x) < 0.01f) continue;
                    Assert.IsTrue(w.boneIndex0 < 5 || ((Bone)w.boneIndex0).ToString().EndsWith(p.x > 0f ? "R" : "L"));
                }
        }

        [Test]
        public void PullingAPoint_BringsTheSkinToTheHand()
        {
            var genes = new Genes();
            var body = new Body(genes);
            var cases = new (Vector3 from, Vector3 way, float by, Gene gene)[]
            {
                (body.HeadMiddle + new Vector3(0f, -0.034f, 0.4f), Vector3.back, 0.005f, Gene.NoseLength),
                (body.HeadMiddle + new Vector3(0.4f, 0.026f, -0.02f), Vector3.left, 0.003f, Gene.Ears),
                (new Vector3(0f, body.Waist.y, 1f), Vector3.back, 0.02f, Gene.Weight),
            };
            foreach (var c in cases)
            {
                Assert.IsTrue(Grab.Hit(body, new Ray(c.from, c.way), out var at), c.gene.ToString());
                var grab = new Grab(genes, body, at);
                Assert.AreEqual(c.gene, grab.Main);
                var to = new Genes();
                grab.Pull(genes, to, -c.way * c.by);
                Assert.AreEqual(0f, new Body(to).SkinAt(at - c.way * c.by), 0.35f * c.by, c.gene.ToString());
            }
        }

        [Test]
        public void SomeoneGoesIntoALineOfTextAndBack()
        {
            var r = new System.Random(8);
            for (int i = 0; i < 20; i++)
            {
                var g = Genes.Anyone(r);
                var back = Genes.Read(g.Code());
                Assert.IsNotNull(back);
                Assert.AreEqual(g.Code(), back.Code());
                for (int k = 0; k < Genes.Count; k++) Assert.AreEqual(g.Values[k], back.Values[k], 0.5f / 255f + 1e-4f);
            }
            Assert.IsNull(Genes.Read("nobody"));
            Assert.IsNull(Genes.Read(null));
        }

        [Test]
        public void Children_TakeAfterTheirParents()
        {
            var r = new System.Random(2);
            float near = 0f, far = 0f;
            for (int i = 0; i < 200; i++)
            {
                Genes a = Genes.Anyone(r), b = Genes.Anyone(r), c = Genes.Child(a, b, r), other = Genes.Anyone(r);
                for (int k = 0; k < Genes.Shape; k++)
                {
                    near += Mathf.Min(Mathf.Abs(c.Values[k] - a.Values[k]), Mathf.Abs(c.Values[k] - b.Values[k]));
                    far += Mathf.Min(Mathf.Abs(other.Values[k] - a.Values[k]), Mathf.Abs(other.Values[k] - b.Values[k]));
                    Assert.LessOrEqual(c.Values[k], Mathf.Max(a.Values[k], b.Values[k]) + 0.07f);
                }
            }
            Assert.Less(near, far * 0.5f);
        }
    }
}

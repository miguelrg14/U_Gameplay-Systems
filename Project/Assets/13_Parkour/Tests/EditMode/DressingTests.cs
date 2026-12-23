// Miguel Rodríguez Gallego
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Gameplay.Parkour.Tests
{
    public class DressingTests
    {
        [Test]
        public void TheDressingLeavesEveryHoldAsTheFinderReadIt()
        {
            var place = Place.Monastery(); var w = place.World; var ledges = LedgeFinder.Find(w); var g = new Graph(); var run = g.Build(w, ledges, place.Ropes, 1e9f); while (run.MoveNext()) { }
            var grips = g.Nodes.Where(n => n.Ledge != null).Select(n => n.Grip).ToList();
            float worst = 0f; int checked_ = 0, stone = 0; string where = "";
            foreach (var s in w.Stones)
            {
                var soup = new Pile(); Masonry.Dress(w, s, ledges, soup); stone += soup.Triangles;
                for (int i = 0; i < soup.Points.Count; i++)
                {
                    var p = soup.Points[i]; if (!grips.Any(x => (x - p).sqrMagnitude < 1.5f * 1.5f) && !grips.Any(x => (x + Vector3.down * 1.5f - p).sqrMagnitude < 1f)) continue;
                    // how far from the face of the box, inside or out
                    var q = s.Local(p); float far = s.Distance(p); if (far <= 0f) far = Mathf.Min(s.Half.x - Mathf.Abs(q.x), Mathf.Min(s.Half.y - Mathf.Abs(q.y), s.Half.z - Mathf.Abs(q.z)));
                    checked_++; if (far > worst) { worst = far; where = $"{s.Name} at {p}"; }
                }
            }
            var d = Dressing.Monastery(ledges); var deco = d.Stone.Values.Concat(d.Leaf.Values).ToList();
            TestContext.WriteLine($"dressing: {checked_} points by the holds, worst {worst * 100f:0.00} cm ({where}); {stone} triangles of stone, {d.Stone.Values.Sum(x => x.Triangles)} of ruin, {d.Leaf.Values.Sum(x => x.Triangles)} of leaf and cloth");
            Assert.Greater(checked_, 500); Assert.LessOrEqual(worst, Masonry.Allowed);
            // the ochre strips are tied on the holds on purpose: cloth only, so only the stone is held to this
            int hiding = d.Stone.Values.Sum(x => x.Points.Count(p => Masonry.InTheWay(ledges, p)));
            Assert.AreEqual(0, hiding);
            Assert.Less(stone + deco.Sum(x => x.Triangles), 150000);
        }
    }
}

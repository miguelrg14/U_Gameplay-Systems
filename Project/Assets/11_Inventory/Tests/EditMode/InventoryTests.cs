// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Gameplay.Inventory.Tests
{
    public class InventoryTests
    {
        /// <summary> Every cell belongs to who says it does, and nobody lies on anybody </summary>
        static void Sound(Bag b)
        {
            int covered = 0;
            foreach (var i in b.Items)
            {
                Assert.That(i.Count, NUnit.Framework.Is.InRange(1, i.Kind.Stack), i.Name);
                foreach (var c in i.Kind.Cells[i.Turn]) { Assert.That(b.At(i.X + c.x, i.Y + c.y), Is.SameAs(i)); covered++; }
            }
            int full = 0;
            for (int y = 0; y < b.H; y++) for (int x = 0; x < b.W; x++) if (b.At(x, y) != null) full++;
            Assert.That(full, Is.EqualTo(covered)); Assert.That(b.Free, Is.EqualTo(b.W * b.H - full));
        }

        static int[] Tally(Item hand, params Bag[] bags)
        {
            var n = new int[Goods.All.Count];
            foreach (var b in bags) foreach (var i in b.Items) n[i.Kind.Id] += i.Count;
            if (hand != null) n[hand.Kind.Id] += hand.Count;
            return n;
        }

        static Bag Full(int seed, out Chests chests)
        {
            var b = new Bag(10, 8); chests = new Chests(seed);
            for (int k = 0; k < 40; k++) b.Add(chests.One());
            return b;
        }

        [Test]
        public void FourTurnsLeaveAThingAsItWas_AndNeverChangeHowMuchItCovers()
        {
            foreach (var k in Goods.All)
                for (int t = 0; t < 4; t++)
                {
                    Assert.That(new HashSet<Vector2Int>(k.Cells[t]).Count, Is.EqualTo(k.Area));
                    foreach (var c in k.Cells[t])
                    {
                        Assert.That(c.x >= 0 && c.y >= 0 && c.x < k.Size[t].x && c.y < k.Size[t].y, k.Name);
                        Assert.That(k.Cells[(t + 1) % 4], Does.Contain(new Vector2Int(k.Size[t].y - 1 - c.y, c.x)));
                    }
                }
            Assert.That(Goods.Shield.Turns, Is.EqualTo(1)); Assert.That(Goods.Sword.Turns, Is.EqualTo(2)); Assert.That(Goods.Axe.Turns, Is.EqualTo(4));
        }

        [Test]
        public void MovingThingsAbout_NothingIsLostNorDoubled()
        {
            for (int seed = 0; seed < 20; seed++)
            {
                var a = Full(seed, out _); var b = new Bag(6, 8); Item hand = null; var random = new System.Random(seed);
                var tally = Tally(null, a, b); int swaps = 0;
                for (int k = 0; k < 1500; k++)
                {
                    var bag = random.Next(2) == 0 ? a : b;
                    if (hand == null) { var i = bag.At(random.Next(bag.W), random.Next(bag.H)); if (i == null) continue; if (random.Next(4) == 0) hand = bag.Split(i); else { bag.Take(i); hand = i; } }
                    else { hand.Turn = random.Next(4); if (bag.Place(ref hand, random.Next(-1, bag.W), random.Next(-1, bag.H)) == Put.Swapped) swaps++; }
                    if (k % 50 == 0) a.Sort(3, k);
                    Sound(a); Sound(b);
                    Assert.That(Tally(hand, a, b), Is.EqualTo(tally));
                }
                Assert.That(swaps, Is.GreaterThan(10));
            }
        }

        [Test]
        public void TidyingLosesNothing_AndNeverMakesTheGapSmaller()
        {
            int before = 0, after = 0;
            for (int seed = 0; seed < 60; seed++)
            {
                var b = Full(seed, out _); var random = new System.Random(seed);
                while (b.Free < 28) b.Take(b.Items[random.Next(b.Items.Count)]); // holes here and there
                var tally = Tally(null, b); int gap = b.Gap();
                b.Sort();
                Sound(b); Assert.That(Tally(null, b), Is.EqualTo(tally)); Assert.That(b.Gap(), Is.GreaterThanOrEqualTo(gap));
                before += gap; after += b.Gap();
            }
            TestContext.WriteLine($"Biggest gap on average: {before / 60f:0.0} cells before, {after / 60f:0.0} after");
            Assert.That(after, Is.GreaterThan(before * 1.5f));
        }

        [Test]
        public void TheGapIsTheOneCountedByHand()
        {
            for (int seed = 0; seed < 20; seed++)
            {
                var b = Full(seed, out _); var random = new System.Random(seed);
                for (int k = 0; k < 6; k++) b.Take(b.Items[random.Next(b.Items.Count)]);
                int best = 0;
                for (int x = 0; x < b.W; x++) for (int y = 0; y < b.H; y++) for (int w = 1; x + w <= b.W; w++) for (int h = 1; y + h <= b.H; h++)
                {
                    bool empty = true;
                    for (int i = 0; i < w && empty; i++) for (int j = 0; j < h; j++) if (b.At(x + i, y + j) != null) { empty = false; break; }
                    if (empty) best = Math.Max(best, w * h);
                }
                Assert.That(b.Gap(), Is.EqualTo(best));
            }
        }

        [Test]
        public void ASword_StartsAtTheOre()
        {
            var b = new Bag(10, 8);
            b.Add(new Item(Goods.Ore, 3)); b.Add(new Item(Goods.Ingot, 1)); b.Add(new Item(Goods.Stick, 2)); b.Add(new Item(Goods.Hide, 1));
            var plan = b.Plan(Goods.For(Goods.Sword));
            Assert.That(plan.Count, Is.EqualTo(2)); Assert.That(plan[0].Makes, Is.SameAs(Goods.Ingot));
            Assert.That(b.Craft(Goods.For(Goods.Sword)), Is.Not.Null);
            Sound(b);
            Assert.That((b.Count(Goods.Ore), b.Count(Goods.Ingot), b.Count(Goods.Stick), b.Count(Goods.Hide), b.Count(Goods.Sword)), Is.EqualTo((1, 0, 1, 0, 1)));
            var missing = new Dictionary<Kind, int>();
            Assert.That(b.Plan(Goods.For(Goods.Sword), missing), Is.Null);
            Assert.That(missing[Goods.Ore], Is.EqualTo(3)); Assert.That(missing[Goods.Hide], Is.EqualTo(1));
        }

        [Test]
        public void WhatIsMadeCostsWhatItSays_AndWithoutRoomNothingHappens()
        {
            int made = 0, refused = 0;
            for (int seed = 0; seed < 60; seed++)
            {
                var b = Full(seed, out _);
                foreach (var r in Goods.Recipes)
                {
                    var plan = b.Plan(r);
                    if (plan == null) { Assert.That(b.Craft(r), Is.Null); continue; }
                    var want = Tally(null, b);
                    foreach (var s in plan) { foreach (var (kind, count) in s.Needs) want[kind.Id] -= count; want[s.Makes.Id]++; }
                    var was = Tally(null, b);
                    bool ok = b.Craft(r) != null;
                    if (ok) made++; else refused++;
                    Sound(b); Assert.That(Tally(null, b), Is.EqualTo(ok ? want : was));
                }
            }
            Assert.That(made, Is.GreaterThan(50));
            // One that cannot fit: the bag is all daggers but for the cells of what it is made from
            var full = new Bag(2, 3);
            full.Add(new Item(Goods.Ore, 10)); full.Add(new Item(Goods.Ore, 10)); full.Add(new Item(Goods.Stick, 8)); full.Add(new Item(Goods.Dagger));
            Assert.That(full.Craft(Goods.For(Goods.Ingot)), Is.Null);
            Assert.That(full.Count(Goods.Ore), Is.EqualTo(20)); Sound(full);
            TestContext.WriteLine($"{made} made, {refused} without room");
        }

        [Test]
        public void ThingsComeOutAsOftenAsTheTablesSay()
        {
            const int n = 400000;
            var c = new Chests(11); var seen = new int[Goods.All.Count]; double sum = 0;
            for (int i = 0; i < n; i++) seen[c.One().Kind.Id]++;
            foreach (var k in Goods.All)
            {
                double p = Chests.ChanceOf(k); sum += p;
                Assert.That(seen[k.Id] / (double)n, Is.EqualTo(p).Within(4.5 * Math.Sqrt(p * (1 - p) / n) + 1e-9), k.Name);
            }
            Assert.That(sum, Is.EqualTo(1).Within(1e-9));
        }

        [Test]
        public void ATableWithAnything_GivesEachItsShare()
        {
            var random = new System.Random(2);
            for (int k = 0; k < 20; k++)
            {
                var e = new (int, double)[1 + random.Next(12)];
                for (int i = 0; i < e.Length; i++) e[i] = (i, i == 0 ? 1 : random.Next(3) == 0 ? 0 : random.NextDouble() * 50);
                var t = new Table<int>(e); var seen = new int[e.Length]; const int n = 40000;
                for (int i = 0; i < n; i++) seen[t.Pick(random)]++;
                for (int i = 0; i < e.Length; i++) { double p = t.Chance[i]; Assert.That(seen[i] / (double)n, Is.EqualTo(p).Within(5 * Math.Sqrt(p * (1 - p) / n) + 1e-9)); }
            }
            Assert.Throws<ArgumentException>(() => new Table<int>((1, 0)));
        }

        [Test]
        public void LuckThatRemembers_KeepsThePromise_AndNobodyWaitsForEver()
        {
            Chests.Waits(false, 1000000, 10, 16, 5, out double plain, out int longest);
            Chests.Waits(true, 1000000, 10, 16, 5, out double patient, out int wait);
            TestContext.WriteLine($"Plain {plain:P2}, longest {longest}. Remembers {patient:P2}, longest {wait}");
            Assert.That(plain, Is.EqualTo(Chests.Fabled).Within(0.0007)); Assert.That(patient, Is.EqualTo(Chests.Fabled).Within(0.0005));
            Assert.That(wait, Is.LessThanOrEqualTo(new Patience(Chests.Fabled).Longest)); Assert.That(wait, Is.LessThan(longest / 2));
            foreach (double p in new[] { 0.05, 0.25, 0.5, 0.8 })
            {
                var luck = new Patience(p); var random = new System.Random(1); int hits = 0;
                for (int i = 0; i < 200000; i++) if (luck.Try(random)) hits++;
                Assert.That(hits / 200000.0, Is.EqualTo(p).Within(0.004), $"{p}");
            }
        }

        [Test]
        public void RarerIsWorthMore_AndHasAsManyMarksAsItShould()
        {
            var random = new System.Random(4); var worth = new double[4];
            for (int i = 0; i < 4000; i++) { var item = new Item(Goods.Sword); Goods.Mark(item, (Rarity)(i % 4), random); Assert.That(item.Marks.Count, Is.EqualTo(i % 4)); worth[i % 4] += item.Worth; }
            Assert.That(worth, Is.Ordered);
        }
    }
}

// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Gameplay.Inventory
{
    public enum Put { No, Placed, Merged, Swapped }

    /// <summary>
    ///     A bag of cells where things have a shape. Whatever is asked of it either happens whole or does not happen:
    ///     nothing is ever lost, doubled or on top of something else
    /// </summary>
    public sealed class Bag
    {
        public readonly int W, H;
        public readonly List<Item> Items = new List<Item>();
        readonly Item[,] cells;

        public Bag(int w, int h) { W = w; H = h; cells = new Item[w, h]; }

        public Item At(int x, int y) => x < 0 || y < 0 || x >= W || y >= H ? null : cells[x, y];

        public int Free { get { int n = W * H; foreach (var i in Items) n -= i.Kind.Area; return n; } }

        public int Count(Kind kind) { int n = 0; foreach (var i in Items) if (i.Kind == kind) n += i.Count; return n; }

        public bool Fits(Kind kind, int x, int y, int turn, Item not = null)
        {
            foreach (var c in kind.Cells[turn])
            {
                int cx = x + c.x, cy = y + c.y;
                if (cx < 0 || cy < 0 || cx >= W || cy >= H) return false;
                if (cells[cx, cy] != null && cells[cx, cy] != not) return false;
            }
            return true;
        }

        void Fill(Item item, Item with) { foreach (var c in item.Kind.Cells[item.Turn]) cells[item.X + c.x, item.Y + c.y] = with; }

        void Lay(Item item, int x, int y, int turn) { item.X = x; item.Y = y; item.Turn = turn; Items.Add(item); Fill(item, item); }

        public void Take(Item item) { if (Items.Remove(item)) Fill(item, null); }

        static bool Joins(Item a, Item b) => a.Kind == b.Kind && a.Kind.Stack > 1;

        /// <summary> What putting it there would do, without doing it </summary>
        public Put Would(Item item, int x, int y, out Item other)
        {
            other = null;
            foreach (var c in item.Kind.Cells[item.Turn])
            {
                int cx = x + c.x, cy = y + c.y;
                if (cx < 0 || cy < 0 || cx >= W || cy >= H) return Put.No;
                var there = cells[cx, cy];
                if (there == null || there == other) continue;
                if (other != null) return Put.No; // two things in the way
                other = there;
            }
            if (other == null) return Put.Placed;
            if (Joins(item, other)) return other.Count < other.Kind.Stack ? Put.Merged : Put.No;
            return Put.Swapped;
        }

        /// <summary> Puts what the hand holds, and leaves in the hand what the hand has afterwards </summary>
        public Put Place(ref Item hand, int x, int y)
        {
            var what = Would(hand, x, y, out var other);
            switch (what)
            {
                case Put.Placed: Lay(hand, x, y, hand.Turn); hand = null; break;
                case Put.Merged:
                    int n = Math.Min(hand.Count, other.Kind.Stack - other.Count);
                    other.Count += n; hand.Count -= n;
                    if (hand.Count == 0) hand = null;
                    break;
                case Put.Swapped: Take(other); Lay(hand, x, y, hand.Turn); hand = other; break;
            }
            return what;
        }

        /// <summary> Finds a place for all of it: piles first, then the first gap where it fits, turned if need be. True if nothing is left out </summary>
        public bool Add(Item item)
        {
            if (item.Kind.Stack > 1)
                foreach (var i in Items)
                {
                    if (i.Kind != item.Kind) continue;
                    int n = Math.Min(item.Count, i.Kind.Stack - i.Count);
                    i.Count += n; item.Count -= n;
                    if (item.Count == 0) return true;
                }
            for (int t = 0; t < item.Kind.Turns; t++)
            {
                int turn = (item.Turn + t) % 4;
                for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) if (Fits(item.Kind, x, y, turn)) { Lay(item, x, y, turn); return true; }
            }
            return false;
        }

        public Item Split(Item item)
        {
            if (item.Count < 2) return null;
            var half = new Item(item.Kind, item.Count / 2) { Turn = item.Turn, Seen = item.Seen, Placed = item.Placed };
            item.Count -= half.Count;
            return half;
        }

        // ───────────────────────────── As it was ─────────────────────────────

        public (Item item, int count, int x, int y, int turn)[] Remember()
        {
            var r = new (Item, int, int, int, int)[Items.Count];
            for (int i = 0; i < r.Length; i++) { var a = Items[i]; r[i] = (a, a.Count, a.X, a.Y, a.Turn); }
            return r;
        }

        public void Restore((Item item, int count, int x, int y, int turn)[] was)
        {
            Items.Clear(); Array.Clear(cells, 0, cells.Length);
            foreach (var (item, count, x, y, turn) in was) { item.Count = count; Lay(item, x, y, turn); }
        }

        // ───────────────────────────── Tidying ─────────────────────────────

        /// <summary> The biggest rectangle of empty cells: what tidying is for </summary>
        public int Gap()
        {
            int best = 0; var high = new int[W];
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++) high[x] = cells[x, y] == null ? high[x] + 1 : 0;
                for (int x = 0; x < W; x++) { int low = int.MaxValue; for (int k = x; k < W && high[k] > 0; k++) { low = Math.Min(low, high[k]); best = Math.Max(best, low * (k - x + 1)); } }
            }
            return best;
        }

        /// <summary>
        ///     Joins piles and packs everything again. Fitting shapes in a box has no quick perfect answer, so it tries
        ///     several orders, biggest first and then shuffled, and keeps the one that leaves the biggest gap. If none
        ///     is better than what there was, nothing moves
        /// </summary>
        public bool Sort(int tries = 24, int seed = 1)
        {
            var before = Remember(); int gap = Gap();
            for (int i = 0; i < Items.Count; i++)
                for (int k = Items.Count - 1; k > i; k--)
                {
                    Item a = Items[i], b = Items[k];
                    if (!Joins(a, b)) continue;
                    int n = Math.Min(b.Count, a.Kind.Stack - a.Count);
                    a.Count += n; b.Count -= n;
                    if (b.Count == 0) Take(b);
                }
            // Joining piles never hurts: the worst that can happen from here is staying like this
            var best = Remember(); int bestGap = Gap(); bool better = bestGap > gap || best.Length < before.Length;
            var order = new List<Item>(Items); var keys = new Dictionary<Item, float>(); var random = new System.Random(seed);
            for (int t = 0; t < tries; t++)
            {
                foreach (var i in order) { var s = i.Kind.Size[0]; keys[i] = i.Kind.Area * 10f + Math.Max(s.x, s.y) * 5f + (i.Kind.Turns == 4 ? 8f : 0f) + (t == 0 ? 0f : (float)random.NextDouble() * 6f * t) + i.Kind.Id * 0.01f; }
                order.Sort((a, b) => keys[b].CompareTo(keys[a]));
                Items.Clear(); Array.Clear(cells, 0, cells.Length);
                bool all = true;
                foreach (var i in order) if (!Snug(i)) { all = false; break; }
                if (!all) continue;
                int g = Gap();
                if (g > bestGap) { bestGap = g; best = Remember(); better = true; }
            }
            Restore(best);
            return better;
        }

        /// <summary> Where it touches most of what is already there and of the walls </summary>
        bool Snug(Item item)
        {
            int best = int.MinValue, bx = 0, by = 0, bt = 0;
            for (int t = 0; t < item.Kind.Turns; t++)
                for (int x = 0; x < W; x++) for (int y = 0; y < H; y++)
                {
                    if (!Fits(item.Kind, x, y, t)) continue;
                    int touch = 0;
                    foreach (var c in item.Kind.Cells[t])
                        for (int d = 0; d < 4; d++)
                        {
                            int nx = x + c.x + (d == 0 ? 1 : d == 1 ? -1 : 0), ny = y + c.y + (d == 2 ? 1 : d == 3 ? -1 : 0);
                            if (nx < 0 || ny < 0 || nx >= W || ny >= H || cells[nx, ny] != null) touch++;
                        }
                    int score = touch * 6 - x * 4 - y;
                    if (score > best) { best = score; bx = x; by = y; bt = t; }
                }
            if (best == int.MinValue) return false;
            Lay(item, bx, by, bt);
            return true;
        }

        // ───────────────────────────── Making ─────────────────────────────

        /// <summary>
        ///     What has to be made, in order, to end up with one of something: a sword with no ingots starts at the ore.
        ///     Null if something is missing, and then it says what
        /// </summary>
        public List<Recipe> Plan(Recipe goal, Dictionary<Kind, int> missing = null)
        {
            var have = new Dictionary<Kind, int>();
            foreach (var i in Items) { have.TryGetValue(i.Kind, out int n); have[i.Kind] = n + i.Count; }
            var steps = new List<Recipe>(); bool ok = true;
            void Make(Recipe r)
            {
                foreach (var (kind, count) in r.Needs)
                    for (int k = 0; k < count; k++)
                    {
                        have.TryGetValue(kind, out int n);
                        if (n > 0) { have[kind] = n - 1; continue; }
                        var how = Goods.For(kind);
                        if (how != null) { Make(how); continue; }
                        ok = false;
                        if (missing != null) { missing.TryGetValue(kind, out int m); missing[kind] = m + 1; }
                    }
                steps.Add(r);
            }
            Make(goal);
            return ok ? steps : null;
        }

        void Spend(Kind kind, int count)
        {
            // From the smallest piles, which empties cells sooner
            while (count > 0)
            {
                Item least = null;
                foreach (var i in Items) if (i.Kind == kind && (least == null || i.Worth < least.Worth || i.Worth == least.Worth && i.Count < least.Count)) least = i;
                int n = Math.Min(count, least.Count);
                least.Count -= n; count -= n;
                if (least.Count == 0) Take(least);
            }
        }

        /// <summary> Makes it with everything that has to be made before. If the result does not fit, not even tidying, it is as if nothing had happened </summary>
        public Item Craft(Recipe goal)
        {
            var steps = Plan(goal);
            if (steps == null) return null;
            var before = Remember();
            // What is made and used on the way never touches the bag
            var spare = new Dictionary<Kind, int>();
            for (int s = 0; s < steps.Count; s++)
            {
                foreach (var (kind, count) in steps[s].Needs)
                {
                    int have = Count(kind), fromBag = Math.Min(have, count);
                    if (fromBag > 0) Spend(kind, fromBag);
                    if (fromBag < count) spare[kind] -= count - fromBag;
                }
                if (s < steps.Count - 1) { spare.TryGetValue(steps[s].Makes, out int n); spare[steps[s].Makes] = n + 1; }
            }
            var made = new Item(goal.Makes);
            if (Add(made)) return made;
            Sort();
            if (Add(made)) return made;
            Restore(before);
            return null;
        }
    }
}

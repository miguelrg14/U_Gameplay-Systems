// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;

namespace Gameplay.Inventory
{
    /// <summary> Picks among weighted options with one throw however many there are (Walker's aliases, built as Vose does) </summary>
    public sealed class Table<T>
    {
        public readonly T[] Options;
        public readonly double[] Chance;
        readonly double[] keep; readonly int[] alias;

        public Table(params (T option, double weight)[] entries)
        {
            int n = entries.Length; double sum = 0;
            foreach (var e in entries) { if (e.weight < 0) throw new ArgumentException("A weight cannot be negative"); sum += e.weight; }
            if (sum <= 0) throw new ArgumentException("Something has to weigh");
            Options = new T[n]; Chance = new double[n]; keep = new double[n]; alias = new int[n];
            var low = new Stack<int>(); var high = new Stack<int>(); var p = new double[n];
            for (int i = 0; i < n; i++) { Options[i] = entries[i].option; Chance[i] = entries[i].weight / sum; p[i] = Chance[i] * n; (p[i] < 1 ? low : high).Push(i); }
            // Each column is filled up to one with a piece of somebody who had too much
            while (low.Count > 0 && high.Count > 0)
            {
                int l = low.Pop(), h = high.Pop();
                keep[l] = p[l]; alias[l] = h;
                p[h] -= 1 - p[l];
                (p[h] < 1 ? low : high).Push(h);
            }
            while (high.Count > 0) keep[high.Pop()] = 1;
            while (low.Count > 0) keep[low.Pop()] = 1;
        }

        public T Pick(Random random)
        {
            double u = random.NextDouble() * keep.Length; int i = Math.Min((int)u, keep.Length - 1);
            return Options[u - i < keep[i] ? i : alias[i]];
        }
    }

    /// <summary>
    ///     Luck that remembers: the chance starts low and grows with each failure, so that on average it is the one
    ///     promised but nobody waits for ever
    /// </summary>
    public sealed class Patience
    {
        public readonly double Promised, Step;
        /// <summary> Failures since the last time </summary>
        public int Waited;

        public Patience(double promised)
        {
            Promised = promised;
            // The step whose average wait is 1 / promised: more step, less wait
            double lo = 0, hi = promised;
            for (int i = 0; i < 60; i++) { double mid = (lo + hi) / 2; if (1 / Wait(mid) < promised) lo = mid; else hi = mid; }
            Step = (lo + hi) / 2;
        }

        static double Wait(double step)
        {
            if (step <= 0) return double.MaxValue;
            double left = 1, sum = 0;
            for (int n = 1; left > 1e-15; n++) { double p = Math.Min(1, step * n); sum += n * left * p; left *= 1 - p; if (n > 1000000) break; }
            return sum;
        }

        /// <summary> Nobody waits more than this </summary>
        public int Longest => (int)Math.Ceiling(1 / Step);
        public double Now => Math.Min(1, Step * (Waited + 1));
        public bool Try(Random random) { if (random.NextDouble() < Now) { Waited = 0; return true; } Waited++; return false; }
    }

    /// <summary> What chests have inside </summary>
    public sealed class Chests
    {
        public const double Fabled = 0.02, Rare = 0.09, Fine = 0.3;
        public bool Remembers = true;
        public readonly Patience Patience = new Patience(Fabled);
        readonly Random random;

        public static readonly Table<int> Sorts = new Table<int>((0, 46), (1, 14), (2, 32), (3, 8));
        public static readonly Table<Kind>[] Tables =
        {
            new Table<Kind>((Goods.Ore, 30), (Goods.Stick, 26), (Goods.Hide, 16), (Goods.Herb, 16), (Goods.Bottle, 12)),
            new Table<Kind>((Goods.Bread, 60), (Goods.Potion, 40)),
            new Table<Kind>((Goods.Dagger, 20), (Goods.Sword, 14), (Goods.Axe, 15), (Goods.Pickaxe, 10), (Goods.Bow, 14), (Goods.Shield, 12), (Goods.Helmet, 9), (Goods.Cuirass, 4), (Goods.Ring, 2)),
            new Table<Kind>((Goods.Coin, 70), (Goods.Crystal, 30)),
        };

        public Chests(int seed) { random = new Random(seed); }

        /// <summary> Chance that one thing out of a chest is of a kind, worked out and not measured </summary>
        public static double ChanceOf(Kind kind)
        {
            double p = 0;
            for (int s = 0; s < Tables.Length; s++) for (int i = 0; i < Tables[s].Options.Length; i++) if (Tables[s].Options[i] == kind) p += Sorts.Chance[s] * Tables[s].Chance[i];
            return p;
        }

        public Item One()
        {
            var kind = Tables[Sorts.Pick(random)].Pick(random);
            var item = new Item(kind);
            if (kind.Stack > 1) item.Count = random.Next(1, Math.Min(5, kind.Stack) + 1);
            if (kind.Gear) Goods.Mark(item, Quality(), random);
            return item;
        }

        public Rarity Quality()
        {
            if (Remembers ? Patience.Try(random) : random.NextDouble() < Fabled) return Rarity.Fabled;
            double u = random.NextDouble() * (1 - Fabled);
            return u < Rare ? Rarity.Rare : u < Rare + Fine ? Rarity.Fine : Rarity.Common;
        }

        public void Open(Bag into) { for (int n = random.Next(5, 9); n > 0; n--) into.Add(One()); }

        /// <summary> How many pieces of gear go by between one fabled and the next, told apart in groups. The last group is all that is longer </summary>
        public static int[] Waits(bool remembers, int throws, int group, int groups, int seed, out double rate, out int longest)
        {
            var c = new Chests(seed) { Remembers = remembers };
            var bars = new int[groups]; int wait = 0, found = 0; longest = 0;
            for (int i = 0; i < throws; i++)
            {
                wait++;
                if (c.Quality() != Rarity.Fabled) continue;
                found++; longest = Math.Max(longest, wait); bars[Math.Min(groups - 1, (wait - 1) / group)]++; wait = 0;
            }
            rate = found / (double)throws;
            return bars;
        }
    }
}

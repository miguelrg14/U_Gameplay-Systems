// Miguel Rodríguez Gallego
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Gameplay.Inventory
{
    public enum Rarity { Common, Fine, Rare, Fabled }

    /// <summary> A sort of thing: what it covers in the bag, how many go together and what it is worth </summary>
    public sealed class Kind
    {
        public readonly string Name;
        public readonly int Id, Stack, Worth, Area;
        public readonly bool Gear;
        /// <summary> The cells it covers, for each quarter turn, with y down </summary>
        public readonly Vector2Int[][] Cells = new Vector2Int[4][];
        public readonly Vector2Int[] Size = new Vector2Int[4];
        /// <summary> How many turns look different: a square has one </summary>
        public readonly int Turns;

        public Kind(int id, string name, string shape, int stack, int worth, bool gear = false)
        {
            Id = id; Name = name; Stack = stack; Worth = worth; Gear = gear;
            var rows = shape.Split(',');
            var cells = new List<Vector2Int>();
            for (int y = 0; y < rows.Length; y++) for (int x = 0; x < rows[y].Length; x++) if (rows[y][x] == '#') cells.Add(new Vector2Int(x, y));
            Area = cells.Count;
            var size = new Vector2Int(rows[0].Length, rows.Length);
            for (int t = 0; t < 4; t++)
            {
                Cells[t] = cells.ToArray(); Size[t] = size;
                for (int i = 0; i < cells.Count; i++) cells[i] = new Vector2Int(size.y - 1 - cells[i].y, cells[i].x);
                size = new Vector2Int(size.y, size.x);
            }
            Turns = Same(0, 1) ? 1 : Same(0, 2) ? 2 : 4;
        }

        bool Same(int a, int b)
        {
            if (Size[a] != Size[b]) return false;
            foreach (var c in Cells[a]) if (System.Array.IndexOf(Cells[b], c) < 0) return false;
            return true;
        }
    }

    /// <summary> One thing, or a pile of the same </summary>
    public sealed class Item
    {
        public Kind Kind;
        public int Count = 1, X, Y, Turn;
        public Rarity Rarity;
        public string Name;
        public readonly List<string> Marks = new List<string>();
        public int Worth;
        /// <summary> Where it is drawn, which runs after where it is </summary>
        public Vector2 Seen; public bool Placed;

        public Item(Kind kind, int count = 1) { Kind = kind; Count = count; Name = kind.Name; Worth = kind.Worth; }
        public int Total => Worth * Count;
    }

    public sealed class Recipe
    {
        public Kind Makes;
        public (Kind kind, int count)[] Needs;
    }

    public static class Goods
    {
        static readonly List<Kind> all = new List<Kind>();
        public static IReadOnlyList<Kind> All => all;
        static Kind K(string name, string shape, int stack, int worth, bool gear = false) { var k = new Kind(all.Count, name, shape, stack, worth, gear); all.Add(k); return k; }

        public static readonly Kind
            Stick = K("Stick", "#,#", 8, 2), Ore = K("Ore", "#", 10, 3), Hide = K("Hide", "##", 5, 5), Herb = K("Herb", "#", 10, 2), Bottle = K("Bottle", "#", 6, 3), Crystal = K("Crystal", "#", 5, 30),
            Bread = K("Bread", "##", 4, 4), Ingot = K("Ingot", "##", 6, 8), Potion = K("Potion", "#", 5, 14), Coin = K("Old coin", "#", 20, 12),
            Dagger = K("Dagger", "#,#", 1, 16, true), Sword = K("Sword", "#,#,#", 1, 34, true), Axe = K("Axe", "##,#.,#.", 1, 24, true), Pickaxe = K("Pickaxe", "###,.#.,.#.", 1, 30, true),
            Bow = K("Bow", "##,.#,##", 1, 26, true), Shield = K("Shield", "##,##", 1, 24, true), Helmet = K("Helmet", "##,##", 1, 32, true), Cuirass = K("Cuirass", "#.#,###,###", 1, 62, true), Ring = K("Ring", "#", 1, 55, true);

        static Recipe Of(Kind makes, params (Kind, int)[] needs) => new Recipe { Makes = makes, Needs = needs };
        public static readonly Recipe[] Recipes =
        {
            Of(Ingot, (Ore, 2)), Of(Potion, (Herb, 2), (Bottle, 1)), Of(Dagger, (Ingot, 1), (Stick, 1)), Of(Sword, (Ingot, 2), (Stick, 1), (Hide, 1)),
            Of(Axe, (Ingot, 1), (Stick, 2)), Of(Pickaxe, (Ingot, 2), (Stick, 2)), Of(Bow, (Stick, 3), (Hide, 1)), Of(Shield, (Stick, 2), (Ingot, 1)),
            Of(Helmet, (Ingot, 2), (Hide, 1)), Of(Cuirass, (Ingot, 4), (Hide, 2)), Of(Ring, (Ingot, 1), (Crystal, 1)),
        };

        public static Recipe For(Kind kind) { foreach (var r in Recipes) if (r.Makes == kind) return r; return null; }

        static readonly (string word, string mark, int low, int high)[] Before = { ("Keen", "+{0} % critical", 3, 12), ("Heavy", "+{0} damage", 2, 9), ("Swift", "+{0} % speed", 4, 15), ("Warm", "+{0} against cold", 5, 25) };
        static readonly (string word, string mark, int low, int high)[] After = { ("of the Owl", "+{0} % seen at night", 5, 30), ("of Thrift", "+{0} % coins", 5, 25), ("of the Tide", "+{0} % healing", 4, 18), ("of Embers", "+{0} fire damage", 2, 10) };

        /// <summary> Gives a piece of gear its rarity: one mark for fine, two for rare, three for fabled </summary>
        public static void Mark(Item item, Rarity rarity, System.Random random)
        {
            item.Rarity = rarity; item.Marks.Clear(); item.Name = item.Kind.Name; item.Worth = item.Kind.Worth;
            if (rarity == Rarity.Common) return;
            int first = random.Next(4), last = random.Next(4), extra = random.Next(1, 4);
            float quality = 0f; int n = 0;
            void Add((string word, string mark, int low, int high) a) { int v = random.Next(a.low, a.high + 1); item.Marks.Add(string.Format(a.mark, v)); quality += (v - a.low + 1f) / (a.high - a.low + 1f); n++; }
            var name = new StringBuilder(item.Kind.Name);
            if (rarity == Rarity.Fine && random.Next(2) == 0) { Add(After[last]); name.Append(' ').Append(After[last].word); }
            else
            {
                Add(Before[first]); name.Insert(0, Before[first].word + " ");
                if (rarity >= Rarity.Rare) { Add(After[last]); name.Append(' ').Append(After[last].word); }
                if (rarity == Rarity.Fabled) Add(Before[(first + extra) % 4]);
            }
            item.Name = name.ToString();
            item.Worth = Mathf.RoundToInt(item.Kind.Worth * (1f + (int)rarity * (int)rarity * 0.8f + quality / n));
        }
    }
}

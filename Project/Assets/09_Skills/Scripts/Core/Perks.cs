// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;

namespace Gameplay.Skills
{
    public enum Skill { Blades, Shields, Smithing, Archery, Stealth, Lockcraft, Flame, Mending, Brewing }
    public enum Stat { Life, Stamina, Mana, Blade, Bow, Fire, Armour, Block, Crit, Sneak, Lock, Heal, Potion, Price, Learning, SpellCost }
    public enum Op { Add, Percent }
    /// <summary> When a bonus counts. The sheet asks, so a bonus never has to be switched on and off by hand </summary>
    public enum When { Always, Unseen, Hurt, FirstBlow, Beast, Undead }

    public readonly struct Bonus
    {
        public readonly Stat Stat;
        public readonly Op Op;
        public readonly float Amount;
        public readonly When When;
        public Bonus(Stat stat, Op op, float amount, When when = When.Always) { Stat = stat; Op = op; Amount = amount; When = when; }

        static readonly string[] Names = { "life", "stamina", "mana", "blade damage", "bow damage", "fire damage", "armour", "chance to block", "chance of a critical", "going unseen", "opening locks", "healing", "potions", "prices", "learning", "spell cost" };
        static readonly string[] Whens = { "", " while unseen", " below a third of life", " with the first blow", " against beasts", " against the dead" };
        public static string NameOf(Stat s) => Names[(int)s];

        public override string ToString()
        {
            string n = Op == Op.Percent || Stat == Stat.Block || Stat == Stat.Crit ? $"{(Amount < 0 ? "−" : "+")}{Math.Abs(Amount) * 100:0} %" : $"{(Amount < 0 ? "−" : "+")}{Math.Abs(Amount):0}";
            return $"{n} {Names[(int)Stat]}{Whens[(int)When]}";
        }
    }

    /// <summary> A star. It may have several ranks, each asking for more skill than the last </summary>
    public sealed class Perk
    {
        public int Id;
        public Skill Skill;
        public string Name;
        public float X, Y; // in its constellation, from −1 to 1 and from 0 to 1
        public int[] Needs;
        public Bonus[] EachRank;
        public readonly List<Perk> From = new List<Perk>(); // any of them will do
        public int Ranks => Needs.Length;
    }

    public static class Stars
    {
        public const int Skills = 9;
        public static readonly List<Perk> All = new List<Perk>();
        public static readonly string[] Families = { "Might", "Shadow", "Lore" };

        static Bonus P(Stat s, float a, When w = When.Always) => new Bonus(s, Op.Percent, a, w);
        static Bonus A(Stat s, float a, When w = When.Always) => new Bonus(s, Op.Add, a, w);

        static Perk Star(Skill skill, string name, float x, float y, int[] needs, Bonus[] each, params Perk[] from)
        {
            var p = new Perk { Id = All.Count, Skill = skill, Name = name, X = x, Y = y, Needs = needs, EachRank = each };
            p.From.AddRange(from);
            All.Add(p);
            return p;
        }

        static int[] N(params int[] n) => n;
        static Bonus[] B(params Bonus[] b) => b;

        static Stars()
        {
            var s = Skill.Blades;
            var root = Star(s, "Edge", 0f, 0.05f, N(1, 20, 40, 60, 80), B(P(Stat.Blade, 0.2f)));
            var a = Star(s, "Measured Cut", -0.45f, 0.35f, N(20, 45), B(A(Stat.Crit, 0.06f)), root);
            var b = Star(s, "Long Reach", 0.4f, 0.3f, N(25), B(A(Stat.Stamina, 25f), P(Stat.Blade, 0.1f)), root);
            var c = Star(s, "Hunter's Steel", -0.8f, 0.62f, N(40), B(P(Stat.Blade, 0.4f, When.Beast)), a);
            var d = Star(s, "Cornered", 0.15f, 0.62f, N(50), B(P(Stat.Blade, 0.5f, When.Hurt)), a, b);
            Star(s, "Opening Stroke", 0.7f, 0.68f, N(55), B(P(Stat.Blade, 1f, When.FirstBlow)), b);
            Star(s, "Master of the Blade", -0.15f, 0.95f, N(90), B(A(Stat.Crit, 0.1f), P(Stat.Blade, 0.25f)), c, d);

            s = Skill.Shields;
            root = Star(s, "Guard", 0f, 0.05f, N(1, 25, 50), B(A(Stat.Block, 0.06f)));
            a = Star(s, "Thick Hide", -0.5f, 0.35f, N(20, 50), B(A(Stat.Armour, 12f)), root);
            b = Star(s, "Deep Breath", 0.5f, 0.35f, N(30), B(A(Stat.Stamina, 30f)), root);
            c = Star(s, "Hold Fast", 0f, 0.62f, N(45), B(A(Stat.Armour, 40f, When.Hurt)), a, b);
            Star(s, "Broad Back", -0.65f, 0.8f, N(60), B(A(Stat.Life, 40f)), a);
            Star(s, "Wall", 0.15f, 0.95f, N(85), B(A(Stat.Block, 0.1f), P(Stat.Armour, 0.2f)), c);

            s = Skill.Smithing;
            root = Star(s, "Steady Hammer", 0f, 0.05f, N(1, 30, 60), B(P(Stat.Armour, 0.12f)));
            a = Star(s, "Whetstone", -0.5f, 0.38f, N(25, 55), B(P(Stat.Blade, 0.1f), P(Stat.Bow, 0.1f)), root);
            b = Star(s, "Fair Weight", 0.5f, 0.38f, N(30), B(P(Stat.Price, 0.15f)), root);
            c = Star(s, "Tempered Plate", 0f, 0.7f, N(60), B(A(Stat.Armour, 30f)), a, b);
            Star(s, "Masterwork", 0f, 0.97f, N(90), B(P(Stat.Armour, 0.2f), P(Stat.Blade, 0.15f), P(Stat.Bow, 0.15f)), c);

            s = Skill.Archery;
            root = Star(s, "Draw", 0f, 0.05f, N(1, 20, 40, 60, 80), B(P(Stat.Bow, 0.2f)));
            a = Star(s, "Still Hand", 0.35f, 0.32f, N(30, 60), B(A(Stat.Crit, 0.08f)), root);
            b = Star(s, "Tracker", -0.4f, 0.4f, N(35), B(P(Stat.Bow, 0.35f, When.Beast)), root);
            c = Star(s, "From the Dark", 0.7f, 0.6f, N(50), B(P(Stat.Bow, 0.8f, When.Unseen)), a);
            d = Star(s, "First Arrow", -0.1f, 0.7f, N(60), B(P(Stat.Bow, 0.9f, When.FirstBlow)), a, b);
            Star(s, "Heartseeker", 0.3f, 0.96f, N(90), B(A(Stat.Crit, 0.15f)), c, d);

            s = Skill.Stealth;
            root = Star(s, "Soft Step", 0f, 0.05f, N(1, 20, 40, 60), B(P(Stat.Sneak, 0.15f)));
            a = Star(s, "Backstab", -0.45f, 0.35f, N(25, 60), B(P(Stat.Blade, 0.8f, When.Unseen)), root);
            b = Star(s, "Part of the Wall", 0.45f, 0.4f, N(40), B(P(Stat.Sneak, 0.25f)), root);
            c = Star(s, "Quick Exit", 0.75f, 0.7f, N(50), B(P(Stat.Sneak, 0.2f, When.Hurt), A(Stat.Stamina, 20f)), b);
            Star(s, "Nobody", 0f, 0.93f, N(85), B(P(Stat.Sneak, 0.4f), A(Stat.Crit, 0.2f, When.Unseen)), a, c);

            s = Skill.Lockcraft;
            root = Star(s, "Light Fingers", 0f, 0.05f, N(1, 25, 50), B(P(Stat.Lock, 0.2f)));
            a = Star(s, "Sharp Eye", -0.45f, 0.42f, N(30), B(P(Stat.Price, 0.12f)), root);
            b = Star(s, "By Ear", 0.45f, 0.42f, N(40), B(P(Stat.Lock, 0.3f)), root);
            c = Star(s, "Curious Mind", 0f, 0.72f, N(55), B(P(Stat.Learning, 0.08f)), a, b);
            Star(s, "No Door", 0.1f, 0.97f, N(90), B(P(Stat.Lock, 1f)), c);

            s = Skill.Flame;
            root = Star(s, "Kindle", 0f, 0.05f, N(1, 25, 50, 75), B(P(Stat.Fire, 0.22f)));
            a = Star(s, "Thrift", -0.5f, 0.3f, N(25, 50), B(P(Stat.SpellCost, -0.18f)), root);
            b = Star(s, "Pyre", 0.5f, 0.35f, N(40), B(P(Stat.Fire, 0.5f, When.Undead)), root);
            c = Star(s, "Flashpoint", 0.1f, 0.6f, N(55), B(A(Stat.Crit, 0.08f), P(Stat.Fire, 0.1f)), a, b);
            Star(s, "Deep Well", -0.65f, 0.7f, N(50), B(A(Stat.Mana, 50f)), a);
            Star(s, "Living Flame", 0.2f, 0.95f, N(90), B(P(Stat.Fire, 0.4f)), c);

            s = Skill.Mending;
            root = Star(s, "Gentle Hand", 0f, 0.05f, N(1, 30, 60), B(P(Stat.Heal, 0.2f)));
            a = Star(s, "Calm", -0.45f, 0.4f, N(25), B(A(Stat.Mana, 30f)), root);
            b = Star(s, "Last Light", 0.45f, 0.4f, N(40), B(P(Stat.Heal, 0.6f, When.Hurt)), root);
            c = Star(s, "Warding", 0f, 0.68f, N(55), B(A(Stat.Armour, 25f), P(Stat.SpellCost, -0.1f)), a, b);
            Star(s, "Whole Again", 0f, 0.96f, N(85), B(A(Stat.Life, 50f), P(Stat.Heal, 0.3f)), c);

            s = Skill.Brewing;
            root = Star(s, "Good Water", 0f, 0.05f, N(1, 25, 50), B(P(Stat.Potion, 0.25f)));
            a = Star(s, "Bitter Root", -0.4f, 0.36f, N(30), B(A(Stat.Life, 20f)), root);
            b = Star(s, "Clear Head", 0.45f, 0.36f, N(35), B(P(Stat.Learning, 0.06f)), root);
            c = Star(s, "Steady Trade", 0.65f, 0.7f, N(50), B(P(Stat.Price, 0.2f)), b);
            Star(s, "Quintessence", 0f, 0.95f, N(85), B(P(Stat.Potion, 0.5f), P(Stat.Learning, 0.06f)), a, c);
        }

        public static IEnumerable<Perk> Of(Skill skill)
        {
            foreach (var p in All) if (p.Skill == skill) yield return p;
        }

        public static Perk Named(string name) => All.Find(p => p.Name == name) ?? throw new ArgumentException(name);
    }
}

// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;

namespace Gameplay.Skills
{
    /// <summary> One line of the sum behind a number of the sheet </summary>
    public readonly struct Source
    {
        public readonly string From;
        public readonly Bonus Bonus;
        public readonly int Times;
        public Source(string from, Bonus bonus, int times) { From = from; Bonus = bonus; Times = times; }
    }

    public enum Refusal { None, NoPoints, Skill, Path, Full }

    /// <summary>
    ///     Someone who gets better at what they do. Using a skill raises it, raising skills raises the level, and each level gives a
    ///     star to spend. No number of the sheet is ever stored: it is worked out from the stars, so taking one back leaves nothing behind
    /// </summary>
    public sealed class Hero
    {
        public const int TopSkill = 100, FirstSkill = 10;

        public int Level = 1, Points, Spent;
        public float LevelXp;
        public readonly int[] Skills = new int[Stars.Skills];
        public readonly float[] SkillXp = new float[Stars.Skills];
        public readonly int[] Ranks = new int[Stars.All.Count];
        /// <summary> Times each skill was sent back to the start to earn its stars again </summary>
        public readonly int[] Reborn = new int[Stars.Skills];
        /// <summary> Tens put in life, stamina and mana, one each level </summary>
        public readonly int[] Growth = new int[3];
        public int Unplaced;
        /// <summary> How used to each kind of thing one is: 0 is new, and the more of the same, the less it teaches </summary>
        public readonly Dictionary<string, float> Routine = new Dictionary<string, float>();
        public readonly List<string> News = new List<string>();

        static readonly float[] Bases = { 100, 100, 100, 9, 11, 12, 10, 0.05f, 0.05f, 1, 1, 16, 35, 1, 1, 1 };
        /// <summary> What each level of a skill gives by itself, whether or not a star is spent on it </summary>
        static readonly Bonus[] ByLevel =
        {
            new Bonus(Stat.Blade, Op.Percent, 0.006f), new Bonus(Stat.Block, Op.Add, 0.0015f), new Bonus(Stat.Armour, Op.Percent, 0.004f),
            new Bonus(Stat.Bow, Op.Percent, 0.006f), new Bonus(Stat.Sneak, Op.Percent, 0.012f), new Bonus(Stat.Lock, Op.Percent, 0.015f),
            new Bonus(Stat.Fire, Op.Percent, 0.006f), new Bonus(Stat.Heal, Op.Percent, 0.01f), new Bonus(Stat.Potion, Op.Percent, 0.01f),
        };

        public Hero()
        {
            for (int s = 0; s < Skills.Length; s++) Skills[s] = FirstSkill;
        }

        // ───────────────────────────── Getting better ─────────────────────────────

        public static float NeedOf(int skillLevel) => 6f + 0.42f * (float)Math.Pow(skillLevel, 1.55);
        public static float NeedToRise(int level) => 60f + 22f * level;

        /// <summary> Something was done with a skill. The same thing over and over teaches less each time;
        ///     doing others brings it back. <paramref name="part"/> is how much of the whole thing this was: a blow is a small part of a fight </summary>
        public float Use(Skill skill, float worth, string what, float part = 1f)
        {
            Routine.TryGetValue(what, out float used);
            float fresh = 1f / (1f + used * used / 90f), got = worth * fresh * Value(Stat.Learning);
            var keys = new List<string>(Routine.Keys);
            foreach (string k in keys) if (k != what && (Routine[k] -= 0.3f * part) <= 0f) Routine.Remove(k);
            Routine[what] = used + part;
            int s = (int)skill;
            if (Skills[s] >= TopSkill) return 0f;
            SkillXp[s] += got;
            while (Skills[s] < TopSkill && SkillXp[s] >= NeedOf(Skills[s]))
            {
                SkillXp[s] -= NeedOf(Skills[s]);
                Skills[s]++;
                News.Add($"{skill} {Skills[s]}");
                Rise(Skills[s]);
            }
            if (Skills[s] >= TopSkill) SkillXp[s] = 0f;
            return got;
        }

        void Rise(int by)
        {
            LevelXp += by;
            while (LevelXp >= NeedToRise(Level))
            {
                LevelXp -= NeedToRise(Level);
                Level++;
                Points++;
                Unplaced++;
                News.Add($"Level {Level}");
            }
        }

        public void Grow(int which)
        {
            if (Unplaced <= 0) return;
            Unplaced--;
            Growth[which]++;
        }

        // ───────────────────────────── The stars ─────────────────────────────

        public Refusal Check(Perk p)
        {
            int rank = Ranks[p.Id];
            if (rank >= p.Ranks) return Refusal.Full;
            if (rank == 0 && p.From.Count > 0 && !p.From.Exists(f => Ranks[f.Id] > 0)) return Refusal.Path;
            if (Skills[(int)p.Skill] < p.Needs[rank]) return Refusal.Skill;
            return Points > 0 ? Refusal.None : Refusal.NoPoints;
        }

        public bool Take(Perk p)
        {
            if (Check(p) != Refusal.None) return false;
            Ranks[p.Id]++;
            Points--;
            Spent++;
            return true;
        }

        /// <summary> Gives a rank back, unless another star hangs from this one alone </summary>
        public bool GiveBack(Perk p)
        {
            if (Ranks[p.Id] == 0) return false;
            Ranks[p.Id]--;
            if (Ranks[p.Id] == 0 && !Sound())
            {
                Ranks[p.Id]++;
                return false;
            }
            Points++;
            Spent--;
            return true;
        }

        /// <summary> Every star that is lit can be walked to from the first one of its skill </summary>
        public bool Sound()
        {
            var reached = new HashSet<int>();
            for (bool more = true; more;)
            {
                more = false;
                foreach (var p in Stars.All)
                    if (Ranks[p.Id] > 0 && !reached.Contains(p.Id) && (p.From.Count == 0 || p.From.Exists(f => reached.Contains(f.Id)))) more = reached.Add(p.Id);
            }
            foreach (var p in Stars.All) if (Ranks[p.Id] > 0 && !reached.Contains(p.Id)) return false;
            return true;
        }

        /// <summary> A mastered skill can start over: its stars come back and raising it again counts for the level again </summary>
        public bool StartOver(Skill skill)
        {
            int s = (int)skill;
            if (Skills[s] < TopSkill) return false;
            foreach (var p in Stars.Of(skill))
            {
                Points += Ranks[p.Id];
                Spent -= Ranks[p.Id];
                Ranks[p.Id] = 0;
            }
            Skills[s] = FirstSkill;
            SkillXp[s] = 0f;
            Reborn[s]++;
            return true;
        }

        // ───────────────────────────── The sheet ─────────────────────────────

        public static float BaseOf(Stat stat) => Bases[(int)stat];

        /// <summary> All that goes into a number, one line each </summary>
        public IEnumerable<Source> Sources(Stat stat)
        {
            if (stat <= Stat.Mana && Growth[(int)stat] > 0) yield return new Source("Levels", new Bonus(stat, Op.Add, 10f), Growth[(int)stat]);
            for (int s = 0; s < ByLevel.Length; s++)
                if (ByLevel[s].Stat == stat && Skills[s] > FirstSkill) yield return new Source($"{(Skill)s} {Skills[s]}", ByLevel[s], Skills[s] - FirstSkill);
            foreach (var p in Stars.All)
            {
                if (Ranks[p.Id] == 0) continue;
                foreach (var b in p.EachRank) if (b.Stat == stat) yield return new Source(p.Name, b, Ranks[p.Id]);
            }
        }

        /// <summary> A number of the sheet, with the bonuses that count in this situation </summary>
        public float Value(Stat stat, params When[] now)
        {
            float add = 0f, percent = 0f;
            foreach (var s in Sources(stat))
            {
                if (s.Bonus.When != When.Always && Array.IndexOf(now, s.Bonus.When) < 0) continue;
                if (s.Bonus.Op == Op.Add) add += s.Bonus.Amount * s.Times;
                else percent += s.Bonus.Amount * s.Times;
            }
            float v = (Bases[(int)stat] + add) * Math.Max(0.2f, 1f + percent);
            return stat == Stat.Block ? Math.Min(0.4f, v) : stat == Stat.Crit ? Math.Min(0.75f, v) : v;
        }

        // ───────────────────────────── A build in a line of text ─────────────────────────────

        /// <summary> Skills, stars and growth in some fifty letters, to share or keep. The last one checks the rest </summary>
        public string Code()
        {
            var bytes = new List<byte> { 1, (byte)Math.Min(255, Level) };
            foreach (int s in Skills) bytes.Add((byte)s);
            foreach (int g in Growth) bytes.Add((byte)g);
            // Ranks go up to five: three bits each
            int bits = 0, held = 0;
            foreach (int r in Ranks)
            {
                bits |= r << held;
                held += 3;
                while (held >= 8) { bytes.Add((byte)bits); bits >>= 8; held -= 8; }
            }
            if (held > 0) bytes.Add((byte)bits);
            bytes.Add(Check(bytes, bytes.Count));
            return Convert.ToBase64String(bytes.ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        static byte Check(IReadOnlyList<byte> b, int n)
        {
            int h = 17;
            for (int i = 0; i < n; i++) h = (h * 31 + b[i]) % 251;
            return (byte)h;
        }

        /// <summary> Null if it is not a code, or it is one nobody could have got to by the rules </summary>
        public static Hero FromCode(string code)
        {
            byte[] b;
            try
            {
                string t = (code ?? "").Trim().Replace('-', '+').Replace('_', '/');
                b = Convert.FromBase64String(t.PadRight((t.Length + 3) / 4 * 4, '='));
            }
            catch (FormatException) { return null; }
            int ranksAt = 2 + Stars.Skills + 3, size = ranksAt + (Stars.All.Count * 3 + 7) / 8 + 1;
            if (b.Length != size || b[0] != 1 || b[size - 1] != Check(b, size - 1)) return null;
            var h = new Hero { Level = b[1] };
            int grown = 0;
            for (int s = 0; s < Stars.Skills; s++) h.Skills[s] = b[2 + s];
            for (int g = 0; g < 3; g++) grown += h.Growth[g] = b[2 + Stars.Skills + g];
            for (int p = 0; p < Stars.All.Count; p++)
            {
                int bit = p * 3, at = ranksAt + bit / 8, both = b[at] | (at + 1 < size - 1 ? b[at + 1] << 8 : 0);
                h.Ranks[p] = both >> bit % 8 & 7;
                h.Spent += h.Ranks[p];
                var perk = Stars.All[p];
                if (h.Ranks[p] > perk.Ranks || h.Ranks[p] > 0 && h.Skills[(int)perk.Skill] < perk.Needs[h.Ranks[p] - 1]) return null;
            }
            foreach (int s in h.Skills) if (s < FirstSkill || s > TopSkill) return null;
            h.Points = h.Level - 1 - h.Spent;
            h.Unplaced = h.Level - 1 - grown;
            return h.Level < 1 || h.Points < 0 || h.Unplaced < 0 || !h.Sound() ? null : h;
        }
    }
}

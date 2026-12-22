// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;

namespace Gameplay.Skills
{
    public enum Meet { Wolves, Bandit, Dead, Guard, Chest, Herbs, Forge, Camp }
    public enum Way { Blade, Bow, Fire, Sneak, Open, Brew, Forge, Rest, Pass }

    /// <summary> Something to show over the road </summary>
    public readonly struct Moment
    {
        public readonly string Text;
        public readonly bool OnHero;
        public readonly Skill? Skill;
        public Moment(string text, bool onHero, Skill? skill = null) { Text = text; OnHero = onHero; Skill = skill; }
    }

    /// <summary>
    ///     A road with things on it, each of which can be dealt with in several ways, and every way teaches something. It gets harder
    ///     with the miles. All the rolls come from one seed
    /// </summary>
    public sealed class Road
    {
        public const float Beat = 0.35f; // seconds between blows

        public readonly Hero Hero;
        readonly Random random;
        public float Life, Stamina, Mana;
        public int Gold, Potions = 2, Miles, Falls, Won;
        public Meet Meet;
        public Way? Doing;
        public float Clock, Foe, FoeMost, FoeHit;
        public int FoeLevel, Blows;
        public bool Unseen, Ended;
        public readonly List<Moment> Moments = new List<Moment>();
        float next;

        public Road(Hero hero, int seed)
        {
            Hero = hero;
            random = new Random(seed);
            Refill();
            Arrive();
        }

        float Roll => (float)random.NextDouble();
        public bool Fight => Meet <= Meet.Guard;
        /// <summary> Fights on the first miles are for beginners; it follows the miles, not the hero, or getting better would be for nothing </summary>
        public int Danger => 1 + Miles / 14;

        void Refill()
        {
            Life = Hero.Value(Stat.Life);
            Stamina = Hero.Value(Stat.Stamina);
            Mana = Hero.Value(Stat.Mana);
        }

        void Arrive()
        {
            // A camp every eight miles, and a bit of everything between
            float r = Roll;
            Meet = Miles % 8 == 7 ? Meet.Camp : r < 0.2f ? Meet.Wolves : r < 0.36f ? Meet.Bandit : r < 0.48f ? Meet.Dead : r < 0.62f ? Meet.Guard : r < 0.76f ? Meet.Chest : r < 0.89f ? Meet.Herbs : Meet.Forge;
            FoeLevel = Math.Max(1, Danger + random.Next(-1, 2));
            FoeMost = Foe = (Meet == Meet.Guard ? 56f : Meet == Meet.Bandit ? 44f : Meet == Meet.Dead ? 50f : 34f) * (1f + 0.17f * (FoeLevel - 1));
            FoeHit = (Meet == Meet.Guard ? 9f : Meet == Meet.Wolves ? 6f : 7f) * (1f + 0.12f * (FoeLevel - 1));
            Doing = null;
            Ended = false;
            Unseen = true;
            Blows = 0;
            Clock = next = 0f;
        }

        public static Way[] Ways(Meet m) => m switch
        {
            Meet.Chest => new[] { Way.Open, Way.Pass }, Meet.Herbs => new[] { Way.Brew, Way.Pass }, Meet.Forge => new[] { Way.Forge, Way.Pass },
            Meet.Camp => new[] { Way.Rest }, _ => new[] { Way.Blade, Way.Bow, Way.Fire, Way.Sneak },
        };

        /// <summary> How likely it is to work, for the ways that are a roll </summary>
        public float Chance(Way way) => way switch
        {
            Way.Sneak => Math.Min(0.95f, 0.5f * Hero.Value(Stat.Sneak, Situation()) / (1f + 0.07f * (FoeLevel - 1)) * (Meet == Meet.Wolves ? 0.8f : 1f)),
            Way.Open => Math.Min(0.97f, 0.45f * Hero.Value(Stat.Lock) / (1f + 0.09f * (FoeLevel - 1))),
            _ => 1f,
        };

        public bool Choose(Way way)
        {
            if (Doing != null || Array.IndexOf(Ways(Meet), way) < 0) return false;
            Doing = way;
            return true;
        }

        When[] Situation()
        {
            var w = new List<When>();
            if (Unseen) w.Add(When.Unseen);
            if (Life < Hero.Value(Stat.Life) / 3f) w.Add(When.Hurt);
            if (Blows == 0) w.Add(When.FirstBlow);
            if (Meet == Meet.Wolves) w.Add(When.Beast);
            if (Meet == Meet.Dead) w.Add(When.Undead);
            return w.ToArray();
        }

        public void Step(float dt)
        {
            Clock += dt;
            if (Ended)
            {
                if (Clock > 1f) { Miles++; Arrive(); }
                return;
            }
            if (Doing == null) return;
            next -= dt;
            if (next > 0f) return;
            next = Beat;
            switch (Doing.Value)
            {
                case Way.Pass: End(); break;
                case Way.Rest: Refill(); Say("Rested", true); End(); break;
                case Way.Open: Try(Skill.Lockcraft, Chance(Way.Open), 9f + 1.6f * FoeLevel, "chest"); break;
                case Way.Brew:
                    Potions++;
                    Learn(Skill.Brewing, 13f + 1.3f * FoeLevel, "brew");
                    Say("+1 potion", true);
                    End();
                    break;
                case Way.Forge:
                {
                    int paid = (int)((5 + 2 * FoeLevel) * Hero.Value(Stat.Price));
                    Gold += paid;
                    Learn(Skill.Smithing, 15f + 1.4f * FoeLevel, "forge");
                    Say($"+{paid} gold", true);
                    End();
                    break;
                }
                case Way.Sneak: Sneak(); break;
                default: Fighting(Doing.Value); break;
            }
        }

        void Try(Skill skill, float chance, float worth, string what)
        {
            Blows++;
            if (Roll < chance)
            {
                int gold = (int)((8 + 5 * FoeLevel) * (0.7f + 0.6f * Roll) * Hero.Value(Stat.Price));
                Gold += gold;
                Learn(skill, worth, what);
                Say($"+{gold} gold", true);
                End();
                return;
            }
            // Something is learned from failing too
            Learn(skill, worth * 0.25f, what);
            Say("It slips", true);
            if (Blows >= 4) End();
        }

        void Sneak()
        {
            Blows++;
            if (Roll < Chance(Way.Sneak))
            {
                Learn(Skill.Stealth, 8f + 1.5f * FoeLevel, "sneak " + Meet, 0.5f);
                if (Blows < 2) return;
                Say("Unseen", true);
                Won++;
                End();
                return;
            }
            Learn(Skill.Stealth, 3f, "sneak " + Meet, 0.5f);
            Unseen = false;
            Say("Seen!", false);
            // From here it is a fight, with whatever one is best at
            float blade = Hero.Value(Stat.Blade), bow = Hero.Value(Stat.Bow) * 0.85f, fire = Mana > 40f ? Hero.Value(Stat.Fire) * 0.9f : 0f;
            Doing = blade >= bow && blade >= fire ? Way.Blade : bow >= fire ? Way.Bow : Way.Fire;
        }

        void Fighting(Way way)
        {
            var now = Situation();
            // Healing first, if it is needed
            float most = Hero.Value(Stat.Life), cost = 22f * Hero.Value(Stat.SpellCost);
            if (Life < 0.4f * most && Mana >= cost && Blows % 2 == 1)
            {
                float heal = Hero.Value(Stat.Heal, now), got = Math.Min(heal, most - Life);
                Mana -= cost;
                Life += got;
                Learn(Skill.Mending, 0.45f * got, "mend", 0.4f);
                Say($"+{got:0}", true, Skill.Mending);
            }
            else if (Life < 0.25f * most && Potions > 0)
            {
                Potions--;
                Life = Math.Min(most, Life + Hero.Value(Stat.Potion));
                Say("Potion", true, Skill.Brewing);
            }
            else
            {
                var stat = way == Way.Blade ? Stat.Blade : way == Way.Bow ? Stat.Bow : Stat.Fire;
                float hit = Hero.Value(stat, now) * (0.85f + 0.3f * Roll);
                bool tired = false;
                if (way == Way.Fire)
                {
                    float spell = 11f * Hero.Value(Stat.SpellCost);
                    if (Mana < spell) { hit = 0.3f * Hero.Value(Stat.Blade, now); tired = true; }
                    else Mana -= spell;
                }
                else
                {
                    if (Stamina < 7f) { hit *= 0.5f; tired = true; }
                    else Stamina -= 7f;
                    if (way == Way.Bow && Blows > 2) hit *= 0.75f; // it is on top of you by now
                }
                if (way == Way.Bow || Meet == Meet.Dead && way != Way.Fire) hit *= Meet == Meet.Dead ? 0.7f : 1f;
                bool critical = Roll < Hero.Value(Stat.Crit, now);
                if (critical) hit *= 2f;
                Foe -= hit;
                var skill = tired && way == Way.Fire ? Skill.Blades : way == Way.Blade ? Skill.Blades : way == Way.Bow ? Skill.Archery : Skill.Flame;
                Learn(skill, 0.23f * Math.Min(hit, FoeMost), way + " " + Meet, 0.2f);
                Say(critical ? $"{hit:0}!" : $"{hit:0}", false, skill);
            }
            Blows++;
            bool behind = Unseen && Blows == 1;
            Unseen = false;
            if (Foe <= 0f)
            {
                Won++;
                int gold = (int)((3 + 2 * FoeLevel) * Hero.Value(Stat.Price));
                Gold += gold;
                Say($"+{gold} gold", true);
                End();
                return;
            }
            if (behind || way == Way.Bow && Blows <= 3 || way == Way.Fire && Blows % 3 == 1) return; // too far away, or beating the flames out
            float blow = FoeHit * (0.8f + 0.4f * Roll);
            if (way == Way.Blade && Roll < Hero.Value(Stat.Block, Situation()))
            {
                Learn(Skill.Shields, 1.3f * blow, "block", 0.1f);
                Say("Blocked", true, Skill.Shields);
                return;
            }
            if (way == Way.Blade) Learn(Skill.Shields, 0.35f * blow, "block", 0.05f);
            float armour = Hero.Value(Stat.Armour, Situation());
            blow *= 60f / (60f + armour);
            Life -= blow;
            Say($"−{blow:0}", true);
            if (Life > 0f) return;
            // Nobody dies on this road: they wake up at the last camp with a lighter purse
            Falls++;
            Gold -= Gold / 5;
            Refill();
            Say("Beaten", true);
            Miles -= Miles % 8 + 1;
            if (Miles < 0) Miles = -1;
            End();
        }

        void Learn(Skill skill, float worth, string what, float part = 1f) => Hero.Use(skill, worth, what, part);
        void Say(string text, bool onHero, Skill? skill = null) => Moments.Add(new Moment(text, onHero, skill));

        void End()
        {
            Ended = true;
            Clock = 0f;
            // One gets some breath back between one thing and the next
            Life = Math.Min(Hero.Value(Stat.Life), Life + 0.12f * Hero.Value(Stat.Life));
            Stamina = Math.Min(Hero.Value(Stat.Stamina), Stamina + 45f);
            Mana = Math.Min(Hero.Value(Stat.Mana), Mana + 30f);
        }
    }
}

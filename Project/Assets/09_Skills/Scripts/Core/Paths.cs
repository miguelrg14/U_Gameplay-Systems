// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;

namespace Gameplay.Skills
{
    public enum Calling { Warrior, Ranger, Mage, Thief, Everything }

    /// <summary> Walks the road by itself with a calling: which way to take each thing, and which stars to light </summary>
    public sealed class Walker
    {
        public readonly Calling Calling;
        /// <summary> For measuring: never spend a star </summary>
        public bool NoStars;
        readonly Skill[] order;
        int turn;

        public Walker(Calling calling)
        {
            Calling = calling;
            order = calling switch
            {
                Calling.Warrior => new[] { Skill.Blades, Skill.Shields, Skill.Smithing },
                Calling.Ranger => new[] { Skill.Archery, Skill.Stealth, Skill.Brewing, Skill.Smithing },
                Calling.Mage => new[] { Skill.Flame, Skill.Mending, Skill.Brewing },
                Calling.Thief => new[] { Skill.Stealth, Skill.Blades, Skill.Lockcraft },
                _ => (Skill[])Enum.GetValues(typeof(Skill)),
            };
        }

        public void Think(Road road)
        {
            if (!NoStars) Light(road.Hero);
            if (road.Doing != null || road.Ended || road.Clock < 0.4f) return;
            var ways = Road.Ways(road.Meet);
            if (!road.Fight) { road.Choose(ways[0]); return; }
            road.Choose(Calling switch
            {
                Calling.Warrior => Way.Blade, Calling.Ranger => Way.Bow, Calling.Mage => road.Mana > 30f ? Way.Fire : Way.Sneak,
                Calling.Thief => road.Chance(Way.Sneak) > 0.3f ? Way.Sneak : Way.Blade, _ => ways[turn++ % ways.Length],
            });
        }

        /// <summary> Spends what there is: the skills of the calling first, and in each the star that can be lit lowest down </summary>
        public void Light(Hero h)
        {
            while (h.Unplaced > 0) h.Grow(Calling == Calling.Mage ? h.Growth[2] <= h.Growth[0] ? 2 : 0 : Calling == Calling.Everything ? h.Level % 3 : h.Growth[0] <= 2 * h.Growth[1] ? 0 : 1);
            while (h.Points > 0)
            {
                Perk best = null;
                float most = 0f;
                foreach (var p in Stars.All)
                {
                    int rank = Array.IndexOf(order, p.Skill);
                    if (rank < 0 || h.Check(p) != Refusal.None) continue;
                    float v = 10f - rank * 1.5f - 0.01f * p.Needs[h.Ranks[p.Id]];
                    if (v > most) { most = v; best = p; }
                }
                if (best == null) return;
                h.Take(best);
            }
        }
    }
}

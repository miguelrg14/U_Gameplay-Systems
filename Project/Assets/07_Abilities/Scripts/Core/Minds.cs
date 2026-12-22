// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;

namespace Gameplay.Abilities
{
    /// <summary> What each one does by itself. They play by the same rules as a person: through <see cref="Battle.Use"/> </summary>
    public static class Minds
    {
        public static (float x, float y) Enemy(Battle battle, Actor me)
        {
            var hero = battle.Hero;
            float dx = hero.X - me.X, dy = hero.Y - me.Y, d = Math.Max(0.01f, Battle.Far(hero, me.X, me.Y));
            if (!hero.Alive || me.Abilities.Length == 0) return (0, 0);
            switch (me.Role)
            {
                case Role.Shaman:
                    if (battle.MostHurtFriend(me, Kit.Mend.Range) != null && battle.Use(me, 1, me.X, me.Y) == Refusal.None) return (0, 0);
                    if (d < Kit.Hex.Range) battle.Use(me, 0, hero.X, hero.Y);
                    float want = d > 9 ? 1 : d < 6.5f ? -1 : 0;
                    return (dx / d * want - dy / d * 0.4f, dy / d * want + dx / d * 0.4f);
                default:
                    if (d < me.Abilities[0].Range + hero.Size) battle.Use(me, 0, hero.X, hero.Y);
                    return (dx / d, dy / d);
            }
        }

        /// <summary> A player of middling skill: keeps away, soaks a crowd and then freezes or shocks it, and burns the rest </summary>
        public static (float x, float y) Hero(Battle battle)
        {
            var me = battle.Hero;
            Actor nearest = null;
            float close = float.MaxValue, runX = 0, runY = 0, crowdX = 0, crowdY = 0;
            int crowd = 0, around = 0, wetAround = 0;
            foreach (var b in battle.Actors)
            {
                if (!Battle.Foe(me, b)) continue;
                float d = Math.Max(0.1f, Battle.Far(b, me.X, me.Y));
                if (d < close) (close, nearest) = (d, b);
                float fear = 1 / (d * d);
                runX += (me.X - b.X) / d * fear;
                runY += (me.Y - b.Y) / d * fear;
                if (d < 4.8f)
                {
                    around++;
                    if (b.Tags.Has(Kit.Wet)) wetAround++;
                }
                int friends = 0;
                foreach (var c in battle.Actors)
                    if (Battle.Foe(me, c) && Battle.Far(c, b.X, b.Y) < 4) friends++;
                if (d < 12 && friends > crowd) (crowd, crowdX, crowdY) = (friends, b.X, b.Y);
            }
            if (nearest == null) return (-me.X * 0.1f, -me.Y * 0.1f);

            bool Try(Ability ability, float x, float y)
            {
                int slot = Array.IndexOf(me.Abilities, ability);
                return slot >= 0 && battle.Use(me, slot, x, y) == Refusal.None;
            }

            // Out of the way of a slam, or of being surrounded
            foreach (var b in battle.Actors)
                if (b.Casting == Kit.Slam && Battle.Far(me, b.AimX, b.AimY) < Kit.Slam.Radius + me.Size && b.CastLeft < 0.4f)
                {
                    float ax = me.X - b.AimX, ay = me.Y - b.AimY;
                    if (Try(Kit.Dash, me.X + ax * 10 + 0.1f, me.Y + ay * 10)) return (0, 0);
                }
            if (close < 1.6f && around >= 3 && Try(Kit.Dash, me.X + runX * 100 - me.X * 0.3f, me.Y + runY * 100 - me.Y * 0.3f)) return (0, 0);
            if (crowd >= 3 && me.Mana > 85) Try(Kit.WarCry, me.X, me.Y);
            if (wetAround >= 2 || around >= 4 || close < 2.2f && around >= 2) Try(Kit.FrostNova, me.X, me.Y);
            if (crowd >= 3 && !AnyWet(battle, crowdX, crowdY)) Try(Kit.Downpour, crowdX, crowdY);
            if (crowd >= 3 || AnyWet(battle, nearest.X, nearest.Y)) Try(Kit.Lightning, crowd >= 3 ? crowdX : nearest.X, crowd >= 3 ? crowdY : nearest.Y);
            // Fire does not take on the wet; whoever has less of it already burns more for it
            var prey = nearest;
            float best = float.MaxValue;
            foreach (var b in battle.Actors)
            {
                if (!Battle.Foe(me, b)) continue;
                float cost = Battle.Far(b, me.X, me.Y) + (b.Tags.Has(Kit.Wet) ? 4 : 0) - (b.Role == Role.Shaman ? 4 : 0);
                if (cost < best) (best, prey) = (cost, b);
            }
            float time = Battle.Far(prey, me.X, me.Y) / Kit.FireBolt.Speed;
            float lead = prey.Tags.Has(Kit.Helpless) || prey.Casting != null ? 0 : prey[Stat.Speed] * time;
            // With a crowd on the way, mana is kept for soaking and shocking it rather than spent on bolts
            if (crowd < 3 || me.Mana > 58) Try(Kit.FireBolt, prey.X + prey.FaceX * lead, prey.Y + prey.FaceY * lead);

            // Away from the nearest, round the arena rather than into a corner
            float length = Math.Max(1e-3f, (float)Math.Sqrt(runX * runX + runY * runY));
            float pull = close < 6 ? 1 : 0.15f, toX = -me.X / Battle.HalfWidth, toY = -me.Y / Battle.HalfHeight;
            float edge = toX * toX + toY * toY;
            return (runX / length * pull + toX * edge * 1.6f - toY * 0.5f, runY / length * pull + toY * edge * 1.6f + toX * 0.5f);
        }

        static bool AnyWet(Battle battle, float x, float y)
        {
            foreach (var b in battle.Actors)
                if (b.Team == 1 && b.Tags.Has(Kit.Wet) && Battle.Far(b, x, y) < 4) return true;
            return false;
        }
    }

    /// <summary>
    ///     Plays whole fights without drawing them, with everything and then without each ability: how much worse it goes
    ///     without one is what that one is worth
    /// </summary>
    public sealed class Trial
    {
        public struct Row
        {
            public string Without;
            public int Fights, Wins;
            public float Waves, Time;
        }

        public readonly Row[] Rows;
        readonly int each;
        int at, seed;
        Battle battle;

        public Trial(int each)
        {
            this.each = each;
            Rows = new Row[Kit.Hero.Length + 1];
            for (int i = 0; i < Rows.Length; i++) Rows[i].Without = i == 0 ? "With everything" : "Without " + Kit.Hero[i - 1].Name.ToLowerInvariant();
        }

        public bool Done => at >= Rows.Length;
        public float Share => (at + seed / (float)each) / Rows.Length;

        /// <summary> Goes on for so many steps: a page that has to keep drawing calls it a little at a time </summary>
        public void Go(int steps)
        {
            for (; steps > 0 && !Done; steps--)
            {
                if (battle == null)
                {
                    var kit = new List<Ability>(Kit.Hero);
                    if (at > 0) kit.RemoveAt(at - 1);
                    battle = new Battle(1000 + seed, 5, kit.ToArray());
                }
                var (x, y) = Minds.Hero(battle);
                battle.Step(x, y);
                battle.Events.Clear();
                if (!battle.Over && battle.Time < 240) continue;
                ref var row = ref Rows[at];
                row.Fights++;
                if (battle.Won) row.Wins++;
                row.Waves += battle.Won ? battle.Waves : battle.Wave - 1;
                row.Time += battle.Time;
                battle = null;
                if (++seed < each) continue;
                seed = 0;
                at++;
            }
        }
    }
}

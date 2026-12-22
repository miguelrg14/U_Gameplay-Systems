// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;

namespace Gameplay.Abilities
{
    public enum Role { Hero, Grunt, Shaman, Brute }

    public sealed class ActiveEffect
    {
        public Effect Effect;
        public Actor Source;
        public float Left, UntilTick;
        public int Stacks = 1;
    }

    public enum Refusal { None, NotReady, NoMana, Blocked, Busy }

    /// <summary>
    ///     Someone with attributes, effects on them and abilities. The value of an attribute is always worked out from its
    ///     base and what is on now: ending an effect cannot leave anything behind, as undoing its change by hand would
    /// </summary>
    public sealed class Actor
    {
        public Role Role;
        public int Team;
        public float X, Y, FaceX = 1, FaceY, Size = 0.5f;
        public float Health, Mana;
        public readonly float[] Base = new float[6];
        readonly float[] now = new float[6];
        public readonly TagCounts Tags = new TagCounts();
        public readonly List<ActiveEffect> Effects = new List<ActiveEffect>();
        public Ability[] Abilities;
        public float[] Cooldowns;

        public Ability Casting;
        public float CastLeft, AimX, AimY;
        // While dashing
        public float DashLeft, DashX, DashY;

        public bool Alive => Health > 0;
        public float this[Stat stat] => now[(int)stat];

        public Actor(Role role, int team, float x, float y, float health, float attack, float armour, float speed, params Ability[] abilities)
        {
            Role = role;
            Team = team;
            X = x;
            Y = y;
            Base[(int)Stat.MaxHealth] = health;
            Base[(int)Stat.MaxMana] = 100;
            Base[(int)Stat.ManaRegen] = 14;
            Base[(int)Stat.Attack] = attack;
            Base[(int)Stat.Armour] = armour;
            Base[(int)Stat.Speed] = speed;
            Abilities = abilities;
            Cooldowns = new float[abilities.Length];
            Refresh();
            Health = this[Stat.MaxHealth];
            Mana = this[Stat.MaxMana];
        }

        public void Refresh()
        {
            for (int s = 0; s < now.Length; s++)
            {
                float add = 0, percent = 0, multiply = 1;
                foreach (var active in Effects)
                    foreach (var m in active.Effect.Modifiers)
                    {
                        if ((int)m.Stat != s) continue;
                        if (m.Op == Op.Add) add += m.Amount * active.Stacks;
                        else if (m.Op == Op.Percent) percent += m.Amount * active.Stacks;
                        else multiply *= (float)Math.Pow(m.Amount, active.Stacks);
                    }
                now[s] = Math.Max(0, (Base[s] + add) * Math.Max(0, 1 + percent) * multiply);
            }
            Health = Math.Min(Health, now[(int)Stat.MaxHealth]);
            Mana = Math.Min(Mana, now[(int)Stat.MaxMana]);
        }

        public Refusal Check(int slot)
        {
            var ability = Abilities[slot];
            if (Tags.HasAny(ability.BlockedBy)) return Refusal.Blocked;
            if (Casting != null || DashLeft > 0) return Refusal.Busy;
            if (Cooldowns[slot] > 0) return Refusal.NotReady;
            return Mana < ability.Cost ? Refusal.NoMana : Refusal.None;
        }
    }
}

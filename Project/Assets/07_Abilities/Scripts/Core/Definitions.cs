// Miguel Rodríguez Gallego
using System;

namespace Gameplay.Abilities
{
    public enum Stat { MaxHealth, MaxMana, ManaRegen, Attack, Armour, Speed }

    /// <summary> Adds come first, then every percentage added together, then each multiplier on its own </summary>
    public enum Op { Add, Percent, Multiply }

    public struct Modifier
    {
        public Stat Stat;
        public Op Op;
        public float Amount;

        public Modifier(Stat stat, Op op, float amount)
        {
            Stat = stat;
            Op = op;
            Amount = amount;
        }
    }

    /// <summary> What else happens, depending on what the target already carries </summary>
    public struct Reaction
    {
        public Tag When, Unless;
        public Effect Effect;
        /// <summary> Damage of the hit itself is multiplied by this </summary>
        public float Factor;
    }

    /// <summary> Something done to someone, now or for a while. Pure data: nothing here knows about any other effect </summary>
    public sealed class Effect
    {
        public string Name;
        /// <summary> Zero: at once </summary>
        public float Duration;
        /// <summary> Every so often, <see cref="Damage"/> and <see cref="Heal"/> are done again </summary>
        public float Period;
        public int MaxStacks = 1;
        public float Damage, Heal;
        public Modifier[] Modifiers = Array.Empty<Modifier>();
        /// <summary> Carried by the target while it lasts </summary>
        public Tag[] Grants = Array.Empty<Tag>();
        /// <summary> Does nothing to whoever carries one of these </summary>
        public Tag[] BlockedBy = Array.Empty<Tag>();
        /// <summary> Ends the effects that grant any of these </summary>
        public Tag[] Removes = Array.Empty<Tag>();
        public Reaction[] Reactions = Array.Empty<Reaction>();
    }

    public enum Reach { Self, Projectile, Area, Around, Chain, Melee, Dash, Ally }

    /// <summary> A way of getting effects to someone, and what it takes to use it </summary>
    public sealed class Ability
    {
        public string Name, Help;
        public float Cost, Cooldown, CastTime, Range, Radius, Speed;
        public int Jumps;
        public Reach Reach;
        /// <summary> On whoever it reaches, and on whoever uses it </summary>
        public Effect[] OnTarget = Array.Empty<Effect>(), OnSelf = Array.Empty<Effect>();
        /// <summary> Cannot be started, or is cut short, while carrying one of these </summary>
        public Tag[] BlockedBy = Array.Empty<Tag>();
    }

    /// <summary> The abilities and effects of the demo </summary>
    public static class Kit
    {
        public static readonly Tag State = Tag.Of("State"), Helpless = Tag.Of("State.Helpless"), Stunned = Tag.Of("State.Helpless.Stunned"), Frozen = Tag.Of("State.Helpless.Frozen"),
            Silenced = Tag.Of("State.Silenced"), Untouchable = Tag.Of("State.Untouchable"), Wet = Tag.Of("Element.Wet"), Burning = Tag.Of("Element.Burning"), Cold = Tag.Of("Element.Cold"), Magic = Tag.Of("Ability.Magic");

        static readonly Tag[] Dodge = { Untouchable };

        public static readonly Effect
            Burn = new Effect { Name = "Burn", Duration = 4, Period = 0.5f, Damage = 2.5f, MaxStacks = 5, Grants = new[] { Burning }, BlockedBy = new[] { Untouchable, Wet } },
            Soaked = new Effect { Name = "Soaked", Duration = 8, Grants = new[] { Wet }, Removes = new[] { Burning }, BlockedBy = Dodge, Modifiers = new[] { new Modifier(Stat.Speed, Op.Percent, -0.15f) } },
            Chill = new Effect { Name = "Chill", Duration = 3.5f, Grants = new[] { Cold }, BlockedBy = Dodge, Modifiers = new[] { new Modifier(Stat.Speed, Op.Multiply, 0.5f) } },
            Freeze = new Effect { Name = "Frozen", Duration = 2.5f, Grants = new[] { Frozen }, Removes = new[] { Wet }, BlockedBy = Dodge, Modifiers = new[] { new Modifier(Stat.Armour, Op.Add, -20) } },
            Stun = new Effect { Name = "Stunned", Duration = 1.1f, Grants = new[] { Stunned }, BlockedBy = Dodge },
            Hexed = new Effect { Name = "Hexed", Duration = 2.2f, Grants = new[] { Silenced }, BlockedBy = Dodge, Modifiers = new[] { new Modifier(Stat.Speed, Op.Percent, -0.25f) } },
            Fury = new Effect { Name = "Fury", Duration = 6, Modifiers = new[] { new Modifier(Stat.Attack, Op.Percent, 0.5f), new Modifier(Stat.Speed, Op.Percent, 0.2f) } },
            Dodging = new Effect { Name = "Dodging", Duration = 0.35f, Grants = new[] { Untouchable } },
            Mending = new Effect { Name = "Mending", Duration = 4, Period = 0.5f, Heal = 5 };

        public static readonly Ability
            FireBolt = new Ability
            {
                Name = "Fire bolt", Help = "Sets on fire, up to five times over", Cost = 9, Cooldown = 0.45f, CastTime = 0.12f, Reach = Reach.Projectile, Range = 16, Radius = 0.35f, Speed = 19, BlockedBy = new[] { Helpless, Silenced },
                OnTarget = new[] { new Effect { Name = "Fire", Damage = 13, BlockedBy = Dodge }, Burn },
            },
            Downpour = new Ability
            {
                Name = "Downpour", Help = "Soaks: puts fire out, and invites frost and lightning", Cost = 16, Cooldown = 7, CastTime = 0.2f, Reach = Reach.Area, Range = 13, Radius = 4.6f, BlockedBy = new[] { Helpless, Silenced },
                OnTarget = new[] { Soaked },
            },
            FrostNova = new Ability
            {
                Name = "Frost nova", Help = "Slows; freezes solid whoever is wet", Cost = 20, Cooldown = 6, CastTime = 0.1f, Reach = Reach.Around, Radius = 5, BlockedBy = new[] { Helpless, Silenced },
                OnTarget = new[]
                {
                    new Effect
                    {
                        Name = "Frost", Damage = 12, Removes = new[] { Burning }, BlockedBy = Dodge,
                        Reactions = new[] { new Reaction { When = Wet, Effect = Freeze, Factor = 1 }, new Reaction { Unless = Wet, Effect = Chill, Factor = 1 } },
                    },
                },
            },
            Lightning = new Ability
            {
                Name = "Lightning", Help = "Jumps from one to the next; double and stunning on the wet", Cost = 24, Cooldown = 4, CastTime = 0.25f, Reach = Reach.Chain, Range = 13, Radius = 4.5f, Jumps = 5, BlockedBy = new[] { Helpless, Silenced },
                OnTarget = new[] { new Effect { Name = "Shock", Damage = 17, BlockedBy = Dodge, Reactions = new[] { new Reaction { When = Wet, Effect = Stun, Factor = 2 } } } },
            },
            WarCry = new Ability { Name = "War cry", Help = "Half as much damage again, and faster", Cost = 18, Cooldown = 14, Reach = Reach.Self, BlockedBy = new[] { Helpless }, OnSelf = new[] { Fury } },
            Dash = new Ability { Name = "Dash", Help = "Nothing can touch you on the way", Cooldown = 2.6f, Reach = Reach.Dash, Range = 5, BlockedBy = new[] { Helpless }, OnSelf = new[] { Dodging } },
            Claw = new Ability { Name = "Claw", Cooldown = 1.1f, CastTime = 0.35f, Reach = Reach.Melee, Range = 1.7f, BlockedBy = new[] { Helpless }, OnTarget = new[] { new Effect { Name = "Claw", Damage = 9, BlockedBy = Dodge } } },
            Slam = new Ability { Name = "Slam", Cooldown = 3.2f, CastTime = 0.95f, Reach = Reach.Area, Range = 3.4f, Radius = 2.9f, BlockedBy = new[] { Helpless }, OnTarget = new[] { new Effect { Name = "Slam", Damage = 30, BlockedBy = Dodge }, Stun } },
            Hex = new Ability { Name = "Hex", Cooldown = 5.5f, CastTime = 0.5f, Reach = Reach.Projectile, Range = 12, Radius = 0.4f, Speed = 9, BlockedBy = new[] { Helpless, Silenced }, OnTarget = new[] { new Effect { Name = "Hex", Damage = 8, BlockedBy = Dodge }, Hexed } },
            Mend = new Ability { Name = "Mend", Cooldown = 5, CastTime = 0.6f, Reach = Reach.Ally, Range = 9, BlockedBy = new[] { Helpless, Silenced }, OnTarget = new[] { Mending } };

        public static readonly Ability[] Hero = { FireBolt, Downpour, FrostNova, Lightning, WarCry, Dash };
    }
}

// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;

namespace Gameplay.Abilities
{
    public struct Shot
    {
        public Actor Source;
        public Ability Ability;
        public float X, Y, VX, VY, Left;
    }

    public enum Note { Damage, Heal, Status, Burst, Bolt, Death, Cut }

    /// <summary> Something for whoever draws the fight; the fight itself never looks at it </summary>
    public struct Event
    {
        public Note Note;
        public float X, Y, ToX, ToY, Amount;
        public string Text;
        public Ability Ability;
        public int Team;
    }

    /// <summary> The fight and its rules, at sixty steps a second, with nothing to draw. The same seed gives the same fight </summary>
    public sealed class Battle
    {
        public const float Dt = 1 / 60f, HalfWidth = 13.5f, HalfHeight = 10;

        public readonly List<Actor> Actors = new List<Actor>();
        public readonly List<Shot> Shots = new List<Shot>();
        public readonly List<Event> Events = new List<Event>();
        public readonly Actor Hero;
        public readonly int Waves;
        readonly Random random;
        public int Wave { get; private set; }
        public float Time { get; private set; }
        public float DamageDone { get; private set; }
        float untilWave = 1;

        public Battle(int seed, int waves = 5, Ability[] kit = null)
        {
            random = new Random(seed);
            Waves = waves;
            Hero = new Actor(Role.Hero, 0, 0, 0, 160, 100, 15, 5.6f, kit ?? Kit.Hero);
            Actors.Add(Hero);
        }

        public bool Won => Wave >= Waves && Enemies == 0 && Hero.Alive;
        public bool Over => !Hero.Alive || Won;

        public int Enemies
        {
            get
            {
                int n = 0;
                foreach (var a in Actors)
                    if (a.Team == 1 && a.Alive) n++;
                return n;
            }
        }

        public Actor Spawn(Role role, float x, float y)
        {
            var a = role switch
            {
                Role.Grunt => new Actor(role, 1, x, y, 58, 100, 0, 3.3f, Kit.Claw),
                Role.Shaman => new Actor(role, 1, x, y, 48, 100, 5, 2.8f, Kit.Hex, Kit.Mend) { Size = 0.45f },
                _ => new Actor(role, 1, x, y, 190, 100, 45, 2.3f, Kit.Slam) { Size = 0.85f },
            };
            Actors.Add(a);
            return a;
        }

        void NextWave()
        {
            Wave++;
            for (int i = 0; i < 3 + Wave * 2; i++) SpawnAtEdge(Role.Grunt);
            for (int i = 0; i < Wave / 2; i++) SpawnAtEdge(Role.Shaman);
            for (int i = 0; i < (Wave + 1) / 3; i++) SpawnAtEdge(Role.Brute);
        }

        void SpawnAtEdge(Role role)
        {
            double a = random.NextDouble() * Math.PI * 2;
            Spawn(role, (float)Math.Cos(a) * HalfWidth, (float)Math.Sin(a) * HalfHeight);
        }

        public void Step(float moveX = 0, float moveY = 0)
        {
            Time += Dt;
            if (Enemies == 0 && Wave < Waves && (untilWave -= Dt) <= 0)
            {
                untilWave = 1.5f;
                NextWave();
            }
            for (int i = 0; i < Actors.Count; i++)
            {
                var a = Actors[i];
                if (!a.Alive) continue;
                Pass(a);
                if (!a.Alive) continue;
                float mx = moveX, my = moveY;
                if (a != Hero) (mx, my) = Minds.Enemy(this, a);
                Walk(a, mx, my);
                Cast(a);
            }
            Fly();
            Push();
            Actors.RemoveAll(a => !a.Alive && a != Hero);
        }

        /// <summary> Time goes by for what is on someone </summary>
        void Pass(Actor a)
        {
            a.Mana = Math.Min(a[Stat.MaxMana], a.Mana + a[Stat.ManaRegen] * Dt);
            for (int i = 0; i < a.Cooldowns.Length; i++) a.Cooldowns[i] = Math.Max(0, a.Cooldowns[i] - Dt);
            for (int i = a.Effects.Count - 1; i >= 0 && a.Alive; i--)
            {
                if (i >= a.Effects.Count) continue;
                var active = a.Effects[i];
                active.Left -= Dt;
                if (active.Effect.Period > 0 && (active.UntilTick -= Dt) <= 1e-5f)
                {
                    active.UntilTick += active.Effect.Period;
                    Hurt(a, active.Source, active.Effect.Damage * active.Stacks);
                    Cure(a, active.Effect.Heal * active.Stacks);
                }
                if (active.Left <= 1e-5f) End(a, active);
            }
        }

        void Walk(Actor a, float mx, float my)
        {
            if (a.DashLeft > 0)
            {
                a.DashLeft -= Dt;
                a.X += a.DashX * Dt;
                a.Y += a.DashY * Dt;
            }
            else if (a.Casting == null && !a.Tags.Has(Kit.Helpless))
            {
                float length = (float)Math.Sqrt(mx * mx + my * my);
                if (length > 0.01f)
                {
                    float speed = a[Stat.Speed] * Math.Min(1, length);
                    a.FaceX = mx / length;
                    a.FaceY = my / length;
                    a.X += a.FaceX * speed * Dt;
                    a.Y += a.FaceY * speed * Dt;
                }
            }
            a.X = Math.Min(HalfWidth, Math.Max(-HalfWidth, a.X));
            a.Y = Math.Min(HalfHeight, Math.Max(-HalfHeight, a.Y));
        }

        public Refusal Use(Actor a, int slot, float aimX, float aimY)
        {
            var refusal = a.Check(slot);
            if (refusal != Refusal.None) return refusal;
            var ability = a.Abilities[slot];
            a.Mana -= ability.Cost;
            a.Cooldowns[slot] = ability.Cooldown;
            float dx = aimX - a.X, dy = aimY - a.Y, far = (float)Math.Sqrt(dx * dx + dy * dy);
            if (far > 0.01f)
            {
                a.FaceX = dx / far;
                a.FaceY = dy / far;
            }
            // What falls on the ground falls within reach
            float within = ability.Range > 0 && far > ability.Range ? ability.Range / far : 1;
            a.AimX = a.X + dx * within;
            a.AimY = a.Y + dy * within;
            a.Casting = ability;
            a.CastLeft = ability.CastTime;
            if (ability.CastTime <= 0) Cast(a);
            return Refusal.None;
        }

        void Cast(Actor a)
        {
            if (a.Casting == null) return;
            if (a.Tags.HasAny(a.Casting.BlockedBy))
            {
                Events.Add(new Event { Note = Note.Cut, X = a.X, Y = a.Y, Text = "interrupted", Team = a.Team });
                a.Casting = null;
                return;
            }
            if ((a.CastLeft -= Dt) > 0) return;
            var ability = a.Casting;
            a.Casting = null;
            Release(a, ability);
        }

        void Release(Actor a, Ability ability)
        {
            foreach (var effect in ability.OnSelf) Apply(a, effect, a);
            switch (ability.Reach)
            {
                case Reach.Projectile:
                    Shots.Add(new Shot { Source = a, Ability = ability, X = a.X, Y = a.Y, VX = a.FaceX * ability.Speed, VY = a.FaceY * ability.Speed, Left = ability.Range / ability.Speed });
                    break;
                case Reach.Area:
                case Reach.Around:
                    float x = ability.Reach == Reach.Area ? a.AimX : a.X, y = ability.Reach == Reach.Area ? a.AimY : a.Y;
                    Events.Add(new Event { Note = Note.Burst, X = x, Y = y, Amount = ability.Radius, Ability = ability, Team = a.Team });
                    for (int i = 0; i < Actors.Count; i++)
                        if (Foe(a, Actors[i]) && Far(Actors[i], x, y) < ability.Radius + Actors[i].Size) Hit(a, ability, Actors[i]);
                    break;
                case Reach.Chain:
                    Chain(a, ability);
                    break;
                case Reach.Melee:
                    for (int i = 0; i < Actors.Count; i++)
                    {
                        var b = Actors[i];
                        if (!Foe(a, b) || Far(b, a.X, a.Y) > ability.Range + b.Size) continue;
                        Hit(a, ability, b);
                        break;
                    }
                    break;
                case Reach.Ally:
                    var worst = MostHurtFriend(a, ability.Range);
                    if (worst == null) break;
                    Events.Add(new Event { Note = Note.Bolt, X = a.X, Y = a.Y, ToX = worst.X, ToY = worst.Y, Ability = ability, Team = a.Team });
                    Hit(a, ability, worst);
                    break;
                case Reach.Dash:
                    a.DashLeft = 0.18f;
                    a.DashX = a.FaceX * ability.Range / 0.18f;
                    a.DashY = a.FaceY * ability.Range / 0.18f;
                    break;
            }
        }

        void Chain(Actor a, Ability ability)
        {
            var reached = new HashSet<Actor>();
            float x = a.X, y = a.Y, aimX = a.AimX, aimY = a.AimY;
            for (int jump = 0; jump < ability.Jumps; jump++)
            {
                Actor next = null;
                float best = float.MaxValue;
                foreach (var b in Actors)
                {
                    if (!Foe(a, b) || reached.Contains(b)) continue;
                    // The first is the one nearest to the aim; the rest, nearest to the one before
                    float d = Far(b, jump == 0 ? aimX : x, jump == 0 ? aimY : y);
                    if (d < best && (jump == 0 ? Far(b, a.X, a.Y) <= ability.Range : d <= ability.Radius))
                    {
                        best = d;
                        next = b;
                    }
                }
                if (next == null) return;
                reached.Add(next);
                Events.Add(new Event { Note = Note.Bolt, X = x, Y = y, ToX = next.X, ToY = next.Y, Ability = ability, Team = a.Team });
                (x, y) = (next.X, next.Y);
                Hit(a, ability, next);
            }
        }

        void Hit(Actor source, Ability ability, Actor target)
        {
            foreach (var effect in ability.OnTarget)
                if (target.Alive) Apply(target, effect, source);
        }

        void Fly()
        {
            for (int i = Shots.Count - 1; i >= 0; i--)
            {
                var s = Shots[i];
                s.X += s.VX * Dt;
                s.Y += s.VY * Dt;
                s.Left -= Dt;
                bool done = s.Left <= 0;
                for (int k = 0; k < Actors.Count && !done; k++)
                {
                    var b = Actors[k];
                    if (!Foe(s.Source, b) || Far(b, s.X, s.Y) > s.Ability.Radius + b.Size) continue;
                    if (b.Tags.Has(Kit.Untouchable)) continue;
                    Hit(s.Source, s.Ability, b);
                    done = true;
                }
                if (done) Shots.RemoveAt(i);
                else Shots[i] = s;
            }
        }

        /// <summary> Puts an effect on someone, or says it could not </summary>
        public bool Apply(Actor target, Effect effect, Actor source)
        {
            if (target.Tags.HasAny(effect.BlockedBy)) return false;
            // Looked at before anything changes: a hit that dries its target still counts as one on a wet target
            float factor = 1;
            List<Effect> then = null;
            foreach (var r in effect.Reactions)
            {
                if (r.When.Exists && !target.Tags.Has(r.When) || r.Unless.Exists && target.Tags.Has(r.Unless)) continue;
                factor *= r.Factor;
                (then ??= new List<Effect>()).Add(r.Effect);
            }
            foreach (var tag in effect.Removes) Clear(target, tag);
            if (effect.Duration <= 0)
            {
                Hurt(target, source, effect.Damage * factor);
                Cure(target, effect.Heal);
            }
            else
            {
                var active = target.Effects.Find(e => e.Effect == effect);
                if (active == null)
                {
                    target.Effects.Add(new ActiveEffect { Effect = effect, Source = source, Left = effect.Duration, UntilTick = effect.Period });
                    target.Tags.Change(effect.Grants, 1);
                    if (effect.Grants.Length > 0 && effect.MaxStacks == 1) Events.Add(new Event { Note = Note.Status, X = target.X, Y = target.Y, Text = effect.Name.ToLowerInvariant(), Team = target.Team });
                }
                else
                {
                    active.Left = effect.Duration;
                    active.Source = source;
                    active.Stacks = Math.Min(effect.MaxStacks, active.Stacks + 1);
                }
                target.Refresh();
            }
            if (then != null)
                foreach (var e in then)
                    if (target.Alive) Apply(target, e, source);
            return true;
        }

        void End(Actor a, ActiveEffect active)
        {
            if (!a.Effects.Remove(active)) return;
            a.Tags.Change(active.Effect.Grants, -1);
            a.Refresh();
        }

        public void Clear(Actor a, Tag tag)
        {
            for (int i = a.Effects.Count - 1; i >= 0; i--)
                foreach (var grant in a.Effects[i].Effect.Grants)
                    if (grant.Is(tag))
                    {
                        End(a, a.Effects[i]);
                        break;
                    }
        }

        void Hurt(Actor target, Actor source, float damage)
        {
            if (damage <= 0 || !target.Alive) return;
            // Armour of 100 halves it; each point more is worth the same in time to live
            damage *= (source?[Stat.Attack] ?? 100) / 100 * 100 / (100 + target[Stat.Armour]);
            damage = Math.Min(damage, target.Health);
            target.Health -= damage;
            if (target.Team == 1) DamageDone += damage;
            Events.Add(new Event { Note = Note.Damage, X = target.X, Y = target.Y, Amount = damage, Team = target.Team });
            if (!target.Alive) Events.Add(new Event { Note = Note.Death, X = target.X, Y = target.Y, Amount = target.Size, Team = target.Team });
        }

        void Cure(Actor target, float heal)
        {
            heal = Math.Min(heal, target[Stat.MaxHealth] - target.Health);
            if (heal <= 0 || !target.Alive) return;
            target.Health += heal;
            Events.Add(new Event { Note = Note.Heal, X = target.X, Y = target.Y, Amount = heal, Team = target.Team });
        }

        void Push()
        {
            for (int i = 0; i < Actors.Count; i++)
                for (int k = i + 1; k < Actors.Count; k++)
                {
                    Actor a = Actors[i], b = Actors[k];
                    float dx = b.X - a.X, dy = b.Y - a.Y, room = a.Size + b.Size, d2 = dx * dx + dy * dy;
                    if (d2 >= room * room || !a.Alive || !b.Alive || a.DashLeft > 0 || b.DashLeft > 0) continue;
                    float d = (float)Math.Sqrt(d2);
                    if (d < 1e-4f) (dx, dy, d) = (1, 0, 1);
                    float share = (room - d) * 0.25f / d;
                    a.X -= dx * share;
                    a.Y -= dy * share;
                    b.X += dx * share;
                    b.Y += dy * share;
                }
        }

        public static bool Foe(Actor a, Actor b) => b.Alive && a.Team != b.Team;
        public static float Far(Actor a, float x, float y) => (float)Math.Sqrt((a.X - x) * (a.X - x) + (a.Y - y) * (a.Y - y));

        public Actor MostHurtFriend(Actor a, float range)
        {
            Actor worst = null;
            float least = 0.85f;
            foreach (var b in Actors)
            {
                float share = b.Health / b[Stat.MaxHealth];
                if (b.Team != a.Team || !b.Alive || share >= least || Far(b, a.X, a.Y) > range) continue;
                least = share;
                worst = b;
            }
            return worst;
        }
    }
}

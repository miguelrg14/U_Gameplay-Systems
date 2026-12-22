// Miguel Rodríguez Gallego
using NUnit.Framework;

namespace Gameplay.Abilities.Tests
{
    public class AbilitiesTests
    {
        static Actor Dummy(Battle battle, float x, float y, float health = 1000, float armour = 0)
        {
            var a = new Actor(Role.Grunt, 1, x, y, health, 100, armour, 0);
            battle.Actors.Add(a);
            return a;
        }

        /// <summary> A fight with no waves, where only what the test puts in happens </summary>
        static Battle Empty() => new Battle(1, 0);

        static void Run(Battle battle, float seconds)
        {
            for (int i = 0; i < seconds * 60; i++) battle.Step();
        }

        static int Slot(Battle battle, Ability ability) => System.Array.IndexOf(battle.Hero.Abilities, ability);

        [Test]
        public void ATag_BelongsToItsFamily()
        {
            Assert.IsTrue(Kit.Stunned.Is(Kit.Helpless));
            Assert.IsTrue(Kit.Stunned.Is(Kit.State));
            Assert.IsFalse(Kit.Helpless.Is(Kit.Stunned));
            Assert.IsFalse(Kit.Wet.Is(Kit.State));
            Assert.AreEqual(Kit.Stunned, Tag.Of("State.Helpless.Stunned"));
        }

        [Test]
        public void ATagHeldTwice_OutlastsTheFirstToLetGo()
        {
            var tags = new TagCounts();
            tags.Change(new[] { Kit.Stunned }, 1);
            tags.Change(new[] { Kit.Frozen }, 1);
            tags.Change(new[] { Kit.Stunned }, -1);
            Assert.IsFalse(tags.Has(Kit.Stunned));
            Assert.IsTrue(tags.Has(Kit.Helpless), "still frozen");
            tags.Change(new[] { Kit.Frozen }, -1);
            Assert.IsFalse(tags.Has(Kit.State));
            Assert.AreEqual(0, tags.Held.Count);
        }

        [Test]
        public void Modifiers_AddFirst_ThenPercentagesTogether_ThenMultipliers()
        {
            var battle = Empty();
            Effect With(Op op, float amount) => new Effect { Name = op.ToString(), Duration = 1, Modifiers = new[] { new Modifier(Stat.Attack, op, amount) } };
            // In the worst order on purpose: the result must not depend on it
            foreach (var e in new[] { With(Op.Multiply, 2), With(Op.Percent, 0.5f), With(Op.Add, 20), With(Op.Percent, 0.25f) }) battle.Apply(battle.Hero, e, null);
            Assert.AreEqual((100 + 20) * 1.75f * 2, battle.Hero[Stat.Attack], 1e-3f);
        }

        [Test]
        public void WhenEffectsEnd_AttributesAreExactlyWhatTheyWere()
        {
            var battle = Empty();
            var hero = battle.Hero;
            var before = new float[6];
            for (int i = 0; i < 6; i++) before[i] = hero[(Stat)i];
            foreach (var e in new[] { Kit.Fury, Kit.Chill, Kit.Soaked, Kit.Hexed, Kit.Freeze }) battle.Apply(hero, e, null);
            Assert.AreNotEqual(before[(int)Stat.Speed], hero[Stat.Speed]);
            Run(battle, 10);
            Assert.AreEqual(0, hero.Effects.Count);
            Assert.AreEqual(0, hero.Tags.Held.Count);
            for (int i = 0; i < 6; i++) Assert.AreEqual(before[i], hero[(Stat)i], "to the last bit");
        }

        [Test]
        public void Burning_StacksUpToFive_AndDoesItsDamageTickByTick()
        {
            var battle = Empty();
            var target = Dummy(battle, 10, 5);
            battle.Apply(target, Kit.Burn, null);
            Run(battle, 4.2f);
            Assert.AreEqual(1000 - 8 * 2.5f, target.Health, 1e-2f, "every half second for four seconds");
            for (int i = 0; i < 9; i++) battle.Apply(target, Kit.Burn, null);
            Assert.AreEqual(5, target.Effects[0].Stacks);
            float from = target.Health;
            Run(battle, 0.52f);
            Assert.AreEqual(from - 12.5f, target.Health, 1e-2f);
        }

        [Test]
        public void Water_PutsFireOut_AndKeepsItOut()
        {
            var battle = Empty();
            var target = Dummy(battle, 10, 5);
            battle.Apply(target, Kit.Burn, null);
            battle.Apply(target, Kit.Soaked, null);
            Assert.IsFalse(target.Tags.Has(Kit.Burning));
            Assert.IsFalse(battle.Apply(target, Kit.Burn, null));
            Run(battle, 8.1f);
            Assert.IsTrue(battle.Apply(target, Kit.Burn, null), "dry again");
        }

        [Test]
        public void Frost_SlowsTheDry_AndFreezesTheWet()
        {
            var battle = Empty();
            Actor dry = Dummy(battle, 3, 0), wet = Dummy(battle, -3, 0), far = Dummy(battle, 12, 0);
            battle.Apply(wet, Kit.Soaked, null);
            Assert.AreEqual(Refusal.None, battle.Use(battle.Hero, Slot(battle, Kit.FrostNova), 0, 0));
            Run(battle, 0.2f);
            Assert.IsTrue(dry.Tags.Has(Kit.Cold));
            Assert.IsFalse(dry.Tags.Has(Kit.Helpless));
            Assert.IsTrue(wet.Tags.Has(Kit.Frozen));
            Assert.IsFalse(wet.Tags.Has(Kit.Wet), "the water is now ice");
            Assert.AreEqual(0, far.Effects.Count);
        }

        [Test]
        public void Lightning_JumpsFiveTimes_AndHitsTheWetTwiceAsHard()
        {
            var battle = Empty();
            var row = new Actor[7];
            for (int i = 0; i < 7; i++) row[i] = Dummy(battle, 2 + i * 2, 0);
            battle.Apply(row[1], Kit.Soaked, null);
            battle.Use(battle.Hero, Slot(battle, Kit.Lightning), 2, 0);
            Run(battle, 0.3f);
            for (int i = 0; i < 7; i++) Assert.AreEqual(i >= 5 ? 0 : i == 1 ? 34 : 17, 1000 - row[i].Health, 1e-2f, $"number {i}");
            Assert.IsTrue(row[1].Tags.Has(Kit.Stunned));
            Assert.IsFalse(row[0].Tags.Has(Kit.Stunned));
        }

        [Test]
        public void ArmourOfAHundred_HalvesDamage()
        {
            var battle = Empty();
            Actor bare = Dummy(battle, 5, 0), clad = Dummy(battle, 8, 0, 1000, 100);
            var hit = new Effect { Name = "Hit", Damage = 40 };
            battle.Apply(bare, hit, battle.Hero);
            battle.Apply(clad, hit, battle.Hero);
            Assert.AreEqual(960, bare.Health, 1e-3f);
            Assert.AreEqual(980, clad.Health, 1e-3f);
        }

        [Test]
        public void AnAbility_SaysWhyNot_AndThenTakesNothing()
        {
            var battle = Empty();
            var hero = battle.Hero;
            int cry = Slot(battle, Kit.WarCry), nova = Slot(battle, Kit.FrostNova), fire = Slot(battle, Kit.FireBolt);
            Assert.AreEqual(Refusal.None, battle.Use(hero, cry, 0, 0));
            Assert.AreEqual(82, hero.Mana, 1e-3f);
            Assert.AreEqual(Refusal.NotReady, battle.Use(hero, cry, 0, 0));
            hero.Mana = 5;
            Assert.AreEqual(Refusal.NoMana, battle.Use(hero, nova, 0, 0));
            hero.Mana = 100;
            battle.Apply(hero, Kit.Hexed, null);
            Assert.AreEqual(Refusal.Blocked, battle.Use(hero, fire, 5, 0));
            Assert.AreEqual(100, hero.Mana, 1e-3f);
            Assert.AreEqual(0, hero.Cooldowns[fire]);
            battle.Apply(hero, Kit.Stun, null);
            Assert.AreEqual(Refusal.Blocked, battle.Use(hero, Slot(battle, Kit.Dash), 5, 0));
        }

        [Test]
        public void AStunInTheMiddle_CutsTheCastShort()
        {
            var battle = Empty();
            var target = Dummy(battle, 3, 0);
            battle.Use(battle.Hero, Slot(battle, Kit.Lightning), 3, 0);
            Run(battle, 0.1f);
            battle.Apply(battle.Hero, Kit.Stun, null);
            Run(battle, 1);
            Assert.AreEqual(1000, target.Health);
            Assert.IsNull(battle.Hero.Casting);
        }

        [Test]
        public void WhileDashing_NothingTouchesTheHero()
        {
            var battle = Empty();
            battle.Use(battle.Hero, Slot(battle, Kit.Dash), 10, 0);
            Assert.IsFalse(battle.Apply(battle.Hero, Kit.Stun, null));
            foreach (var e in Kit.Slam.OnTarget) battle.Apply(battle.Hero, e, null);
            Assert.AreEqual(battle.Hero[Stat.MaxHealth], battle.Hero.Health);
            Run(battle, 0.5f);
            Assert.That(battle.Hero.X, Is.InRange(4.5f, 5.6f));
            Assert.IsTrue(battle.Apply(battle.Hero, Kit.Stun, null));
        }

        [Test]
        public void TheSameSeed_IsTheSameFight()
        {
            (float, float, float, float) Fight()
            {
                var battle = new Battle(7);
                while (!battle.Over && battle.Time < 60)
                {
                    var (x, y) = Minds.Hero(battle);
                    battle.Step(x, y);
                    battle.Events.Clear();
                }
                return (battle.Time, battle.Hero.Health, battle.Hero.X, battle.DamageDone);
            }
            Assert.AreEqual(Fight(), Fight());
        }

        [Test]
        public void EveryAbility_CarriesSomeWeight_ButNoWaveIsHopeless()
        {
            var trial = new Trial(25);
            while (!trial.Done) trial.Go(10000);
            float full = trial.Rows[0].Waves / trial.Rows[0].Fights;
            Assert.Greater(full, 3.5f);
            Assert.Less(trial.Rows[1].Wins, 3, "without its main attack the hero cannot win");
            Assert.Less(trial.Rows[Kit.Hero.Length].Waves / trial.Rows[Kit.Hero.Length].Fights, full, "nor go as far without dodging");
        }
    }
}

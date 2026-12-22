// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Gameplay.RollbackNetcode.Tests
{
    public class FixTests
    {
        [Test]
        public void Arithmetic_IsWithinABitOfTheRealAnswer()
        {
            var random = new Random(1);
            for (int i = 0; i < 2000; i++)
            {
                int a = random.Next(-9000, 9000), b = random.Next(1, 9000);
                Fix x = Fix.Ratio(a, 1000), y = Fix.Ratio(b, 1000);
                double rx = x.Raw / 65536.0, ry = y.Raw / 65536.0;
                Assert.AreEqual(rx * ry, (x * y).Raw / 65536.0, 1.01 / 65536.0);
                Assert.AreEqual(rx / ry, (x / y).Raw / 65536.0, 1.01 / 65536.0);
                Assert.AreEqual(rx + ry, (x + y).Raw / 65536.0);
            }
        }

        [Test]
        public void Sqrt_IsTheLargestThatFits()
        {
            var random = new Random(2);
            for (int i = 0; i < 2000; i++)
            {
                long raw = random.Next(1, int.MaxValue);
                long root = Fix.Sqrt(Fix.FromRaw(raw)).Raw, n = raw << Fix.Bits;
                Assert.LessOrEqual(root * root, n);
                Assert.Greater((root + 1) * (root + 1), n);
            }
            Assert.AreEqual(Fix.Zero, Fix.Sqrt(-4));
        }
    }

    public class DiscGameTests
    {
        [Test]
        public void SameInputs_GiveTheSameGame_AndTheChecksumTellsAnyOther()
        {
            GameState a = DiscGame.Start(), b = DiscGame.Start(), c = DiscGame.Start();
            var random = new Random(3);
            for (int i = 0; i < 3000; i++)
            {
                Buttons one = (Buttons)random.Next(32), two = (Buttons)random.Next(32);
                DiscGame.Step(ref a, one, two);
                DiscGame.Step(ref b, one, two);
                DiscGame.Step(ref c, i == 200 ? one ^ Buttons.Left : one, two);
            }
            Assert.AreEqual(a.Checksum(), b.Checksum());
            Assert.AreNotEqual(a.Checksum(), c.Checksum());
        }

        [Test]
        public void NothingLeavesTheArena()
        {
            var s = DiscGame.Start();
            var random = new Random(4);
            Buttons one = 0, two = 0;
            for (int i = 0; i < 20000; i++)
            {
                if (i % 20 == 0) (one, two) = ((Buttons)random.Next(32), (Buttons)random.Next(32));
                DiscGame.Step(ref s, one, two);
                foreach (var body in new[] { s.A, s.B })
                {
                    Assert.LessOrEqual(Math.Abs(body.Position.X.ToFloat()), 7.41f);
                    Assert.LessOrEqual(Math.Abs(body.Position.Y.ToFloat()), 3.41f);
                }
                Assert.LessOrEqual(Math.Abs(s.Ball.Position.X.ToFloat()), 9.2f);
                Assert.LessOrEqual(Math.Abs(s.Ball.Position.Y.ToFloat()), 3.61f);
            }
        }

        [Test]
        public void ABallPastTheLine_IsAGoalForTheOtherSide_AndPlayStartsAgain()
        {
            var s = DiscGame.Start();
            s.Pause = 0;
            s.Ball.Position = new Fix2(7, 0);
            s.Ball.Velocity = new Fix2(Fix.Ratio(1, 2), 0);
            for (int i = 0; i < 10; i++) DiscGame.Step(ref s, 0, 0);
            Assert.AreEqual((1, 0), (s.ScoreA, s.ScoreB));
            for (int i = 0; i < DiscGame.PauseAfterGoal; i++) DiscGame.Step(ref s, 0, 0);
            Assert.AreEqual(0f, s.Ball.Position.X.ToFloat());
            Assert.AreEqual((1, 0), (s.ScoreA, s.ScoreB), "counted once");
        }

        [Test]
        public void Dash_NeedsADirectionAndTimeToRecharge()
        {
            var s = DiscGame.Start();
            DiscGame.Step(ref s, Buttons.Dash, 0);
            Assert.AreEqual(0, s.CooldownA);
            DiscGame.Step(ref s, Buttons.Dash | Buttons.Right, 0);
            Assert.AreEqual(DiscGame.DashCooldown, s.CooldownA);
            float fast = s.A.Velocity.X.ToFloat();
            DiscGame.Step(ref s, Buttons.Dash | Buttons.Right, 0);
            Assert.Less(s.A.Velocity.X.ToFloat(), fast);
        }
    }

    public class MatchTests
    {
        static Match Play(Strategy strategy, float latency, float jitter, float loss, int delay, double seconds, int seed = 5, Action<Match> set = null, double gap = 0)
        {
            var match = new Match(seed, gap);
            match.Wire.Latency = latency;
            match.Wire.Jitter = jitter;
            match.Wire.Loss = loss;
            for (int i = 0; i < 2; i++)
            {
                match.Players[i] = new Bot(seed + i).Think;
                match.Machines[i].Strategy = strategy;
                match.Machines[i].InputDelay = delay;
            }
            set?.Invoke(match);
            match.Advance(seconds * 1000.0);
            return match;
        }

        static float Speed(Match match, double seconds) => (float)(match.Machines[0].State.Tick / (seconds * DiscGame.TicksPerSecond));

        [TestCase(0f, 0f, 0f, 0)]
        [TestCase(60f, 20f, 0.05f, 2)]
        [TestCase(100f, 80f, 0.4f, 1)]
        [TestCase(240f, 100f, 0.3f, 0)]
        public void Rollback_EndsWithTheGameThatPerfectKnowledgeWouldHavePlayed(float latency, float jitter, float loss, int delay)
        {
            var pressed = new[] { new Dictionary<int, Buttons>(), new Dictionary<int, Buttons>() };
            var match = Play(Strategy.Rollback, latency, jitter, loss, delay, 40, set: m => m.Beaten = (machine, moved) =>
            {
                if (moved) pressed[machine.Player][machine.State.Tick - 1] = machine.MineAt(machine.State.Tick - 1);
            });
            int tick = Math.Min(match.Machines[0].Confirmed, match.Machines[1].Confirmed);
            Assert.Greater(tick, 600);
            var truth = DiscGame.Start();
            while (truth.Tick < tick) DiscGame.Step(ref truth, pressed[0][truth.Tick], pressed[1][truth.Tick]);
            foreach (var machine in match.Machines)
            {
                Assert.AreEqual(truth.Checksum(), machine.StateAt(tick).Checksum());
                Assert.AreEqual(-1, machine.DesyncAt);
                Assert.Greater(machine.ChecksPassed, 100);
            }
        }

        [Test]
        public void Rollback_KeepsFullSpeed_WhereWaitingDoesNot()
        {
            Assert.Greater(Speed(Play(Strategy.Rollback, 100, 10, 0.05f, 2, 30), 30), 0.98f);
            var waiting = Play(Strategy.Wait, 100, 10, 0.05f, 2, 30);
            Assert.Less(Speed(waiting, 30), 0.55f);
            Assert.AreEqual(0, waiting.Machines[0].Rollbacks);
            Assert.AreEqual(-1, waiting.Machines[0].DesyncAt);
        }

        [Test]
        public void EnoughInputDelay_MakesWaitingSmooth()
        {
            Assert.Greater(Speed(Play(Strategy.Wait, 60, 5, 0f, 7, 30), 30), 0.97f);
        }

        [Test]
        public void InputDelay_LeavesFewerTicksToReplay()
        {
            int none = 0, some = 0;
            for (int seed = 1; seed <= 4; seed++)
            {
                none += Play(Strategy.Rollback, 60, 10, 0, 0, 40, seed).Machines[1].DeepestRollback;
                some += Play(Strategy.Rollback, 60, 10, 0, 4, 40, seed).Machines[1].DeepestRollback;
            }
            Assert.Less(some, none * 0.7f);
        }

        [Test]
        public void GuessingWithoutCorrecting_IsFoundOutByTheChecksums()
        {
            var match = Play(Strategy.GuessOnly, 60, 10, 0, 2, 20);
            Assert.GreaterOrEqual(match.Machines[0].DesyncAt, 0);
            Assert.GreaterOrEqual(match.Machines[1].DesyncAt, 0);
        }

        [Test]
        public void AMachineThatStartsLate_EndsUpInStep()
        {
            int Gap(bool keep)
            {
                var match = Play(Strategy.Rollback, 60, 5, 0, 2, 40, set: m =>
                {
                    m.Drift = 0f;
                    foreach (var x in m.Machines) x.KeepInStep = keep;
                }, gap: 150);
                return Math.Abs(match.Machines[0].State.Tick - match.Machines[1].State.Tick);
            }
            Assert.Less(Gap(true), 3);
            Assert.Greater(Gap(false), 5);
        }

        [Test]
        public void WithoutAnyPackets_ItStopsAtTheLimitOfGuesses()
        {
            var match = Play(Strategy.Rollback, 60, 0, 1f, 2, 5);
            Assert.AreEqual(match.Machines[0].MaxGuess, match.Machines[0].State.Tick);
            match.Wire.Loss = 0f;
            match.Advance(3000);
            Assert.Greater(match.Machines[0].State.Tick, 150, "and goes on when the network comes back");
            Assert.AreEqual(-1, match.Machines[0].DesyncAt);
        }

        [Test]
        public void ChangingTheDelayInTheMiddle_LosesNothing()
        {
            var match = Play(Strategy.Rollback, 60, 20, 0.1f, 2, 10);
            foreach (int delay in new[] { 8, 0, 5, 1 })
            {
                foreach (var machine in match.Machines) machine.InputDelay = delay;
                match.Advance(4000);
            }
            Assert.Greater(match.Machines[0].State.Tick, 1500);
            Assert.AreEqual(-1, match.Machines[0].DesyncAt);
            Assert.AreEqual(-1, match.Machines[1].DesyncAt);
        }

        [Test]
        public void Ping_IsMeasuredFromTheEchoes()
        {
            var match = Play(Strategy.Rollback, 80, 0, 0, 2, 20);
            // Up to one tick more each way: mail is read once per tick
            Assert.That(match.Machines[0].Ping, Is.InRange(160.0, 160.0 + 34.0));
        }
    }
}

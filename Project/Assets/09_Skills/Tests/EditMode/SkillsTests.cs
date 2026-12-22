// Miguel Rodríguez Gallego
using System.Linq;
using NUnit.Framework;

namespace Gameplay.Skills.Tests
{
    public class SkillsTests
    {
        static Hero Rich(int skill = 100, int points = 60)
        {
            var h = new Hero { Points = points, Level = points + 1, Unplaced = points };
            for (int s = 0; s < h.Skills.Length; s++) h.Skills[s] = skill;
            return h;
        }

        [Test]
        public void EveryStarCanBeReached_AndAsksForMoreEachTime()
        {
            var h = Rich(points: 300);
            for (int pass = 0; pass < 40; pass++) foreach (var p in Stars.All) h.Take(p);
            foreach (var p in Stars.All)
            {
                Assert.AreEqual(p.Ranks, h.Ranks[p.Id], p.Name);
                for (int r = 1; r < p.Ranks; r++) Assert.Greater(p.Needs[r], p.Needs[r - 1], p.Name);
                foreach (var f in p.From) Assert.AreEqual(p.Skill, f.Skill);
            }
        }

        [Test]
        public void AStarNeedsAPath_ASkillAndAPoint()
        {
            var cut = Stars.Named("Measured Cut");
            Assert.AreEqual(Refusal.Path, Rich().Check(cut));
            var h = Rich(15);
            Assert.IsTrue(h.Take(Stars.Named("Edge")));
            Assert.AreEqual(Refusal.Skill, h.Check(cut));
            h.Skills[(int)Skill.Blades] = 20;
            h.Points = 0;
            Assert.AreEqual(Refusal.NoPoints, h.Check(cut));
        }

        [Test]
        public void GivingStarsBack_LeavesNothingBehind()
        {
            var h = Rich();
            float before = h.Value(Stat.Blade, When.Hurt);
            string[] names = { "Edge", "Measured Cut", "Long Reach", "Cornered" };
            foreach (string n in names) Assert.IsTrue(h.Take(Stars.Named(n)), n);
            Assert.Greater(h.Value(Stat.Blade, When.Hurt), before * 1.5f);
            Assert.IsFalse(h.GiveBack(Stars.Named("Edge")), "Others hang from it");
            Assert.IsTrue(h.GiveBack(Stars.Named("Measured Cut")), "Cornered still hangs from Long Reach");
            Assert.IsFalse(h.GiveBack(Stars.Named("Long Reach")));
            foreach (string n in new[] { "Cornered", "Long Reach", "Edge" }) Assert.IsTrue(h.GiveBack(Stars.Named(n)), n);
            Assert.AreEqual(before, h.Value(Stat.Blade, When.Hurt));
            Assert.AreEqual(60, h.Points);
        }

        [Test]
        public void ABonusOnlyCountsInItsSituation()
        {
            var h = Rich();
            h.Take(Stars.Named("Soft Step"));
            h.Take(Stars.Named("Backstab"));
            Assert.AreEqual(1.8f - 0f, 1f + (h.Value(Stat.Blade, When.Unseen) - h.Value(Stat.Blade)) / Hero.BaseOf(Stat.Blade), 1e-4f);
        }

        [Test]
        public void TheSameThingOverAndOver_StopsTeaching_AndOthersBringItBack()
        {
            var h = new Hero();
            float first = h.Use(Skill.Smithing, 10f, "forge"), last = 0f;
            for (int i = 0; i < 60; i++) last = h.Use(Skill.Smithing, 10f, "forge");
            Assert.Less(last, first * 0.05f);
            for (int i = 0; i < 220; i++) h.Use((Skill)(3 + i % 3), 1f, "other" + i % 3);
            Assert.AreEqual(first, h.Use(Skill.Smithing, 10f, "forge"), 1e-3f);
        }

        [Test]
        public void StartingOver_GivesTheStarsBack()
        {
            var h = Rich();
            h.Take(Stars.Named("Kindle"));
            h.Take(Stars.Named("Pyre"));
            Assert.IsTrue(h.StartOver(Skill.Flame));
            Assert.AreEqual(60, h.Points);
            Assert.AreEqual(Hero.FirstSkill, h.Skills[(int)Skill.Flame]);
            Assert.IsFalse(h.StartOver(Skill.Flame));
            Assert.IsTrue(h.Sound());
        }

        static Road Walk(Calling calling, int seed, float seconds, bool noStars = false)
        {
            var road = new Road(new Hero(), seed);
            var walker = new Walker(calling) { NoStars = noStars };
            for (float t = 0f; t < seconds; t += 0.05f) { walker.Think(road); road.Step(0.05f); }
            return road;
        }

        [Test]
        public void AHeroGoesIntoALineOfTextAndBack()
        {
            foreach (Calling c in System.Enum.GetValues(typeof(Calling)))
            {
                var h = Walk(c, 3, 900f).Hero;
                var back = Hero.FromCode(h.Code());
                Assert.IsNotNull(back, c.ToString());
                CollectionAssert.AreEqual(h.Ranks, back.Ranks);
                CollectionAssert.AreEqual(h.Skills, back.Skills);
                Assert.AreEqual(h.Points, back.Points);
                Assert.AreEqual(h.Value(Stat.Bow, When.Unseen), back.Value(Stat.Bow, When.Unseen));
            }
        }

        [Test]
        public void AHeroNobodyCouldHaveGotTo_IsRefused()
        {
            Assert.IsNull(Hero.FromCode("hello"));
            Assert.IsNull(Hero.FromCode(""));
            string good = Walk(Calling.Warrior, 3, 600f).Hero.Code();
            Assert.IsNull(Hero.FromCode((good[0] == 'A' ? 'B' : 'A') + good.Substring(1)));
            var cheat = Rich(10);
            cheat.Ranks[Stars.Named("Master of the Blade").Id] = 1;
            cheat.Points--;
            Assert.IsNull(Hero.FromCode(cheat.Code()), "A star out of its skill and path");
        }

        [Test]
        public void TheSameSeed_IsTheSameRoad()
        {
            Road a = Walk(Calling.Thief, 9, 600f), b = Walk(Calling.Thief, 9, 600f);
            Assert.AreEqual(a.Gold, b.Gold);
            Assert.AreEqual(a.Hero.Code(), b.Hero.Code());
        }

        [Test]
        public void EveryCallingWorks_AndStarsAreWorthTheirWhile()
        {
            foreach (Calling c in System.Enum.GetValues(typeof(Calling)))
            {
                var with = Enumerable.Range(0, 4).Select(i => Walk(c, i, 1800f)).ToArray();
                float without = (float)Enumerable.Range(0, 4).Average(i => Walk(c, i, 1800f, true).Miles);
                float miles = (float)with.Average(r => r.Miles);
                TestContext.WriteLine($"{c}: {miles:0} miles with stars, {without:0} without, level {with.Average(r => r.Hero.Level):0.0}");
                Assert.Greater(miles, 1.4f * without, c.ToString());
                Assert.Greater(with.Min(r => r.Hero.Level), 14, c.ToString());
            }
        }
    }
}

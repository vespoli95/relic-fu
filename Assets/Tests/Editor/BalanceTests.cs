using NUnit.Framework;
using RelicRumble.Classes;
using RelicRumble.Config;
using RelicRumble.EditorTools;

namespace RelicRumble.Tests
{
    /// <summary>How the balance playtest judges its duels. The duels themselves run on GitHub when a character changes.</summary>
    public class BalanceTests
    {
        /// <summary>The Templar wins this many out of a hundred against the Ranger. The rest are even.</summary>
        private static BalanceScore Score(int templarWins)
        {
            var score = new BalanceScore();
            for (int i = 0; i < 100; i++)
            {
                if (i < templarWins) score.Win(ClassId.Templar, ClassId.Ranger);
                else score.Win(ClassId.Ranger, ClassId.Templar);
            }
            var rest = new[] { ClassId.Necromancer, ClassId.Pyromancer, ClassId.Bandit, ClassId.Warlord, ClassId.Witch, ClassId.Priest };
            for (int i = 0; i < rest.Length; i++) score.Win(rest[i], rest[(i + 1) % rest.Length]);
            return score;
        }

        [Test]
        public void WinningOverThreeQuartersOrUnderOneQuarterIsAProblem()
        {
            Assert.IsEmpty(Score(75).Problems());
            Assert.IsEmpty(Score(25).Problems());
            var problems = Score(76).Problems();
            Assert.AreEqual(2, problems.Count);
            StringAssert.Contains("Templar is too strong", problems[0]);
            StringAssert.Contains("Ranger is too weak", problems[1]);
        }

        [Test]
        public void DrawsDoNotChangeTheWinRate()
        {
            var score = Score(60);
            for (int i = 0; i < 50; i++) score.Draw(ClassId.Templar, ClassId.Ranger);
            Assert.AreEqual(.6f, score.WinRate(ClassId.Templar).Value, .001f);
            Assert.AreEqual(156, score.Duels);
            StringAssert.Contains("| **Templar** | 60% | 50 |", score.Table());
        }

        [Test]
        public void ACharacterWithNoResultIsAProblem()
        {
            var score = new BalanceScore();
            score.Draw(ClassId.Templar, ClassId.Ranger);
            Assert.IsNull(score.WinRate(ClassId.Templar));
            Assert.AreEqual(ClassCatalog.All.Count, score.Problems().Count);
        }
    }
}

using NUnit.Framework;
using Polka.Model;
using Polka.Rules;

namespace Polka.Tests
{
    public class SkillScorerTests
    {
        [Test] public void NoEvents_IsMinusOne()
        {
            var s = new SkillScorer();
            Assert.AreEqual(-1, s.Value(Skill.Steadiness));
            Assert.AreEqual("нет данных", SkillScorer.Level(-1));
        }

        [Test] public void WrongReason_CountsAsHalfMistake()
        {
            var s = new SkillScorer();
            s.Add(new SkillEvent(Skill.Regulation, 1, "ok"));
            s.Add(new SkillEvent(Skill.Regulation, 0.5f, "wrong reason"));
            Assert.AreEqual(75, s.Value(Skill.Regulation));
            Assert.AreEqual("с наставником", SkillScorer.Level(75));
        }

        [Test] public void Levels()
        {
            Assert.AreEqual("готов", SkillScorer.Level(80));
            Assert.AreEqual("с наставником", SkillScorer.Level(60));
            Assert.AreEqual("нужна тренировка", SkillScorer.Level(59));
        }

        [Test] public void SwapAccepted_HitsAttention_NotRegulation()
        {
            var ev = new DecisionEvaluator(TestData.Db);
            var cs = CaseState.Create(TestData.Db.Client("master"), 60);
            var r = ev.Evaluate(cs, Decision.AcceptReturn, null);
            var s = new SkillScorer();
            s.Apply(r);
            Assert.AreEqual(0, s.Value(Skill.Attention));
            Assert.AreEqual(0, s.Events(Skill.Regulation));
        }

        [Test] public void FoundHiddenFeatures_RaiseAttention()
        {
            var ev = new DecisionEvaluator(TestData.Db);
            var cs = CaseState.Create(TestData.Db.Client("master"), 60);
            cs.FoundFeatures.Add(CaseState.Key("I09", "weight_mismatch"));
            var r = ev.Evaluate(cs, Decision.Refuse, "6.1");
            var s = new SkillScorer();
            s.Apply(r);
            Assert.AreEqual(100, s.Value(Skill.Attention));
            Assert.AreEqual(100, s.Value(Skill.Regulation));
            Assert.AreEqual(100, s.Value(Skill.Independence));
        }
    }
}

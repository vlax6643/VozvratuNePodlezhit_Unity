using NUnit.Framework;
using Polka.Model;
using Polka.Rules;

namespace Polka.Tests
{
    public class EconomyTests
    {
        [Test] public void RatingStartsAt46_AndUsesLast20()
        {
            var rating = new RatingService(TestData.Db.Shift.RatingHistory);
            Assert.AreEqual(4.6f, rating.Rating, 1e-4f);
            rating.Add(1); // вытесняет самый старый отзыв (5)
            Assert.AreEqual((4.6f * 20 - 5 + 1) / 20f, rating.Rating, 1e-4f);
        }

        [Test] public void ReviewClampedTo1_5()
        {
            var rating = new RatingService(new int[0]);
            rating.Add(-3);
            rating.Add(9);
            CollectionAssert.AreEqual(new[] { 1, 5 }, rating.Reviews);
        }

        [Test] public void Economy_SumsIncomeAndLosses()
        {
            var ev = new DecisionEvaluator(TestData.Db);
            var eco = new EconomyService();

            var olga = CaseState.Create(TestData.Db.Client("olga"), 120);
            olga.Get("I01").Scanned = true;
            eco.Apply(ev.Evaluate(olga, Decision.Give, null));          // +40

            var master = CaseState.Create(TestData.Db.Client("master"), 60);
            eco.Apply(ev.Evaluate(master, Decision.AcceptReturn, null)); // −14 990

            Assert.AreEqual(40, eco.Income);
            Assert.AreEqual(-14990, eco.Losses);
            Assert.AreEqual(-14950, eco.Money);
        }

        [Test] public void PerfectShift_MeetsGoals()
        {
            var rating = CorrectShift(out var eco, cs => { });
            Assert.AreEqual(40 * 3 + 20 * 5, eco.Money);
            Assert.That(rating.Rating, Is.GreaterThanOrEqualTo(TestData.Db.Shift.Goals.Rating));
        }

        /// <summary>Смена, где все восемь решений верны; prepare настраивает дело перед решением.</summary>
        private static RatingService CorrectShift(out EconomyService economy, System.Action<CaseState> prepare)
        {
            var db = TestData.Db;
            var ev = new DecisionEvaluator(db);
            var eco = economy = new EconomyService();
            var rating = new RatingService(db.Shift.RatingHistory);
            var (olga, kirill, marina, nina, denis, artem, valentina, master) =
                (C("olga"), C("kirill"), C("marina"), C("nina"), C("denis"), C("artem"), C("valentina"), C("master"));
            foreach (var cs in new[] { olga, kirill, marina, artem }) foreach (var i in cs.Items) i.Scanned = true;
            kirill.Get("I02").OpenedAt = 660; kirill.Get("I02").WasInFitting = true; kirill.Get("I02").RecheckedAfterFitting = true;
            marina.Get("I04").OpenedAt = 710; marina.DefectClaimedAtCounter = true;
            artem.Get("I07").OpenedAt = 945;
            nina.Explained = true;
            valentina.Get("I08").Scanned = true;

            void Do(CaseState cs, Decision d, string rule) { prepare(cs); var r = ev.Evaluate(cs, d, rule); Assert.IsEmpty(r.Mistakes, cs.Client.Id); eco.Apply(r); rating.Apply(r); }
            Do(olga, Decision.Give, null);
            Do(kirill, Decision.PartialRefusal, null);
            Do(marina, Decision.DefectReturn, "5.1");
            Do(nina, Decision.Refuse, "4.1");
            Do(denis, Decision.Refuse, "3.2");
            Do(artem, Decision.Give, null);
            Do(valentina, Decision.AcceptReturn, null);
            Do(master, Decision.Refuse, "6.1");

            return rating;
        }

        [Test] public void SlowButCorrectShift_WithExplainedRefusals_MeetsRatingGoal()
        {
            // Все решения верны, отказы объяснены, но пятеро из восьми прождали больше половины терпения
            var slow = new[] { "kirill", "marina", "denis", "artem", "master" };
            var rating = CorrectShift(out _, cs =>
            {
                cs.Explained = true;
                if (System.Array.IndexOf(slow, cs.Client.Id) >= 0) cs.WaitedSec = cs.PatienceTotal * 0.6f;
            });
            Assert.That(rating.Rating, Is.GreaterThanOrEqualTo(TestData.Db.Shift.Goals.Rating));
        }

        private static CaseState C(string id)
        {
            var c = TestData.Db.Client(id);
            return CaseState.Create(c, TestData.Db.Shift.PatienceAt(c.ArriveMinute, c.Type));
        }
    }
}

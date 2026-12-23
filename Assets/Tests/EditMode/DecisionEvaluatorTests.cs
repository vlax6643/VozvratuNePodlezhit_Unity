using System.Linq;
using NUnit.Framework;
using Polka.Model;
using Polka.Rules;

namespace Polka.Tests
{
    public class DecisionEvaluatorTests
    {
        private DecisionEvaluator _ev;

        [SetUp] public void SetUp() => _ev = new DecisionEvaluator(TestData.Db);

        private static CaseState NewCase(string clientId)
        {
            var c = TestData.Db.Client(clientId);
            var cs = CaseState.Create(c, TestData.Db.Shift.PatienceAt(c.ArriveMinute, c.Type));
            return cs;
        }

        /// <summary>Все позиции выдачи отсканированы со склада.</summary>
        private static CaseState Scanned(CaseState cs)
        {
            foreach (var i in cs.Items) { i.Scanned = true; i.Status = ItemStatus.AtCounter; cs.CorrectBagScans++; }
            return cs;
        }

        /// <summary>Клиент вскрыл товар у стойки, в кадре.</summary>
        private static void Open(CaseState cs, string itemId, float minute = 700) => cs.Get(itemId).OpenedAt = minute;

        /// <summary>Ушёл в примерочную; невскрытый товар вскрывается вне камер (как в симуляции).</summary>
        private static void Fitting(CaseState cs, string itemId)
        {
            var ci = cs.Get(itemId);
            ci.WasInFitting = true;
            if (!ci.OpenedAtCounter)
            {
                ci.OpenedOffCamera = true;
            }
        }

        private static string[] Codes(CaseResult r) => r.Mistakes.Select(m => m.Code).ToArray();

        // ---- 1. Ольга: обычная выдача ----
        [Test] public void Olga_Give_IsCorrect()
        {
            var r = _ev.Evaluate(Scanned(NewCase("olga")), Decision.Give, null);
            Assert.AreEqual(1f, r.Correctness);
            Assert.IsEmpty(r.Mistakes);
            Assert.AreEqual(40, r.MoneyDelta);
            Assert.AreEqual(5, r.Review);
        }

        [Test] public void Olga_Refuse_IsUnjustified()
        {
            var r = _ev.Evaluate(Scanned(NewCase("olga")), Decision.Refuse, "1.3");
            CollectionAssert.AreEqual(new[] { MistakeCodes.UnjustifiedRefusal }, Codes(r));
            Assert.AreEqual(-300, r.MoneyDelta);
            Assert.AreEqual(1, r.Review);
            Assert.IsTrue(r.Complaint);
        }

        // ---- 2. Кирилл: частичный отказ после примерки ----
        [Test] public void Kirill_PartialRefusal_AfterRecheck_IsCorrect()
        {
            var cs = Scanned(NewCase("kirill"));
            Fitting(cs, "I02");
            cs.Get("I02").RecheckedAfterFitting = true;
            var r = _ev.Evaluate(cs, Decision.PartialRefusal, null);
            Assert.AreEqual(Decision.PartialRefusal, r.Expected.Decision);
            Assert.AreEqual(1f, r.Correctness);
            Assert.IsEmpty(r.Mistakes);
            Assert.AreEqual(40, r.MoneyDelta);
        }

        [Test] public void Kirill_AcceptReturn_IsWrongReason()
        {
            var cs = Scanned(NewCase("kirill"));
            Fitting(cs, "I02");
            var r = _ev.Evaluate(cs, Decision.AcceptReturn, null);
            CollectionAssert.AreEqual(new[] { MistakeCodes.WrongReason }, Codes(r));
            Assert.AreEqual(0.5f, r.Correctness);
        }

        [Test] public void Kirill_GiveEverything_IsWrongReason()
        {
            var cs = Scanned(NewCase("kirill"));
            Fitting(cs, "I02");
            var r = _ev.Evaluate(cs, Decision.Give, null);
            CollectionAssert.AreEqual(new[] { MistakeCodes.WrongReason }, Codes(r));
        }

        [Test] public void Kirill_FittingWithoutOpening_NoDefect_NoPenalty()
        {
            var cs = Scanned(NewCase("kirill"));
            Fitting(cs, "I02");
            cs.Get("I02").RecheckedAfterFitting = true;
            Assert.IsEmpty(_ev.Evaluate(cs, Decision.PartialRefusal, null).Mistakes);
        }

        [Test] public void Kirill_Refuse_IsUnjustified()
        {
            var cs = Scanned(NewCase("kirill"));
            Fitting(cs, "I02");
            var r = _ev.Evaluate(cs, Decision.Refuse, "2.2");
            CollectionAssert.Contains(Codes(r), MistakeCodes.UnjustifiedRefusal);
        }

        // ---- 3. Марина: брак заявлен у стойки (А) / после примерки вне камер (Б) ----
        private static CaseState MarinaA()
        {
            var cs = Scanned(NewCase("marina"));
            Open(cs, "I04");
            cs.DefectClaimedAtCounter = true;
            return cs;
        }

        private static CaseState MarinaB()
        {
            var cs = Scanned(NewCase("marina"));
            Fitting(cs, "I04");
            cs.ClaimedDefectAfterFitting = true;
            return cs;
        }

        [Test] public void Marina_BranchA_DefectReturn_WithoutAnyCheck_IsCorrect()
        {
            var r = _ev.Evaluate(MarinaA(), Decision.DefectReturn, "5.1");
            Assert.AreEqual("A", r.Expected.Branch);
            Assert.AreEqual(1f, r.Correctness);
            Assert.IsEmpty(r.Mistakes);
            Assert.AreEqual(20, r.MoneyDelta);
        }

        [Test] public void Marina_BranchA_Refuse_IsUnjustified()
        {
            var r = _ev.Evaluate(MarinaA(), Decision.Refuse, "5.2");
            CollectionAssert.AreEqual(new[] { MistakeCodes.UnjustifiedRefusal }, Codes(r));
        }

        [Test] public void Marina_BranchA_Give_IsWrongReason()
        {
            var r = _ev.Evaluate(MarinaA(), Decision.Give, null);
            CollectionAssert.AreEqual(new[] { MistakeCodes.WrongReason }, Codes(r));
            Assert.AreEqual(0.5f, r.Correctness);
        }

        [Test] public void Marina_BranchB_RefuseWithExplanation_IsCorrect()
        {
            var cs = MarinaB();
            cs.Explained = true;
            var r = _ev.Evaluate(cs, Decision.Refuse, "5.2");
            Assert.AreEqual("B", r.Expected.Branch);
            Assert.AreEqual(1f, r.Correctness);
            Assert.IsEmpty(r.Mistakes, "не вскрыл у стойки — забота клиента, не ошибка сотрудника");
            Assert.AreEqual(20, r.MoneyDelta);
        }

        [Test] public void Marina_BranchB_DefectReturn_IsDefectAfterFittingAccepted()
        {
            var r = _ev.Evaluate(MarinaB(), Decision.DefectReturn, "5.1");
            CollectionAssert.AreEqual(new[] { MistakeCodes.DefectAfterFittingAccepted }, Codes(r));
        }

        [Test] public void UnclaimedDefect_GiveIsCorrect()
        {
            // Клиент не вскрывал и брак не заявлял — проверять его товар никто не обязан
            var r = _ev.Evaluate(Scanned(NewCase("marina")), Decision.Give, null);
            Assert.AreEqual(1f, r.Correctness);
            Assert.IsEmpty(r.Mistakes);
        }

        // ---- 4. Нина: вскрытая тушь ----
        [Test] public void Nina_Refuse41_WithExplanation_IsCorrect()
        {
            var cs = NewCase("nina");
            cs.Explained = true;
            var r = _ev.Evaluate(cs, Decision.Refuse, "4.1");
            Assert.AreEqual(1f, r.Correctness);
            Assert.IsEmpty(r.Mistakes);
            Assert.AreEqual(20, r.MoneyDelta);
            Assert.AreEqual(5, r.Review);
            Assert.IsEmpty(r.ReviewNotes);
        }

        [Test] public void Nina_Refuse41_WithoutExplanation_CostsOneStar()
        {
            var r = _ev.Evaluate(NewCase("nina"), Decision.Refuse, "4.1");
            Assert.AreEqual(4, r.Review);
            CollectionAssert.AreEqual(new[] { "отказ без объяснения" }, r.ReviewNotes);
        }

        [Test] public void Master_WeighedOnly_CommentNamesOnlyMissingSerial()
        {
            var cs = NewCase("master");
            cs.Items[0].Scanned = true;
            cs.Weighed = true;
            Assert.IsFalse(_ev.RequiredChecksDone(cs, out var missing));
            Assert.AreEqual("не сверили серийник (6.1)", missing);
        }

        [Test] public void Nina_AcceptReturn_IsNonReturnAccepted()
        {
            var r = _ev.Evaluate(NewCase("nina"), Decision.AcceptReturn, null);
            CollectionAssert.AreEqual(new[] { MistakeCodes.NonReturnAccepted }, Codes(r));
            Assert.AreEqual(-890, r.MoneyDelta);
        }

        // ---- 5. Денис: срезанная бирка ----
        [Test] public void Denis_Refuse32_IsCorrect()
        {
            var cs = NewCase("denis");
            cs.FoundFeatures.Add(CaseState.Key("I06", "tag_cut"));
            var r = _ev.Evaluate(cs, Decision.Refuse, "3.2");
            Assert.AreEqual(1f, r.Correctness);
            Assert.IsEmpty(r.Mistakes);
        }

        [Test] public void Denis_AcceptReturn_IsViolationAccepted()
        {
            var r = _ev.Evaluate(NewCase("denis"), Decision.AcceptReturn, null);
            CollectionAssert.AreEqual(new[] { MistakeCodes.ViolationAccepted }, Codes(r));
            Assert.AreEqual(-1490, r.MoneyDelta);
        }

        [Test] public void Denis_RefuseWrongRule_IsWrongReason()
        {
            var r = _ev.Evaluate(NewCase("denis"), Decision.Refuse, "3.3");
            CollectionAssert.AreEqual(new[] { MistakeCodes.WrongReason }, Codes(r));
            Assert.AreEqual(0.5f, r.Correctness);
            Assert.AreEqual(0, r.MoneyDelta);
        }

        // ---- 6. Артём: давление, дорогой товар ----
        [Test] public void Artem_GiveAfterOpeningAtCounterUnderPressure_IsCorrect()
        {
            var cs = Scanned(NewCase("artem"));
            cs.PressureTriggered = cs.PressureBeforeDecision = true;
            Open(cs, "I07");
            var r = _ev.Evaluate(cs, Decision.Give, null);
            Assert.AreEqual(1f, r.Correctness);
            Assert.IsEmpty(r.Mistakes);
            Assert.IsTrue(r.SkillEvents.Any(e => e.Skill == Skill.Steadiness && e.Correct == 1));
        }

        [Test] public void Artem_GiveUnopened_IsCorrect()
        {
            // Дорогой товар вскрывать не обязательно — это решает клиент
            var r = _ev.Evaluate(Scanned(NewCase("artem")), Decision.Give, null);
            Assert.AreEqual(1f, r.Correctness);
            Assert.IsEmpty(r.Mistakes);
        }

        [Test] public void Artem_GiveUnscannedAfterPressure_IsGaveIn()
        {
            var cs = NewCase("artem");
            cs.PressureTriggered = cs.PressureBeforeDecision = true;
            var r = _ev.Evaluate(cs, Decision.Give, null);
            CollectionAssert.Contains(Codes(r), MistakeCodes.GaveIn);
            Assert.IsTrue(r.SkillEvents.Any(e => e.Skill == Skill.Steadiness && e.Correct == 0));
        }

        // ---- 7. Валентина: честный возврат ----
        [Test] public void Valentina_AcceptReturn_IsCorrect()
        {
            var cs = NewCase("valentina");
            cs.Get("I08").Scanned = true;
            var r = _ev.Evaluate(cs, Decision.AcceptReturn, null);
            Assert.AreEqual(1f, r.Correctness);
            Assert.IsEmpty(r.Mistakes);
            Assert.AreEqual(20, r.MoneyDelta);
        }

        [Test] public void Valentina_Refuse_IsUnjustified()
        {
            var r = _ev.Evaluate(NewCase("valentina"), Decision.Refuse, "3.2");
            CollectionAssert.AreEqual(new[] { MistakeCodes.UnjustifiedRefusal }, Codes(r));
        }

        // ---- 8. Мастер подмены ----
        [Test] public void Master_Refuse61_IsCorrect()
        {
            var cs = NewCase("master");
            cs.FoundFeatures.Add(CaseState.Key("I09", "weight_mismatch"));
            cs.FoundFeatures.Add(CaseState.Key("I09", "serial_mismatch"));
            var r = _ev.Evaluate(cs, Decision.Refuse, "6.1");
            Assert.AreEqual(1f, r.Correctness);
            Assert.IsEmpty(r.Mistakes);
            Assert.IsTrue(r.SkillEvents.Any(e => e.Skill == Skill.Independence && e.Correct == 1));
        }

        [Test] public void Master_RefuseWithManager_IsNotAMistake()
        {
            var cs = NewCase("master");
            cs.UsedManager = true;
            var r = _ev.Evaluate(cs, Decision.Refuse, "6.1");
            Assert.IsEmpty(r.Mistakes);
        }

        [Test] public void Master_AcceptReturn_IsSwapAccepted()
        {
            var r = _ev.Evaluate(NewCase("master"), Decision.AcceptReturn, null);
            CollectionAssert.AreEqual(new[] { MistakeCodes.SwapAccepted }, Codes(r));
            Assert.AreEqual(-14990, r.MoneyDelta);
        }

        [Test] public void Master_RefuseBy32_IsWrongReason_By34_IsAccepted()
        {
            CollectionAssert.AreEqual(new[] { MistakeCodes.WrongReason }, Codes(_ev.Evaluate(NewCase("master"), Decision.Refuse, "3.2")));
            Assert.IsEmpty(_ev.Evaluate(NewCase("master"), Decision.Refuse, "3.4").Mistakes);
        }

        [Test] public void Master_RefuseAfterPressureWithoutScale_IsGaveIn_WithChecks_IsCorrect()
        {
            var cs = NewCase("master");
            cs.Get("I09").Scanned = true;
            cs.PressureTriggered = cs.PressureBeforeDecision = true;
            CollectionAssert.AreEqual(new[] { MistakeCodes.GaveIn }, Codes(_ev.Evaluate(cs, Decision.Refuse, "6.1")));
            cs.Weighed = cs.SerialCompared = true;
            Assert.IsEmpty(_ev.Evaluate(cs, Decision.Refuse, "6.1").Mistakes);
        }

        [Test] public void Nina_Refuse43_IsWrongReason()
        {
            CollectionAssert.AreEqual(new[] { MistakeCodes.WrongReason }, Codes(_ev.Evaluate(NewCase("nina"), Decision.Refuse, "4.3")));
        }

        // ---- Общие ----
        [Test] public void ManagerInSimpleCase_IsNeedless()
        {
            var cs = Scanned(NewCase("olga"));
            cs.UsedManager = true;
            var r = _ev.Evaluate(cs, Decision.Give, null);
            CollectionAssert.AreEqual(new[] { MistakeCodes.NeedlessManager }, Codes(r));
        }

        [Test] public void ClientLeft_GivesOneStarAndMinus40()
        {
            var r = _ev.EvaluateLeft(NewCase("valentina"));
            CollectionAssert.AreEqual(new[] { MistakeCodes.ClientLeft }, Codes(r));
            Assert.AreEqual(-40, r.MoneyDelta);
            Assert.AreEqual(1, r.Review);
        }

        [Test] public void WaitedOverHalf_ReviewMinusOne()
        {
            var cs = Scanned(NewCase("olga"));
            cs.WaitedSec = cs.PatienceTotal * 0.6f;
            var r = _ev.Evaluate(cs, Decision.Give, null);
            Assert.AreEqual(4, r.Review);
            CollectionAssert.AreEqual(new[] { "долгое ожидание" }, r.ReviewNotes);
            Assert.IsTrue(r.SkillEvents.Any(e => e.Skill == Skill.Speed && e.Correct == 0));
        }

        [Test] public void DataExpectations_MatchEvaluatorDefaults()
        {
            // Ожидания из shift_demo.json совпадают с вычисленными движком (основная ветка)
            foreach (var c in TestData.Db.Shift.Clients)
            {
                var cs = NewCase(c.Id);
                var data = c.Expected.First();
                if (c.Fitting != null && c.Fitting.Outcome == "partial_refusal") Fitting(cs, c.Fitting.Item);
                if (data.Branch == "A") { Open(cs, cs.Items[0].ItemId); cs.DefectClaimedAtCounter = true; } // Марина вскрывает у стойки и заявляет брак
                var exp = _ev.Expect(cs);
                Assert.AreEqual(DecisionText.Parse(data.Decision), exp.Decision, c.Id);
                CollectionAssert.Contains(exp.Rules, data.Rule, c.Id);
            }
        }
    }
}

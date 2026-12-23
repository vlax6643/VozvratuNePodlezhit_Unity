using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Polka.Dialogue;
using Polka.Logging;
using Polka.Model;
using Polka.Sim;

namespace Polka.Tests
{
    public class SimulationTests
    {
        private static YarnScript LoadYarn() =>
            YarnScript.Parse(File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath, "Resources", "Dialogue", "shift_demo.yarn")));

        [Test] public void Yarn_ParsesAllClientNodes()
        {
            var y = LoadYarn();
            foreach (var c in TestData.Db.Shift.Clients)
            {
                Assert.IsTrue(y.Has(c.YarnNode), c.YarnNode);
                if (!string.IsNullOrEmpty(c.CounterNode)) Assert.IsTrue(y.Has(c.CounterNode), c.CounterNode);
                if (c.Fitting != null) Assert.IsTrue(y.Has(c.Fitting.BackNode), c.Fitting.BackNode);
            }
            Assert.IsTrue(y.Has("Galina_Briefing"));
        }

        [Test] public void Yarn_RunnerHandlesOptionsAndCommands()
        {
            var y = LoadYarn();
            var commands = new List<string>();
            var run = new YarnRunner(y, c => commands.Add(c.Name + (c.Args.Length > 0 ? " " + c.Args[0] : "")));
            Assert.IsTrue(run.Start("Kirill"));
            Assert.AreEqual("Кирилл", run.CurrentLine.Speaker);
            run.Advance();
            Assert.IsNotNull(run.CurrentOptions);
            Assert.AreEqual(2, run.CurrentOptions.Options.Count);
            run.Choose(1); // «Конечно, примерочная справа.»
            Assert.AreEqual("Ага.", run.CurrentLine.Text);
            run.Advance();
            Assert.IsFalse(run.IsRunning);
            CollectionAssert.AreEqual(new[] { "emotion neutral", "go_fitting" }, commands);
        }

        [Test] public void Yarn_OptionsNext_MarksOnlyTheQuestionBeforeAnswers()
        {
            var y = LoadYarn();
            var run = new YarnRunner(y, _ => { });
            run.Start("Kirill");
            Assert.IsTrue(run.OptionsNext);
            run.Advance();
            Assert.IsFalse(run.OptionsNext); // уже выбор, а не реплика
            run.Choose(0);
            Assert.IsFalse(run.OptionsNext);

            run.Start("Marina"); // между последней репликой и ответами стоит команда flag
            Assert.IsFalse(run.OptionsNext);
            run.Advance();
            Assert.IsFalse(run.OptionsNext);
            run.Advance();
            Assert.IsTrue(run.OptionsNext);
        }

        [Test] public void Clock_OneRealSecondIsOneMinute_AndActionsShiftClock()
        {
            var sim = new ShiftSimulation(TestData.LoadFresh());
            Assert.AreEqual("10:00", sim.ClockText);
            sim.Tick(30);
            Assert.AreEqual("10:30", sim.ClockText);
            Assert.IsTrue(sim.ScanClientQr());     // +1
            sim.GoToWarehouse();                   // +2
            Assert.AreEqual("10:33", sim.ClockText);
        }

        [Test] public void QueuedClientLeavesWhenPatienceRunsOut()
        {
            var sim = new ShiftSimulation(TestData.LoadFresh());
            sim.Tick(1);            // Ольга пришла в 10:00
            sim.Tick(125);          // 120 с терпения утром
            Assert.AreEqual(1, sim.LeftCount);
            Assert.AreEqual(-40, sim.Economy.Money);
            Assert.AreEqual(MistakeCodes.ClientLeft, sim.Results[0].Mistakes[0].Code);
        }

        [Test] public void MaxTwoOpenCases_ThirdWaits()
        {
            var sim = new ShiftSimulation(TestData.LoadFresh());
            sim.Tick(1);
            Assert.IsTrue(sim.ScanClientQr());   // Ольга
            sim.Tick(50);                        // 10:52, Кирилл пришёл
            Assert.IsTrue(sim.ScanClientQr());   // Кирилл
            sim.Tick(50);                        // 11:43, Марина пришла
            Assert.IsFalse(sim.ScanClientQr());  // третье дело — нельзя
            Assert.AreEqual(1, sim.Queue.Count);
            Assert.AreEqual(2, sim.OpenCases.Count);
        }

        [Test] public void Warehouse_DecoyScanDoesNotMarkItem_OwnBagDoes()
        {
            var sim = new ShiftSimulation(TestData.LoadFresh());
            sim.Tick(1);
            sim.ScanClientQr();
            sim.GoToWarehouse();
            Assert.AreEqual(ScanResult.Decoy, sim.ScanBag("D02"));
            Assert.IsFalse(sim.Active.AllScanned);
            Assert.IsNotNull(sim.DecisionBlocker(Decision.Give));
            Assert.AreEqual(ScanResult.Ok, sim.ScanBag("I01"));
            sim.GoToCounter();
            Assert.IsNull(sim.DecisionBlocker(Decision.Give));
            var r = sim.Decide(Decision.Give, null);
            Assert.IsEmpty(r.Mistakes);
            Assert.AreEqual(40, sim.Economy.Money);
        }

        [Test] public void Fitting_PausesPatience_AndMarksUninspected()
        {
            var sim = new ShiftSimulation(TestData.LoadFresh());
            sim.Tick(100);                         // 11:40 — Ольга ушла бы; нам важна Марина
            sim.Tick(1);
            // Обслуживаем по порядку: Ольга уже ушла (терпение 120 с) — проверим только Марину
            while (sim.Queue.Count > 0 && sim.Queue[0].Client.Id != "marina")
            {
                sim.ScanClientQr();
                sim.Decide(Decision.Refuse, "1.3"); // закрываем как угодно
            }
            Assert.IsTrue(sim.ScanClientQr());
            var marina = sim.Active;
            Assert.AreEqual("marina", marina.Client.Id);
            sim.GoToWarehouse();
            sim.ScanBag("I04");
            sim.GoToCounter();
            sim.StartFitting(marina);              // ушла мерить с невскрытым пакетом
            Assert.IsTrue(marina.Get("I04").OpenedOffCamera);
            float waited = marina.WaitedSec;
            sim.Tick(10);
            Assert.AreEqual(waited, marina.WaitedSec, 1e-4f, "в примерочной терпение на паузе");
            sim.Tick(20);
            Assert.IsFalse(sim.InFitting(marina));
            Assert.IsTrue(marina.ClaimedDefectAfterFitting);
            Assert.AreEqual("B", sim.Evaluator.Expect(marina).Branch);
        }

        [Test] public void OpenedAtCounterFlag_ThenFitting_PartialNeedsRescan()
        {
            var sim = new ShiftSimulation(TestData.LoadFresh());
            sim.Tick(50);                          // 10:50 — Ольга в очереди, Кирилл пришёл
            sim.ScanClientQr();
            sim.Decide(Decision.Refuse, "1.3");    // Ольгу закрываем как угодно
            Assert.IsTrue(sim.ScanClientQr());
            var k = sim.Active;
            Assert.AreEqual("kirill", k.Client.Id);
            sim.GoToWarehouse();
            sim.ScanBag("I02"); sim.ScanBag("I03");
            sim.GoToCounter();
            Assert.IsTrue(sim.CanAskOpenAtCounter(k));
            Assert.IsFalse(sim.CameraRecord(), "при выдаче камера не нужна");
            sim.SetFlag(k, "opened_at_counter");   // ответ «сначала вскроем здесь»
            Assert.IsTrue(k.Get("I02").OpenedAtCounter);
            sim.StartFitting(k);
            Assert.IsFalse(k.Get("I02").OpenedOffCamera);
            sim.Tick(30);
            Assert.IsFalse(sim.InFitting(k));
            Assert.IsNotNull(sim.DecisionBlocker(Decision.PartialRefusal), "нужен повторный скан (2.5)");
            Assert.IsTrue(sim.ScanItemAtCounter("I02"));
            Assert.IsNull(sim.DecisionBlocker(Decision.PartialRefusal));
            Assert.IsEmpty(sim.Decide(Decision.PartialRefusal, null).Mistakes.Where(m => m.Code != MistakeCodes.NeedlessManager));
        }

        [Test] public void Pressure_TriggersBelowHalfPatience()
        {
            var sim = new ShiftSimulation(TestData.LoadFresh());
            string pressureNode = null;
            sim.DialogueRequested += (cs, node) => { if (node.EndsWith("_Pressure")) pressureNode = node; };
            sim.Tick(1);
            sim.ScanClientQr();                    // Ольга, 120 с
            sim.Tick(61);
            Assert.IsTrue(sim.Active.PressureTriggered);
            Assert.AreEqual("Olga_Pressure", pressureNode);
        }

        [Test] public void FullShift_EndsAndWritesCsv()
        {
            var sim = new ShiftSimulation(TestData.LoadFresh());
            bool ended = false;
            sim.ShiftEnded += () => ended = true;
            for (int i = 0; i < 700 && !ended; i++) sim.Tick(1); // никого не обслуживаем — все уходят
            Assert.IsTrue(ended);
            Assert.AreEqual(8, sim.LeftCount);
            var csv = CsvLogger.Build("Тест", sim);
            var lines = csv.Split('\n').Where(l => l.Trim().Length > 0).ToArray();
            Assert.AreEqual(CsvLogger.Header, lines[0].Trim());
            Assert.AreEqual(1 + 8 + 2, lines.Length);
            StringAssert.Contains("olga,pickup,10:00", lines[1]);
            StringAssert.Contains("CLIENT_LEFT", lines[1]);
        }
    }
}

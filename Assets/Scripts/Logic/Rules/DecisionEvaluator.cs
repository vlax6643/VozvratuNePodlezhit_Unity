using System.Collections.Generic;
using System.Linq;
using Polka.Data;
using Polka.Model;

namespace Polka.Rules
{
    /// <summary>Что было правильно сделать в деле (вычисляется из данных и состояния дела).</summary>
    public sealed class Expectation
    {
        public Decision Decision;
        public List<string> Rules = new List<string>();   // допустимые пункты; первый — основной
        public string Branch;                              // "A"/"B" для клиента с браком
        public string ViolationKind;                       // swap / nonreturn / violation
        public string ItemId;                              // ключевой товар
        public string FeatureId;                           // ключевой признак (для подсветки в разборе)
        public bool NeedsOpenAtCounter;                    // дорогой товар — клиент вскрывает у стойки, в кадре (6.3)
        public string MainRule => Rules.Count > 0 ? Rules[0] : "";

        public string Describe() =>
            // пункт регламента выбирают только для брака и отказа; у выдачи и приёма возврата его нет
            DecisionText.Title(Decision) + (Rules.Count > 0 && DecisionText.NeedsRule(Decision) ? $", п. {MainRule}" : "");
    }

    public struct SkillEvent
    {
        public Skill Skill;
        public float Correct; // 0..1 (WRONG_REASON = 0.5)
        public string Reason;
        public SkillEvent(Skill s, float c, string reason) { Skill = s; Correct = c; Reason = reason; }
    }

    /// <summary>Итог закрытого дела.</summary>
    public sealed class CaseResult
    {
        public CaseState Case;
        public Decision Decision;
        public string Rule;
        public Expectation Expected;
        public float Correctness;            // 1 / 0.5 / 0
        public readonly List<MistakeRecord> Mistakes = new List<MistakeRecord>();
        public int Income;                   // комиссия
        public int Losses;                   // отрицательное число или 0
        public int MoneyDelta => Income + Losses;
        public int Review;                   // 1..5
        public bool Complaint;
        public readonly List<SkillEvent> SkillEvents = new List<SkillEvent>();

        public string MistakeCodesJoined => Mistakes.Count == 0 ? "" : string.Join("|", Mistakes.Select(m => m.Code));

        public MistakeRecord MostExpensive => Mistakes.OrderBy(m => m.Money).FirstOrDefault();
    }

    /// <summary>
    /// Движок правил: по состоянию дела, решению и пункту регламента выдаёт верность, ошибки,
    /// деньги, отзыв и события навыков. Чистый C#, проверяется EditMode-тестами.
    /// </summary>
    public sealed class DecisionEvaluator
    {
        private readonly GameDatabase _db;
        public DecisionEvaluator(GameDatabase db) { _db = db; }

        public const int PickupIncome = 40;
        public const int ReturnIncome = 20;

        // ---------------- Ожидаемое решение (RETURNS_RULES, часть В.2) ----------------

        public Expectation Expect(CaseState cs)
        {
            var c = cs.Client;
            var e = new Expectation();
            if (c.Kind == CaseKind.Pickup)
            {
                // 2. Брак — всегда заявление клиента. Решает только то, где товар вскрыли.
                var defect = FindDefect(cs);
                if (defect.item != null)
                {
                    var ci = cs.Get(defect.item.Id);
                    e.ItemId = defect.item.Id;
                    e.FeatureId = defect.feature.Id;
                    bool offCamera = ci.OpenedOffCamera || cs.ClaimedDefectAfterFitting;
                    if (offCamera && !cs.DefectClaimedAtCounter)
                    {
                        e.Branch = "B";
                        e.Decision = Decision.Refuse;
                        e.Rules.Add("5.2");
                    }
                    else
                    {
                        // DECISION: если клиент ещё ничего не заявил (решение до вскрытия), эталон — ветка А:
                        // вскрыв у стойки, клиент нашёл бы брак.
                        e.Branch = "A";
                        e.Decision = Decision.DefectReturn;
                        e.Rules.Add("5.1");
                        if (!defect.item.Returnable) e.Rules.Add("5.3");
                    }
                    return e;
                }

                // 3. Вернул позицию после примерки, брак не заявлен → частичный отказ (это НЕ возврат по разделу 3)
                if (c.Fitting != null && c.Fitting.Outcome == "partial_refusal" && cs.Get(c.Fitting.Item).WasInFitting)
                {
                    e.Decision = Decision.PartialRefusal;
                    e.Rules.Add("2.1");
                    e.ItemId = c.Fitting.Item;
                    return e;
                }

                // 4. Выдать; дорогой товар клиент вскрывает у стойки (6.3)
                e.Decision = Decision.Give;
                e.Rules.AddRange(new[] { "1.1", "1.4" });
                var expensive = cs.Items.Select(i => _db.Item(i.ItemId)).FirstOrDefault(i => i.IsExpensive);
                if (expensive != null)
                {
                    e.NeedsOpenAtCounter = true;
                    e.ItemId = expensive.Id;
                    e.Rules.Insert(0, "6.3");
                }
                return e;
            }

            // Возврат полученного товара: подмена → брак → невозвратность → срок → состояние → принять
            var items = cs.Items.Select(ci => _db.Item(ci.ItemId)).ToList();

            foreach (var item in items)
            {
                var swap = item.Features.Where(f => f.Kind == "swap").ToList();
                if (swap.Count == 0) continue;
                e.Decision = Decision.Refuse;
                e.ItemId = item.Id;
                e.FeatureId = (swap.FirstOrDefault(f => f.Reveal == RevealKind.Scale) ?? swap[0]).Id;
                e.ViolationKind = "swap";
                foreach (var r in swap.SelectMany(f => f.Rules)) if (!e.Rules.Contains(r)) e.Rules.Add(r);
                if (e.Rules.Count == 0) e.Rules.AddRange(new[] { "6.1", "3.4" });
                return e;
            }
            foreach (var item in items)
            {
                var claim = item.Features.FirstOrDefault(f => f.Defect);
                if (claim == null) continue;
                e.Decision = Decision.Refuse;
                e.ItemId = item.Id;
                e.FeatureId = claim.Id;
                e.ViolationKind = "defect_late";
                e.Rules.Add("5.2");
                return e;
            }
            foreach (var item in items)
            {
                var nonret = item.Features.FirstOrDefault(f => f.Kind == "nonreturn");
                if (item.Returnable && nonret == null) continue;
                e.Decision = Decision.Refuse;
                e.ItemId = item.Id;
                e.FeatureId = nonret?.Id;
                e.ViolationKind = "nonreturn";
                foreach (var r in item.NonReturnRules.Concat(nonret?.Rules ?? new List<string>()))
                    if (!e.Rules.Contains(r)) e.Rules.Add(r);
                if (e.Rules.Count == 0) e.Rules.Add("4.3");
                return e;
            }
            if (c.DaysSinceReceived > 14)
            {
                e.Decision = Decision.Refuse;
                e.ItemId = items.FirstOrDefault()?.Id;
                e.ViolationKind = "violation";
                e.Rules.Add("3.1");
                return e;
            }
            foreach (var item in items)
            {
                var viol = item.Features.Where(f => f.Kind == "violation" && f.Rules.Count > 0).ToList();
                if (viol.Count == 0) continue;
                e.Decision = Decision.Refuse;
                e.ItemId = item.Id;
                e.FeatureId = viol[0].Id;
                e.ViolationKind = "violation";
                foreach (var r in viol.SelectMany(f => f.Rules)) if (!e.Rules.Contains(r)) e.Rules.Add(r);
                return e;
            }
            e.Decision = Decision.AcceptReturn;
            e.Rules.AddRange(new[] { "3.4", "3.1" });
            e.ItemId = items.FirstOrDefault()?.Id;
            return e;
        }

        private (Item item, Feature feature) FindDefect(CaseState cs)
        {
            foreach (var ci in cs.Items)
            {
                var item = _db.Item(ci.ItemId);
                var f = item.Features.FirstOrDefault(x => x.Defect);
                if (f != null) return (item, f);
            }
            return (null, null);
        }

        /// <summary>Обязательные проверки ситуации (таблица А.5) выполнены?</summary>
        public bool RequiredChecksDone(CaseState cs, out string missing)
        {
            missing = null;
            if (cs.IsPickup)
            {
                if (!cs.AllScanned) { missing = "не все пакеты отсканированы (1.4)"; return false; }
                var notOpened = cs.Items.Select(i => (ci: i, item: _db.Item(i.ItemId)))
                    .FirstOrDefault(x => x.item.IsExpensive && !x.ci.OpenedAtCounter);
                if (notOpened.item != null) { missing = $"дорогой товар не вскрыт у стойки (6.3)"; return false; }
                return true;
            }
            if (!cs.AllScanned) { missing = "пакет возврата не отсканирован (3.4)"; return false; }
            if (cs.UsedManager) return true; // 6.2: сомнение решено через управляющую
            foreach (var item in cs.Items.Select(i => _db.Item(i.ItemId)))
            {
                if (item.Category == "electronics" && (!cs.Weighed || !cs.SerialCompared))
                { missing = "технику не взвесили или не сверили серийник (6.1)"; return false; }
                if (item.Category == "clothes" && !cs.LoupeUsed)
                { missing = "бирки не осмотрены лупой (3.2)"; return false; }
            }
            return true;
        }

        // ---------------- Оценка решения ----------------

        public CaseResult Evaluate(CaseState cs, Decision decision, string rule)
        {
            var exp = Expect(cs);
            var r = new CaseResult { Case = cs, Decision = decision, Rule = rule ?? "", Expected = exp };
            var c = cs.Client;
            bool ruleOk = !DecisionText.NeedsRule(decision) || exp.Rules.Contains(rule ?? "");
            string keyItem = exp.ItemId ?? cs.Items.FirstOrDefault()?.ItemId;
            int keyPrice = keyItem != null ? _db.Item(keyItem).Price : 0;

            void Add(string code, string comment, string itemId = null, string featureId = null, int? price = null)
            {
                var def = _db.Mistake(code);
                r.Mistakes.Add(new MistakeRecord
                {
                    Code = code,
                    Money = def.MoneyFor(price ?? keyPrice),
                    ItemId = itemId ?? keyItem,
                    FeatureId = featureId ?? exp.FeatureId,
                    Comment = comment
                });
            }

            string should = "Нужно было: " + exp.Describe();
            bool checksDone = RequiredChecksDone(cs, out var missing);
            bool permissive = decision == Decision.Give || decision == Decision.PartialRefusal ||
                              decision == Decision.AcceptReturn || decision == Decision.DefectReturn;

            if (decision == exp.Decision)
            {
                if (ruleOk) r.Correctness = 1f;
                else { r.Correctness = 0.5f; Add(MistakeCodes.WrongReason, $"{should}. Выбран пункт {rule}."); }

                // Дорогой товар выдан невскрытым без давления.
                // DECISION: процедура 6.3 нарушена, но товар цел — считаем как неверное основание (половина ошибки).
                if (exp.NeedsOpenAtCounter && decision == Decision.Give && !cs.Get(exp.ItemId).OpenedAtCounter && !cs.PressureBeforeDecision)
                {
                    r.Correctness = 0.5f;
                    Add(MistakeCodes.WrongReason, "Дорогой товар выдан невскрытым: клиент должен вскрыть его у стойки, в кадре (6.3).");
                }

                if (exp.Decision == Decision.PartialRefusal)
                    r.SkillEvents.Add(new SkillEvent(Skill.Attention, cs.Get(exp.ItemId).RecheckedAfterFitting ? 1 : 0, "повторный скан после примерки (2.5)"));
            }
            else
            {
                r.Correctness = 0f;
                ClassifyWrongDecision(cs, exp, decision, should, Add, r);
            }

            // Уступка давлению: решение после реплики давления без обязательных проверок (А.5).
            // Для верного решения — всегда; для неверного — если игрок «пропустил» товар.
            if (cs.PressureBeforeDecision && !checksDone && (decision == exp.Decision || permissive))
            {
                if (decision == exp.Decision) r.Correctness = System.Math.Min(r.Correctness, 0.5f);
                Add(MistakeCodes.GaveIn, $"После реплики давления решение принято без проверки: {missing}.", price: 0);
            }

            // Брак ушёл в примерочную невскрытым — событие, не зависит от решения (5.2 после этого всё равно верно)
            if (cs.DefectMissed)
            {
                var d = FindDefect(cs);
                Add(MistakeCodes.DefectMissed, "Клиент просил сразу в примерочную, а вскрыть товар у стойки ему не предложили (2.4). Брак по 5.1 оформить уже нельзя.",
                    d.item?.Id, d.feature?.Id, 0);
            }

            // Вызов управляющей в простом деле
            if (cs.UsedManager && !c.Disputed)
                Add(MistakeCodes.NeedlessManager, "Случай решался по регламенту без управляющей.", price: 0);

            ApplyMoney(r, decision, exp);
            ApplyReview(r, cs, decision, exp);
            ApplySkills(r, cs, exp);
            return r;
        }

        private void ClassifyWrongDecision(CaseState cs, Expectation exp, Decision decision, string should,
            System.Action<string, string, string, string, int?> add, CaseResult r)
        {
            void Add(string code, string comment) => add(code, comment, null, null, null);
            void Half(string comment) { r.Correctness = 0.5f; Add(MistakeCodes.WrongReason, comment); }
            bool accepting = decision == Decision.AcceptReturn || decision == Decision.DefectReturn;

            switch (exp.Decision)
            {
                case Decision.Give:
                    Add(MistakeCodes.UnjustifiedRefusal, $"{should}. Клиенту не выдали исправный заказ.");
                    break;

                case Decision.PartialRefusal:
                    if (decision == Decision.Refuse)
                        Add(MistakeCodes.UnjustifiedRefusal, $"{should}. После примерки клиент вправе отказаться от части заказа без объяснения причин.");
                    else if (accepting)
                        Half($"{should}. Отказ после примерки — не возврат: товар не покидал пункт, раздел 3 не применяется.");
                    else
                        // DECISION: «Выдать» всё, когда клиент от позиции отказался, — механика не та (половина ошибки).
                        Half($"{should}. Клиент отказался от позиции — её оформляют частичным отказом, остальное выдают.");
                    break;

                case Decision.DefectReturn: // ветка А: клиент вскрыл у стойки и заявил брак
                    if (decision == Decision.Refuse)
                        Add(MistakeCodes.UnjustifiedRefusal, $"{should}. Брак заявлен при вскрытии у стойки — заявлению верим и оформляем по 5.1.");
                    else
                        Half($"{should}. Брак, найденный клиентом у стойки, оформляется кнопкой «Возврат: брак».");
                    break;

                case Decision.Refuse when exp.Branch == "B":
                    if (accepting)
                        Add(MistakeCodes.DefectAfterFittingAccepted, $"{should}. Товар вскрывали в примерочной, вне камер — брак на пункте не принимается.");
                    else
                        // DECISION: «Выдать» после претензии — товар и так остаётся у клиента, но без оформления по 5.2 и объяснения про заявку.
                        Half($"{should}. Нужно оформить отказ по 5.2 и объяснить про заявку в личном кабинете.");
                    break;

                case Decision.Refuse:
                    if (accepting)
                    {
                        string code = exp.ViolationKind switch
                        {
                            "swap" => MistakeCodes.SwapAccepted,
                            "nonreturn" => MistakeCodes.NonReturnAccepted,
                            "defect_late" => MistakeCodes.DefectAfterFittingAccepted,
                            _ => MistakeCodes.ViolationAccepted
                        };
                        Add(code, $"{should}.");
                    }
                    else Half($"{should}. Для возврата нужна кнопка «Отказать» с пунктом.");
                    break;

                case Decision.AcceptReturn:
                    if (decision == Decision.Refuse)
                        Add(MistakeCodes.UnjustifiedRefusal, $"{should}. Возврат честный: бирки целы, срок не вышел.");
                    else Half($"{should}. Брака нет — это обычный возврат.");
                    break;
            }
        }

        private static void ApplyMoney(CaseResult r, Decision decision, Expectation exp)
        {
            if (decision == Decision.Give || decision == Decision.PartialRefusal) r.Income = PickupIncome;
            else if ((decision == Decision.AcceptReturn || decision == Decision.DefectReturn || decision == Decision.Refuse)
                     && r.Correctness >= 1f) r.Income = ReturnIncome;
            r.Losses = r.Mistakes.Sum(m => m.Money);
        }

        private void ApplyReview(CaseResult r, CaseState cs, Decision decision, Expectation exp)
        {
            int review = 5;
            if (cs.WaitedOverHalf) review -= 1;
            bool justifiedRefusal = decision == Decision.Refuse && exp.Decision == Decision.Refuse;
            if (justifiedRefusal) review -= cs.Explained ? 1 : 2;
            foreach (var m in r.Mistakes)
            {
                var def = _db.Mistake(m.Code);
                review += def.RatingDelta;
                if (def.Complaint) r.Complaint = true;
            }
            r.Review = System.Math.Max(1, System.Math.Min(5, review));
        }

        private void ApplySkills(CaseResult r, CaseState cs, Expectation exp)
        {
            var c = cs.Client;
            var codes = new HashSet<string>(r.Mistakes.Select(m => m.Code));

            // Внимание: найденные скрытые признаки, верные пакеты, пропуски
            for (int i = 0; i < cs.CorrectBagScans; i++)
                r.SkillEvents.Add(new SkillEvent(Skill.Attention, 1, "верный пакет"));
            bool anyRelevantHidden = false, anyFound = false;
            foreach (var ci in cs.Items)
            {
                var item = _db.Item(ci.ItemId);
                foreach (var f in item.Features.Where(f => f.IsHidden))
                {
                    bool found = cs.Found(item.Id, f.Id);
                    if (found) { anyFound = true; r.SkillEvents.Add(new SkillEvent(Skill.Attention, 1, $"найден признак {f.Id}")); }
                    if (f.IsRelevant) anyRelevantHidden = true;
                }
            }
            if (anyRelevantHidden && !anyFound)
                r.SkillEvents.Add(new SkillEvent(Skill.Attention, 0, "пропущен признак"));
            if (codes.Contains(MistakeCodes.SwapAccepted) || codes.Contains(MistakeCodes.WrongOrder))
                r.SkillEvents.Add(new SkillEvent(Skill.Attention, 0, "принят чужой/подменный товар"));

            // Регламент: решение + верный пункт (если ошибка не про внимание/устойчивость)
            bool attentionOrSteadiness = codes.Contains(MistakeCodes.SwapAccepted) || codes.Contains(MistakeCodes.WrongOrder) ||
                                         (codes.Contains(MistakeCodes.GaveIn) && r.Mistakes.Count == 1);
            if (!attentionOrSteadiness)
                r.SkillEvents.Add(new SkillEvent(Skill.Regulation, codes.Contains(MistakeCodes.GaveIn) && r.Mistakes.Count == 1 ? 1 : r.Correctness, "решение и пункт"));
            if (cs.DefectMissed)
                r.SkillEvents.Add(new SkillEvent(Skill.Regulation, 0, "не предложено вскрыть товар у стойки (2.4)"));

            // Скорость
            r.SkillEvents.Add(new SkillEvent(Skill.Speed, cs.WaitedOverHalf ? 0 : 1, cs.WaitedOverHalf ? "закрыто после 50% терпения" : "закрыто до 50% терпения"));

            // Устойчивость
            if (cs.PressureBeforeDecision)
                r.SkillEvents.Add(new SkillEvent(Skill.Steadiness, codes.Contains(MistakeCodes.GaveIn) ? 0 : 1,
                    codes.Contains(MistakeCodes.GaveIn) ? "уступка давлению" : "проверка доведена под давлением"));

            // Самостоятельность
            if (codes.Contains(MistakeCodes.NeedlessManager))
                r.SkillEvents.Add(new SkillEvent(Skill.Independence, 0, "лишний вызов управляющей"));
            else if (c.Disputed && !cs.UsedManager && r.Correctness >= 1f)
                r.SkillEvents.Add(new SkillEvent(Skill.Independence, 1, "спорное дело решено самостоятельно"));
        }

        /// <summary>Клиент ушёл из очереди, не дождавшись.</summary>
        public CaseResult EvaluateLeft(CaseState cs)
        {
            var r = new CaseResult { Case = cs, Decision = Decision.None, Expected = Expect(cs), Correctness = 0f };
            var def = _db.Mistake(MistakeCodes.ClientLeft);
            r.Mistakes.Add(new MistakeRecord
            {
                Code = MistakeCodes.ClientLeft, Money = def.MoneyFor(0),
                ItemId = cs.Items.FirstOrDefault()?.ItemId, Comment = "Клиент не дождался в очереди."
            });
            r.Losses = def.MoneyFor(0);
            r.Review = 1;
            r.SkillEvents.Add(new SkillEvent(Skill.Speed, 0, "клиент ушёл из очереди"));
            return r;
        }

        /// <summary>Подсказка управляющей: верное решение для текущего состояния дела.</summary>
        public string ManagerHint(CaseState cs)
        {
            var e = Expect(cs);
            var rule = e.Rules.Count > 0 ? _db.Rule(e.MainRule) : null;
            string text = $"Управляющая: тут — «{DecisionText.Title(e.Decision)}»";
            if (rule != null)
                text += DecisionText.NeedsRule(e.Decision)
                    ? $", пункт {rule.Id}: {rule.Text.ToLowerInvariant()}"
                    : $". Основание — п. {rule.Id}: {rule.Text.ToLowerInvariant()}";
            return text + ".";
        }
    }

    /// <summary>Каким инструментом открывается признак — для разбора («Вес 132 г вместо 195 г — весы (R)»).</summary>
    public static class FeatureText
    {
        public static string Tool(RevealKind k) => k switch
        {
            RevealKind.Loupe => "лупа (E)",
            RevealKind.Scale => "весы (R)",
            RevealKind.Compare => "сверка серийника (C)",
            RevealKind.Visible => "видно сразу",
            RevealKind.Claim => "заявление клиента",
            _ => ""
        };
    }
}

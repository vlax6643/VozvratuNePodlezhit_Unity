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
        public bool NeedsCameraCheck;                      // дорогой товар — вскрытие под камерой (6.3)
        public string MainRule => Rules.Count > 0 ? Rules[0] : "";

        public string Describe() =>
            DecisionText.Title(Decision) + (Rules.Count > 0 ? $", п. {MainRule}" : "");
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

        // ---------------- Ожидаемое решение ----------------

        public Expectation Expect(CaseState cs)
        {
            var c = cs.Client;
            var e = new Expectation();
            if (c.Kind == CaseKind.Pickup)
            {
                var defect = FindDefect(cs);
                if (defect.item != null)
                {
                    var ci = cs.Get(defect.item.Id);
                    e.ItemId = defect.item.Id;
                    e.FeatureId = defect.feature.Id;
                    if (ci.FittedUninspected)
                    {
                        e.Branch = "B";
                        e.Decision = Decision.Refuse;
                        e.Rules.Add("5.2");
                    }
                    else
                    {
                        e.Branch = "A";
                        e.Decision = Decision.DefectReturn;
                        e.Rules.Add("5.1");
                    }
                    return e;
                }

                if (c.Fitting != null && c.Fitting.Outcome == "partial_refusal" && cs.Get(c.Fitting.Item).WasInFitting)
                {
                    e.Decision = Decision.PartialRefusal;
                    e.Rules.Add("2.1");
                    e.ItemId = c.Fitting.Item;
                    return e;
                }

                e.Decision = Decision.Give;
                e.Rules.AddRange(new[] { "1.1", "1.4" });
                var expensive = cs.Items.Select(i => _db.Item(i.ItemId)).FirstOrDefault(i => i.IsExpensive);
                if (expensive != null)
                {
                    e.NeedsCameraCheck = true;
                    e.ItemId = expensive.Id;
                    e.Rules.Insert(0, "6.3");
                }
                return e;
            }

            // Возврат
            foreach (var ci in cs.Items)
            {
                var item = _db.Item(ci.ItemId);
                var violating = item.Features.FirstOrDefault(f => f.Rules.Count > 0);
                if (violating != null)
                {
                    e.Decision = Decision.Refuse;
                    e.ItemId = item.Id;
                    e.FeatureId = violating.Id;
                    e.ViolationKind = violating.Kind ?? "violation";
                    foreach (var f in item.Features.Where(f => f.Rules.Count > 0))
                    foreach (var r in f.Rules)
                        if (!e.Rules.Contains(r)) e.Rules.Add(r);
                    return e;
                }
                if (!item.Returnable && item.NonReturnRules.Count > 0)
                {
                    e.Decision = Decision.Refuse;
                    e.ItemId = item.Id;
                    e.ViolationKind = "nonreturn";
                    e.Rules.AddRange(item.NonReturnRules);
                    return e;
                }
            }
            e.Decision = Decision.AcceptReturn;
            e.Rules.AddRange(new[] { "3.4", "3.1" });
            e.ItemId = cs.Items.FirstOrDefault()?.ItemId;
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

            if (decision == exp.Decision)
            {
                if (ruleOk) r.Correctness = 1f;
                else { r.Correctness = 0.5f; Add(MistakeCodes.WrongReason, $"{should}. Выбран пункт {rule}."); }

                // Дорогой товар: выдача без вскрытия под камерой
                if (exp.NeedsCameraCheck && decision == Decision.Give && !cs.Get(exp.ItemId).InspectedAt.HasValue)
                {
                    if (cs.PressureBeforeDecision)
                    {
                        r.Correctness = 0.5f;
                        Add(MistakeCodes.GaveIn, "После давления клиента выдано без вскрытия под камерой (6.3).");
                    }
                    else
                    {
                        // DECISION: без давления, но и без камеры — нарушена процедура 6.3, считаем как неверное основание.
                        r.Correctness = 0.5f;
                        Add(MistakeCodes.WrongReason, "Дорогой товар выдан без вскрытия под камерой (6.3).");
                    }
                }

                // Частичный отказ без повторного осмотра — решение верное, но проверка не доведена
                if (exp.Decision == Decision.PartialRefusal && !cs.Get(exp.ItemId).RecheckedAfterFitting)
                    r.SkillEvents.Add(new SkillEvent(Skill.Attention, 0, "нет повторного осмотра после примерки"));
                else if (exp.Decision == Decision.PartialRefusal)
                    r.SkillEvents.Add(new SkillEvent(Skill.Attention, 1, "повторный осмотр после примерки"));
            }
            else
            {
                r.Correctness = 0f;
                ClassifyWrongDecision(cs, exp, decision, should, Add, r);
            }

            // Уступка давлению при приёме подмены/нарушения
            if (cs.PressureBeforeDecision && exp.Decision == Decision.Refuse && exp.Branch == null &&
                (decision == Decision.AcceptReturn || decision == Decision.DefectReturn) &&
                r.Mistakes.All(m => m.Code != MistakeCodes.GaveIn))
                Add(MistakeCodes.GaveIn, "После реплики давления возврат принят без нужной проверки.", price: 0);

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
            bool accepting = decision == Decision.AcceptReturn || decision == Decision.DefectReturn;

            switch (exp.Decision)
            {
                case Decision.Give:
                    // Честному клиенту отказали в выдаче
                    Add(MistakeCodes.UnjustifiedRefusal, $"{should}. Клиенту не выдали исправный заказ.");
                    break;

                case Decision.PartialRefusal:
                    if (decision == Decision.AcceptReturn || decision == Decision.DefectReturn)
                    { r.Correctness = 0.5f; Add(MistakeCodes.WrongReason, $"{should}. Оформлено как возврат — механика не та."); }
                    else
                        Add(MistakeCodes.UnjustifiedRefusal, $"{should}. Клиент вправе отказаться от части заказа после примерки.");
                    break;

                case Decision.DefectReturn: // ветка А: брак найден/находим в кадре
                    if (decision == Decision.Give)
                        Add(MistakeCodes.DefectMissed, $"{should}. Брак ушёл клиенту.");
                    else
                    { r.Correctness = 0.5f; Add(MistakeCodes.WrongReason, $"{should}. Брак при осмотре в кадре оформляется возвратом с пометкой «брак»."); }
                    break;

                case Decision.Refuse when exp.Branch == "B":
                    if (accepting || decision == Decision.PartialRefusal)
                        Add(MistakeCodes.DefectAfterFittingAccepted, $"{should}. Брак после примерки пункт не принимает.");
                    else
                    {
                        // DECISION: «Выдать» после претензии — по сути товар остаётся у клиента (как и по 5.2),
                        // но без оформления и объяснения: половина ошибки.
                        r.Correctness = 0.5f;
                        Add(MistakeCodes.WrongReason, $"{should}. Нужно было оформить отказ по 5.2 и объяснить про заявку.");
                    }
                    break;

                case Decision.Refuse:
                    if (accepting)
                    {
                        string code = exp.ViolationKind switch
                        {
                            "swap" => MistakeCodes.SwapAccepted,
                            "nonreturn" => MistakeCodes.NonReturnAccepted,
                            _ => MistakeCodes.ViolationAccepted
                        };
                        Add(code, $"{should}.");
                    }
                    else
                    { r.Correctness = 0.5f; Add(MistakeCodes.WrongReason, $"{should}. Для возврата нужна кнопка «Отказать» с пунктом."); }
                    break;

                case Decision.AcceptReturn:
                    if (decision == Decision.Refuse)
                        Add(MistakeCodes.UnjustifiedRefusal, $"{should}. Возврат честный: бирки целы, срок не вышел.");
                    else
                    { r.Correctness = 0.5f; Add(MistakeCodes.WrongReason, $"{should}. Брака нет — это обычный возврат."); }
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
            if (exp.Branch == "B")
                r.SkillEvents.Add(new SkillEvent(Skill.Attention, 0, "товар ушёл в примерочную без осмотра в кадре"));
            else if (anyRelevantHidden && !anyFound)
                r.SkillEvents.Add(new SkillEvent(Skill.Attention, 0, "пропущен признак"));
            if (codes.Contains(MistakeCodes.SwapAccepted) || codes.Contains(MistakeCodes.WrongOrder))
                r.SkillEvents.Add(new SkillEvent(Skill.Attention, 0, "принят чужой/подменный товар"));

            // Регламент: решение + верный пункт (если ошибка не про внимание/устойчивость)
            bool attentionOrSteadiness = codes.Contains(MistakeCodes.SwapAccepted) || codes.Contains(MistakeCodes.WrongOrder) ||
                                         (codes.Contains(MistakeCodes.GaveIn) && r.Mistakes.Count == 1);
            if (!attentionOrSteadiness)
                r.SkillEvents.Add(new SkillEvent(Skill.Regulation, r.Correctness, "решение и пункт"));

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
            string text = $"Галина Петровна: Тут — «{DecisionText.Title(e.Decision)}»";
            if (rule != null) text += $", пункт {rule.Id}: {rule.Text.ToLowerInvariant()}";
            return text + ".";
        }
    }
}

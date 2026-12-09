using System;
using System.Collections.Generic;
using System.Linq;
using Polka.Data;
using Polka.Model;
using Polka.Rules;

namespace Polka.Sim
{
    public enum PlayerLocation { Counter, Warehouse }

    /// <summary>Стоимость действий в игровых минутах (таблица 4.1).</summary>
    public static class ActionCost
    {
        public const float ScanClient = 1, GoWarehouse = 2, ScanBag = 1, Card = 0, Scale = 1, Loupe = 1,
            Camera = 1, Rulebook = 0, Compare = 1, Reply = 1, Decision = 1, Manager = 4, Tab = 0;
    }

    public enum ScanResult { Ok, Decoy, AlreadyScanned, NoCase }

    /// <summary>
    /// Вся логика смены без UnityEngine: часы, расписание, очередь, терпение, примерочная,
    /// дела, инструменты, решения. UI подписывается на события и вызывает методы.
    /// </summary>
    public sealed class ShiftSimulation
    {
        public readonly GameDatabase Db;
        public readonly DecisionEvaluator Evaluator;
        public readonly EconomyService Economy = new EconomyService();
        public readonly RatingService Rating;
        public readonly SkillScorer Skills = new SkillScorer();

        public float Clock { get; private set; }          // игровые минуты от полуночи
        public PlayerLocation Location { get; private set; } = PlayerLocation.Counter;
        public int ManagerCallsLeft { get; private set; }
        public bool Ended { get; private set; }

        public readonly List<CaseState> Queue = new List<CaseState>();     // пришли, дело не открыто
        public readonly List<CaseState> OpenCases = new List<CaseState>(); // вкладки
        public readonly List<CaseResult> Results = new List<CaseResult>();
        public CaseState Active { get; private set; }

        private readonly List<ClientData> _pending;
        private readonly Dictionary<CaseState, float> _fittingLeft = new Dictionary<CaseState, float>();
        private readonly HashSet<CaseState> _counterNodePlayed = new HashSet<CaseState>();
        private bool _loupeOn;

        // ---- События для UI ----
        public event Action<CaseState> ClientArrived;
        public event Action<CaseState> ClientLeft;
        public event Action<CaseState> CaseOpened;
        public event Action<CaseResult> CaseClosed;
        public event Action<CaseState> PressureStarted;
        public event Action<CaseState, string> FittingStarted;
        public event Action<CaseState, string> FittingEnded;
        /// <summary>Запросить у UI запуск узла Yarn для клиента.</summary>
        public event Action<CaseState, string> DialogueRequested;
        public event Action<int, string> MoneyPopup;  // дельта, подпись
        public event Action<string> Notice;           // короткое сообщение в полосе статуса
        public event Action ShiftEnded;
        public event Action StateChanged;

        public ShiftSimulation(GameDatabase db)
        {
            Db = db;
            Evaluator = new DecisionEvaluator(db);
            Rating = new RatingService(db.Shift.RatingHistory);
            ManagerCallsLeft = db.Shift.ManagerCalls;
            Clock = db.Shift.StartMinute;
            _pending = db.Shift.Clients.OrderBy(c => c.ArriveMinute).ToList();
        }

        public ShiftData Shift => Db.Shift;
        public int TotalClients => Shift.Clients.Count;
        public int Served => Results.Count(r => r.Decision != Decision.None);
        public int LeftCount => Results.Count(r => r.Decision == Decision.None);
        public bool GoalsMet => Rating.Rating >= Shift.Goals.Rating - 1e-4f && Economy.Money >= Shift.Goals.Money;
        public bool LoupeOn => _loupeOn;
        public bool InFitting(CaseState cs) => _fittingLeft.ContainsKey(cs);
        public float FittingRemaining(CaseState cs) => _fittingLeft.TryGetValue(cs, out var t) ? t : 0f;
        public string ClockText => TimeUtil.Format(Clock);

        // ================= Время =================

        /// <summary>Шаг реального времени (секунды). 1 реальная секунда = 1 игровая минута.</summary>
        public void Tick(float dtReal)
        {
            if (Ended || dtReal <= 0) return;
            Advance(dtReal);
        }

        /// <summary>
        /// DECISION: стоимость действия сдвигает часы И расходует терпение клиентов
        /// (время проверки — это время ожидания клиента), иначе инструменты были бы «бесплатными».
        /// </summary>
        private void Spend(float minutes)
        {
            if (minutes > 0) Advance(minutes);
        }

        private void Advance(float minutes)
        {
            var alreadyQueued = Queue.ToList();
            Clock += minutes;
            foreach (var cs in alreadyQueued) cs.WaitedSec += minutes;
            SpawnArrivals(); // новые получают WaitedSec = Clock − приход

            foreach (var cs in Queue.ToList())
                if (cs.WaitedSec >= cs.PatienceTotal) Leave(cs);

            foreach (var cs in OpenCases.ToList())
            {
                if (_fittingLeft.ContainsKey(cs))
                {
                    _fittingLeft[cs] -= minutes;
                    if (_fittingLeft[cs] <= 0) EndFitting(cs);
                    continue; // в примерочной терпение на паузе
                }
                cs.WaitedSec = Math.Min(cs.PatienceTotal, cs.WaitedSec + minutes);
                if (!cs.PressureTriggered && cs.PatienceFraction < 0.5f)
                {
                    cs.PressureTriggered = true;
                    PressureStarted?.Invoke(cs);
                    RequestNode(cs, cs.Client.YarnNodeBase() + "_Pressure");
                }
            }
            CheckEnd();
            StateChanged?.Invoke();
        }

        private void SpawnArrivals()
        {
            while (_pending.Count > 0 && _pending[0].ArriveMinute <= Clock)
            {
                var c = _pending[0];
                _pending.RemoveAt(0);
                var cs = CaseState.Create(c, Shift.PatienceAt(c.ArriveMinute, c.Type));
                cs.WaitedSec = Math.Max(0, Clock - c.ArriveMinute); // если пришёл «внутри» долгого действия
                Queue.Add(cs);
                ClientArrived?.Invoke(cs);
            }
        }

        private void Leave(CaseState cs)
        {
            Queue.Remove(cs);
            cs.Left = true;
            cs.ClosedMinute = Clock;
            var r = Evaluator.EvaluateLeft(cs);
            Commit(r);
            ClientLeft?.Invoke(cs);
            Notice?.Invoke($"{cs.Client.Name} ушла из очереди, не дождавшись".FixGender(cs.Client));
        }

        private void CheckEnd()
        {
            if (Ended) return;
            bool everyoneDone = _pending.Count == 0 && Queue.Count == 0 && OpenCases.Count == 0;
            if (everyoneDone && (Results.Count == TotalClients || Clock >= Shift.EndMinute))
            {
                Ended = true;
                ShiftEnded?.Invoke();
            }
        }

        // ================= Дела =================

        /// <summary>Q у стойки: скан QR первого клиента в очереди.</summary>
        public bool ScanClientQr()
        {
            if (Ended || Location != PlayerLocation.Counter) return false;
            if (Queue.Count == 0) { Notice?.Invoke("Очередь пуста"); return false; }
            if (OpenCases.Count >= Shift.MaxOpenCases)
            {
                Notice?.Invoke($"Открыто {OpenCases.Count} дела — больше нельзя. Закройте одно.");
                return false;
            }
            var cs = Queue[0];
            Queue.RemoveAt(0);
            cs.OpenedMinute = Clock;
            OpenCases.Add(cs);
            Active = cs;
            CaseOpened?.Invoke(cs);
            RequestNode(cs, cs.Client.YarnNode);
            if (cs.Client.Kind == CaseKind.Return) TryCounterNode(cs);
            Spend(ActionCost.ScanClient);
            return true;
        }

        public void SelectCase(CaseState cs)
        {
            if (cs != null && OpenCases.Contains(cs)) { Active = cs; StateChanged?.Invoke(); }
        }

        public void NextTab()
        {
            if (OpenCases.Count == 0) return;
            int i = Active == null ? -1 : OpenCases.IndexOf(Active);
            Active = OpenCases[(i + 1) % OpenCases.Count];
            StateChanged?.Invoke();
        }

        // ================= Склад =================

        public void GoToWarehouse()
        {
            if (Ended || Location == PlayerLocation.Warehouse) return;
            Location = PlayerLocation.Warehouse;
            Spend(ActionCost.GoWarehouse);
        }

        public void GoToCounter()
        {
            if (Location == PlayerLocation.Counter) return;
            Location = PlayerLocation.Counter;
            foreach (var cs in OpenCases.ToList()) TryCounterNode(cs);
            StateChanged?.Invoke();
        }

        /// <summary>Пакеты в ячейке активного дела: свои + чужие (порядок перемешан детерминированно).</summary>
        public List<string> CellBags(CaseState cs)
        {
            if (cs == null || cs.Client.Kind != CaseKind.Pickup) return new List<string>();
            var bags = cs.Items.Where(i => !i.Scanned).Select(i => i.ItemId).Concat(cs.Client.Decoys).ToList();
            int seed = cs.Client.Id.GetHashCode() & 0x7fffffff;
            var rnd = new Random(seed);
            return bags.OrderBy(_ => rnd.Next()).ToList();
        }

        /// <summary>Скан пакета на складе (Q на складе).</summary>
        public ScanResult ScanBag(string itemId)
        {
            var cs = Active;
            if (cs == null || Location != PlayerLocation.Warehouse) return ScanResult.NoCase;
            Spend(ActionCost.ScanBag);
            var ci = cs.Items.FirstOrDefault(i => i.ItemId == itemId);
            if (ci == null) { cs.WrongBagScans++; Notice?.Invoke("Ошибка: не тот пакет"); StateChanged?.Invoke(); return ScanResult.Decoy; }
            if (ci.Scanned) return ScanResult.AlreadyScanned;
            ci.Scanned = true;
            ci.Status = ItemStatus.AtCounter;
            cs.CorrectBagScans++;
            Notice?.Invoke("Бип! Товар найден");
            StateChanged?.Invoke();
            return ScanResult.Ok;
        }

        private void TryCounterNode(CaseState cs)
        {
            if (Location != PlayerLocation.Counter || _counterNodePlayed.Contains(cs) || !cs.AllScanned) return;
            if (cs.Client.Kind == CaseKind.Pickup && string.IsNullOrEmpty(cs.Client.CounterNode)) return;
            _counterNodePlayed.Add(cs);
            if (!string.IsNullOrEmpty(cs.Client.CounterNode)) RequestNode(cs, cs.Client.CounterNode);
        }

        // ================= Инструменты у стойки =================

        private bool CanUseCounterTool(out CaseState cs)
        {
            cs = Active;
            if (Ended || cs == null || Location != PlayerLocation.Counter) return false;
            if (InFitting(cs)) { Notice?.Invoke($"{cs.Client.Name} в примерочной"); return false; }
            return true;
        }

        /// <summary>
        /// Реплика «Вскройте, пожалуйста, здесь, у стойки» (выдача, 2.3/2.4/6.3): клиент вскрывает товары,
        /// которые у него на стойке, — в кадре камеры. Сотрудник сам ничего не вскрывает и не проверяет.
        /// </summary>
        public bool AskOpenAtCounter()
        {
            if (!CanUseCounterTool(out var cs)) return false;
            if (!cs.IsPickup) { Notice?.Invoke("Это возврат: товар уже у клиента, проверяете вы"); return false; }
            var toOpen = cs.Items.Where(i => i.Scanned && i.Status != ItemStatus.InFitting && !i.OpenedAtCounter && !i.OpenedOffCamera).ToList();
            if (toOpen.Count == 0)
            {
                Notice?.Invoke(cs.Items.Any(i => !i.Scanned) ? "Сначала принесите пакеты со склада" : "Клиент уже вскрыл товар");
                return false;
            }
            foreach (var ci in toOpen) ci.OpenedAt = Clock;
            cs.Flags.Add("opened_at_counter");
            Spend(ActionCost.Reply);
            Notice?.Invoke($"Клиент вскрыл товар у стойки, в кадре · {ClockText}");
            RequestNode(cs, cs.Client.YarnNodeBase() + "_Open");
            return true;
        }

        public bool CanAskOpenAtCounter(CaseState cs) =>
            cs != null && cs.IsPickup && !InFitting(cs) &&
            cs.Items.Any(i => i.Scanned && i.Status != ItemStatus.InFitting && !i.OpenedAtCounter && !i.OpenedOffCamera);

        /// <summary>
        /// T: камера при приёме возврата — фиксирует состояние принесённого товара.
        /// При выдаче не нужна: камеры видят весь пункт, кроме примерочной.
        /// </summary>
        public bool CameraRecord()
        {
            if (!CanUseCounterTool(out var cs)) return false;
            if (cs.IsPickup)
            {
                Notice?.Invoke("При выдаче камера не нужна: камеры и так видят весь пункт, кроме примерочной");
                return false;
            }
            if (cs.CameraRecorded) { Notice?.Invoke("Состояние товара уже зафиксировано"); return false; }
            cs.CameraRecorded = true;
            Spend(ActionCost.Camera);
            Notice?.Invoke($"Камера: состояние принесённого товара зафиксировано · {ClockText}");
            return true;
        }

        public void ToggleLoupe()
        {
            if (!CanUseCounterTool(out _)) { _loupeOn = false; return; }
            _loupeOn = !_loupeOn;
            if (_loupeOn) { Active.LoupeUsed = true; Spend(ActionCost.Loupe); }
            else StateChanged?.Invoke();
        }

        /// <summary>Клиент показал на брак (у стойки или после примерки): место видно, но проверить его сотрудник должен сам, лупой.</summary>
        public bool IsClaimed(CaseState cs, Feature f) =>
            cs != null && f != null && f.Defect && f.Reveal == RevealKind.Claim && (cs.DefectClaimedAtCounter || cs.ClaimedDefectAfterFitting);

        /// <summary>Клик по зоне признака: лупа для loupe и заявленного брака, без инструмента для visible.</summary>
        public bool RevealFeature(string itemId, string featureId)
        {
            if (!CanUseCounterTool(out var cs)) return false;
            var item = Db.Item(itemId);
            var f = item.FindFeature(featureId);
            if (f == null || cs.Found(itemId, featureId)) return false;
            bool claimed = IsClaimed(cs, f);
            if ((f.Reveal == RevealKind.Loupe || claimed) && !_loupeOn) return false;
            if (f.Reveal != RevealKind.Loupe && f.Reveal != RevealKind.Visible && !claimed) return false;
            cs.FoundFeatures.Add(CaseState.Key(itemId, featureId));
            Notice?.Invoke("Найдено: " + (f.Label ?? f.Id));
            StateChanged?.Invoke();
            return true;
        }

        /// <summary>R: взвешивание. Возвращает фактический вес; при расхождении > 10% фиксирует признак.</summary>
        public int Weigh(string itemId)
        {
            if (!CanUseCounterTool(out var cs)) return -1;
            var item = Db.Item(itemId);
            cs.Weighed = true;
            Spend(ActionCost.Scale);
            foreach (var f in item.Features.Where(f => f.Reveal == RevealKind.Scale))
                if (item.WeightMismatch) cs.FoundFeatures.Add(CaseState.Key(itemId, f.Id));
            Notice?.Invoke(item.WeightMismatch
                ? $"Вес {item.ActualWeight} г — в карточке {item.CardWeight} г (✗ расхождение {item.WeightDeviation:P0})"
                : $"Вес {item.ActualWeight} г — совпадает с карточкой ✓");
            StateChanged?.Invoke();
            return item.ActualWeight;
        }

        /// <summary>C: сверка поля карточки с признаком на товаре. field: "serial" или "weight".</summary>
        public bool? Compare(string itemId, string field)
        {
            if (!CanUseCounterTool(out var cs)) return null;
            var item = Db.Item(itemId);
            Spend(ActionCost.Compare);
            bool match;
            if (field == "serial")
            {
                if (string.IsNullOrEmpty(item.CardSerial)) { Notice?.Invoke("У товара нет серийного номера"); return null; }
                cs.SerialCompared = true;
                match = !item.SerialMismatch;
                if (!match)
                    foreach (var f in item.Features.Where(f => f.Reveal == RevealKind.Compare))
                        cs.FoundFeatures.Add(CaseState.Key(itemId, f.Id));
                Notice?.Invoke(match ? $"Серийник {item.ActualSerial} — совпало ✓"
                                     : $"Серийник на товаре {item.ActualSerial} ≠ {item.CardSerial} в карточке ✗");
            }
            else
            {
                match = true;
                Notice?.Invoke("Сверка: внешний вид совпадает с фото карточки ✓");
            }
            StateChanged?.Invoke();
            return match;
        }

        /// <summary>Q у стойки по товару: скан пакета возврата / повторный скан после примерки.</summary>
        public bool ScanItemAtCounter(string itemId)
        {
            if (!CanUseCounterTool(out var cs)) return false;
            var ci = cs.Items.FirstOrDefault(i => i.ItemId == itemId);
            if (ci == null || ci.Status == ItemStatus.InWarehouse) return false;
            ci.Scanned = true;
            if (ci.WasInFitting) ci.RecheckedAfterFitting = true;
            Spend(ActionCost.ScanBag);
            Notice?.Invoke("Бип! Пакет отсканирован — карточка товара на экране");
            return true;
        }

        /// <summary>Выбор реплики (вопрос/объяснение) — 1 минута.</summary>
        public void SpendReply() => Spend(ActionCost.Reply);

        public void MarkExplained(CaseState cs)
        {
            if (cs == null) return;
            cs.Explained = true;
            Spend(ActionCost.Reply);
        }

        public string CallManager()
        {
            if (!CanUseCounterTool(out var cs) || ManagerCallsLeft <= 0) return null;
            ManagerCallsLeft--;
            cs.UsedManager = true;
            Spend(ActionCost.Manager);
            return Evaluator.ManagerHint(cs);
        }

        // ================= Примерочная (команды Yarn) =================

        public void StartFitting(CaseState cs)
        {
            var f = cs?.Client.Fitting;
            if (f == null || InFitting(cs)) return;
            var ci = cs.Get(f.Item);
            ci.WasInFitting = true;
            ci.Status = ItemStatus.InFitting;
            if (!ci.OpenedAtCounter)
            {
                ci.OpenedOffCamera = true; // вскроет в примерочной, вне камер
                if (Db.Item(f.Item).Features.Any(x => x.Defect)) cs.DefectMissed = true; // 2.4 не предложено
            }
            _fittingLeft[cs] = f.DurationSec;
            FittingStarted?.Invoke(cs, f.Item);
            StateChanged?.Invoke();
        }

        private void EndFitting(CaseState cs)
        {
            _fittingLeft.Remove(cs);
            var f = cs.Client.Fitting;
            var ci = cs.Get(f.Item);
            ci.Status = ItemStatus.ReturnedFromFitting;
            if (f.Outcome == "defect_claim" && ci.OpenedOffCamera)
            {
                cs.ClaimedDefectAfterFitting = true;
                var defect = Db.Item(f.Item).Features.FirstOrDefault(x => x.Defect);
                // брак заявлен клиентом; найденным он станет, когда сотрудник сам осмотрит место лупой
            }
            FittingEnded?.Invoke(cs, f.Item);
            RequestNode(cs, f.BackNode);
        }

        public void SetFlag(CaseState cs, string flag)
        {
            if (cs == null) return;
            cs.Flags.Add(flag);
            if (flag == "opened_at_counter")
                foreach (var ci in cs.Items.Where(i => i.Scanned && i.Status != ItemStatus.InFitting && !i.OpenedOffCamera))
                    ci.OpenedAt ??= Clock;
            if (flag == "defect_claimed_at_counter")
            {
                cs.DefectClaimedAtCounter = true;
            }
            StateChanged?.Invoke();
        }

        // ================= Решение =================

        /// <summary>Может ли кнопка решения быть нажата сейчас (и почему нет).</summary>
        public string DecisionBlocker(Decision d)
        {
            var cs = Active;
            if (cs == null) return "Нет открытого дела";
            if (Location != PlayerLocation.Counter) return "Вернитесь к стойке";
            if (InFitting(cs)) return "Клиент в примерочной";
            bool pickup = cs.Client.Kind == CaseKind.Pickup;
            switch (d)
            {
                case Decision.Give:
                case Decision.PartialRefusal:
                    if (!pickup) return "Это возврат, а не выдача";
                    if (!cs.AllScanned) return "Не все позиции отсканированы на складе (1.4)";
                    if (d == Decision.PartialRefusal && !cs.AnyFittingHappened) return "Частичный отказ — только после примерки";
                    if (d == Decision.PartialRefusal && cs.Items.Any(i => i.WasInFitting && !i.RecheckedAfterFitting))
                        return "Сначала отсканируйте пакет вернувшейся позиции и осмотрите у стойки (Q, 2.5)";
                    break;
                case Decision.AcceptReturn:
                    if (pickup) return "Это выдача, а не возврат";
                    if (!cs.AllScanned) return "Сначала отсканируйте пакет возврата (3.4)";
                    break;
                case Decision.DefectReturn:
                    if (pickup && !cs.AllScanned) return "Товар ещё на складе";
                    break;
            }
            return null;
        }

        public CaseResult Decide(Decision d, string rule)
        {
            var cs = Active;
            if (cs == null || DecisionBlocker(d) != null) return null;
            if (DecisionText.NeedsRule(d) && string.IsNullOrEmpty(rule)) return null;
            Spend(ActionCost.Decision);
            cs.PressureBeforeDecision = cs.PressureTriggered;
            cs.ClosedMinute = Clock;
            var r = Evaluator.Evaluate(cs, d, rule);
            OpenCases.Remove(cs);
            _fittingLeft.Remove(cs);
            Active = OpenCases.FirstOrDefault();
            _loupeOn = false;
            Commit(r);

            string baseNode = cs.Client.YarnNodeBase();
            bool permissive = d == Decision.Give || d == Decision.PartialRefusal || d == Decision.AcceptReturn || d == Decision.DefectReturn;
            RequestNode(cs, baseNode + (permissive ? "_AfterAccept" : "_AfterRefuse"));
            CheckEnd();
            StateChanged?.Invoke();
            return r;
        }

        private void Commit(CaseResult r)
        {
            Results.Add(r);
            Economy.Apply(r);
            Rating.Apply(r);
            Skills.Apply(r);
            foreach (var m in r.Mistakes.Where(m => m.Money != 0))
                MoneyPopup?.Invoke(m.Money, Db.Mistake(m.Code).Title);
            if (r.Income > 0) MoneyPopup?.Invoke(r.Income, "комиссия");
            CaseClosed?.Invoke(r);
        }

        private void RequestNode(CaseState cs, string node)
        {
            if (!string.IsNullOrEmpty(node)) DialogueRequested?.Invoke(cs, node);
        }
    }

    public static class ClientExt
    {
        /// <summary>Базовое имя узлов клиента: Kirill_Hello → Kirill.</summary>
        public static string YarnNodeBase(this ClientData c)
        {
            var n = c.YarnNode ?? c.Id;
            int i = n.IndexOf('_');
            return i > 0 ? n.Substring(0, i) : n;
        }

        public static string FixGender(this string s, ClientData c) =>
            c.Gender == "m" ? s.Replace("ушла", "ушёл") : s;
    }
}

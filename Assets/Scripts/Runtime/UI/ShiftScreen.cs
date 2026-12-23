using System.Collections.Generic;
using System.Linq;
using Polka.Core;
using Polka.Dialogue;
using Polka.Model;
using Polka.Rules;
using Polka.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Polka.UI
{
    /// <summary>
    /// Экран смены: верхняя полоса, вкладки дел, диалоги, уведомления, горячие клавиши.
    /// Стойка, склад и оверлеи — в partial-файлах ShiftScreen.*.cs.
    /// </summary>
    public sealed partial class ShiftScreen : IScreen
    {
        public VisualElement Root { get; }
        private readonly GameSession _session;
        private readonly System.Action _onEnd;
        private readonly AudioSignals _audio;
        private ShiftSimulation _sim;

        private VisualElement _counter, _warehouse, _tabs, _popups, _fade;
        private Label _clock, _money, _moneyGoal, _rating, _ratingGoal, _queue, _notice;
        private float _noticeTimer, _endTimer = -1f;

        // диалоги: свой исполнитель на каждое дело + очередь узлов
        private readonly Dictionary<CaseState, YarnRunner> _runners = new Dictionary<CaseState, YarnRunner>();
        private readonly Dictionary<CaseState, Queue<string>> _pendingNodes = new Dictionary<CaseState, Queue<string>>();
        private readonly Dictionary<CaseState, string> _emotion = new Dictionary<CaseState, string>();
        private readonly Dictionary<CaseState, List<(float t, string text, string kind)>> _log =
            new Dictionary<CaseState, List<(float, string, string)>>();
        private CaseState _farewellCase;
        private string _farewellText;
        private float _farewellTimer;

        public ShiftScreen(GameSession session, AudioSignals audio, System.Action onEnd)
        {
            _session = session;
            _audio = audio;
            _onEnd = onEnd;
            Root = Ui.Instantiate("UI/Shift");
            _counter = Root.Q("counter");
            _warehouse = Root.Q("warehouse");
            _tabs = Root.Q("case-tabs");
            _popups = Root.Q("money-popups");
            _fade = Root.Q("fade");
            _clock = Root.Q<Label>("hud-clock");
            _money = Root.Q<Label>("hud-money");
            _moneyGoal = Root.Q<Label>("hud-money-goal");
            _rating = Root.Q<Label>("hud-rating");
            _ratingGoal = Root.Q<Label>("hud-rating-goal");
            _queue = Root.Q<Label>("hud-queue");
            // скорость времени: клик по часам или Z
            _speedLabel = Ui.Text("×1", "hud-speed");
            _clock.parent.Add(_speedLabel);
            _clock.parent.AddToClassList("hud-chip--button");
            _clock.parent.tooltip = "Скорость времени: клик или Z";
            _clock.parent.RegisterCallback<ClickEvent>(_ => CycleSpeed());
            _notice = Root.Q<Label>("notice");
            BuildCounter();
            BuildWarehouse();
            BuildOverlays();
            BuildReview();
            BuildTalk();
        }

        public ShiftSimulation Sim => _sim;

        // ================= Жизненный цикл =================

        public void OnShow()
        {
            _sim = _session.NewShift();
            _runners.Clear(); _pendingNodes.Clear(); _emotion.Clear(); _log.Clear();
            _farewellCase = null; _scannerCase = null; _endTimer = -1f;
            Ui.Show(_fade, false);
            Ui.Show(_review, false);
            ResetTalk();
            Ui.Show(_counter, true);
            Ui.Show(_warehouse, false);
            CloseOverlay();

            _sim.ClientArrived += cs => { _audio.Play(AudioSignals.Sound.ClientEnter); };
            _sim.ClientLeft += cs => { _audio.Play(AudioSignals.Sound.Error); };
            _sim.CaseOpened += cs =>
            {
                _emotion[cs] = "neutral";
                _farewellCase = null; // прощание прошлого клиента не накладываем на нового
                Log(cs, $"Дело открыто: {cs.Client.Name}, {(cs.Client.Kind == CaseKind.Pickup ? $"выдача, ячейка {cs.Client.Cell}" : "возврат")}");
                _selectedItem = cs.Items[0].ItemId;
            };
            _sim.PressureStarted += cs => { _audio.Play(AudioSignals.Sound.PatienceLow); Log(cs, "Клиент торопит (терпение < 50%)", "bad"); };
            _sim.FittingStarted += (cs, item) => Log(cs, $"Ушёл в примерочную: {_session.Db.Item(item).Name}" +
                                                         (cs.Get(item).OpenedOffCamera ? " — невскрытым, вскроет вне камер" : ""), cs.Get(item).OpenedOffCamera ? "bad" : null);
            _sim.FittingEnded += (cs, item) =>
            {
                Log(cs, "Вернулся из примерочной");
                if (cs != _sim.Active)
                    ShowNotice($"{cs.Client.Name} {(cs.Client.Gender == "m" ? "вернулся" : "вернулась")} из примерочной — вкладка вверху или Tab");
            };
            _sim.DialogueRequested += OnDialogueRequested;
            _sim.MoneyPopup += ShowMoneyPopup;
            _sim.Notice += ShowNotice;
            _sim.CaseClosed += OnCaseClosed;
            _sim.ShiftEnded += () => { _endTimer = 2.5f; Ui.Show(_fade, true); };

            RefreshAll();
            ShowNotice("Смена открыта. Q — сканировать QR клиента в очереди.");
        }

        public void OnHide() { CloseOverlay(); }

        public void Tick(float dt)
        {
            if (_sim == null) return;
            if (_endTimer >= 0)
            {
                _endTimer -= dt;
                if (_endTimer < 0) _onEnd();
                return;
            }
            // перемотка: до прихода клиента ×20, иначе выбранная скорость (Z)
            if (_skipping && (_sim.Queue.Count > 0 || _sim.Active != null || _sim.Ended)) _skipping = false;
            if (!NeedsAnswer) _sim.Tick(dt * (_skipping ? SkipSpeed : _speed)); // пока клиент ждёт ответа, время стоит
            HandleHotkeys();
            TickSearchFocus();
            TickDialogue(dt);
            if (_noticeTimer > 0) { _noticeTimer -= dt; if (_noticeTimer <= 0) Ui.Show(_notice, false); }
            if (_reviewTimer > 0) { _reviewTimer -= dt; if (_reviewTimer <= 0) Ui.Show(_review, false); }
            if (_farewellTimer > 0) { _farewellTimer -= dt; if (_farewellTimer <= 0) _farewellCase = null; }
            TickCounter(dt);
            RefreshHud();
            RefreshPatience();
            RefreshBubble();
        }

        private void RefreshAll()
        {
            RefreshHud();
            RefreshTabs();
            RefreshCounter();
            RefreshWarehouse();
            RefreshBubble();
        }

        // ================= Верхняя полоса =================

        private int _lastTabsHash = -1;

        private void RefreshHud()
        {
            var goals = _sim.Shift.Goals;
            _clock.text = _sim.ClockText;
            _speedLabel.text = _skipping ? "⏩" : $"×{_speed:0}";
            _speedLabel.EnableInClassList("hud-speed--fast", _skipping || _speed > 1f);
            _money.text = Ui.Money(_sim.Economy.Money);
            bool moneyOk = _sim.Economy.Money >= goals.Money;
            _moneyGoal.text = $"цель ≥ {Ui.Money(goals.Money)} {(moneyOk ? "✓" : "✗")}";
            _moneyGoal.EnableInClassList("hud-chip__goal--bad", !moneyOk);
            _moneyGoal.EnableInClassList("hud-chip__goal--good", moneyOk);
            float rating = _sim.Rating.Rating;
            bool ratingOk = rating >= goals.Rating - 1e-4f;
            _rating.text = Ui.Rating(rating);
            _ratingGoal.text = $"цель ≥ {Ui.Rating(goals.Rating)} {(ratingOk ? "✓" : "✗")}";
            _ratingGoal.EnableInClassList("hud-chip__goal--bad", !ratingOk);
            _ratingGoal.EnableInClassList("hud-chip__goal--good", ratingOk);
            _queue.text = $"Очередь: {_sim.Queue.Count}";

            int hash = _sim.OpenCases.Aggregate(17, (h, c) => (h * 31 + c.GetHashCode()) * 2 + (_sim.InFitting(c) ? 1 : 0)) * 7 + (_sim.Active?.GetHashCode() ?? 0);
            if (hash != _lastTabsHash) { _lastTabsHash = hash; RefreshTabs(); RefreshCounter(); RefreshWarehouse(); }
            foreach (var kv in _tabFills)
            {
                kv.Value.style.width = Length.Percent(Mathf.Clamp01(kv.Key.PatienceFraction) * 100f);
                kv.Value.style.backgroundColor = kv.Key.PatienceFraction < 0.5f ? new Color(0.784f, 0.27f, 0.17f) : new Color(0.243f, 0.557f, 0.353f);
                // неактивный клиент, который ждёт вас (вернулся из примерочной и говорит) — вкладка мигает
                bool waiting = kv.Key != _sim.Active && !_sim.InFitting(kv.Key) && _runners.TryGetValue(kv.Key, out var rr) && rr.IsRunning;
                kv.Value.parent?.parent?.EnableInClassList("case-tab--attention", waiting);
            }
        }

        private readonly Dictionary<CaseState, VisualElement> _tabFills = new Dictionary<CaseState, VisualElement>();

        private void RefreshTabs()
        {
            _tabs.Clear();
            _tabFills.Clear();
            if (_sim.OpenCases.Count == 0)
            {
                _tabs.Add(Ui.Text("Нет открытых дел", "case-tabs__empty"));
                return;
            }
            foreach (var cs in _sim.OpenCases)
            {
                var tab = Ui.El("case-tab");
                tab.EnableInClassList("case-tab--active", cs == _sim.Active);
                tab.Add(Ui.Text(cs.Client.Kind == CaseKind.Pickup ? "▣" : "↩", "case-tab__icon"));
                var col = Ui.El("case-tab__text");
                col.Add(Ui.Text(cs.Client.Name, "case-tab__title"));
                string sub = cs.Client.Kind == CaseKind.Pickup ? $"Выдача · ячейка {cs.Client.Cell}" : "Возврат";
                if (_sim.InFitting(cs)) sub += " · в примерочной";
                col.Add(Ui.Text(sub, "case-tab__sub"));
                tab.Add(col);
                var bar = Ui.El("case-tab__patience");
                var fill = Ui.El("case-tab__patience-fill");
                bar.Add(fill);
                tab.Add(bar);
                _tabFills[cs] = fill;
                var target = cs;
                tab.RegisterCallback<ClickEvent>(_ => _sim.SelectCase(target));
                _tabs.Add(tab);
            }
        }

        // ================= Уведомления и деньги =================

        private void ShowNotice(string text)
        {
            _notice.text = text;
            Ui.Show(_notice, true);
            _noticeTimer = 3.5f;
            if (text.StartsWith("Бип")) _audio.Play(AudioSignals.Sound.Ok);
            else if (text.StartsWith("Ошибка")) _audio.Play(AudioSignals.Sound.Error);
        }

        // ================= Скорость времени =================

        private const float SkipSpeed = 20f;
        private static readonly float[] Speeds = { 1f, 2f, 4f };
        private float _speed = 1f;
        private bool _skipping;
        private Label _speedLabel;

        /// <summary>У стойки и в очереди пусто — можно перемотать до следующего клиента.</summary>
        private bool CanSkip => _sim != null && !_sim.Ended && _sim.Active == null && _sim.Queue.Count == 0
                                && _sim.Location == PlayerLocation.Counter && !OverlayOpen;

        private void CycleSpeed()
        {
            int i = System.Array.IndexOf(Speeds, _speed);
            _speed = Speeds[(i + 1) % Speeds.Length];
            ShowNotice(_speed > 1f ? $"Время идёт быстрее: ×{_speed:0}  (Z — сменить)" : "Обычная скорость времени");
        }

        private void StartSkip()
        {
            if (!CanSkip) return;
            _skipping = true;
            _farewellCase = null;
            RefreshCounter();
        }

        private int _popupCount;

        private void ShowMoneyPopup(int delta, string caption)
        {
            var p = Ui.Text($"{Ui.SignedMoney(delta)}  {caption}", "money-popup " + (delta >= 0 ? "money-popup--plus" : "money-popup--minus"));
            int slot = _popupCount++ % 3;
            p.style.top = slot * 40;
            _popups.Add(p);
            p.schedule.Execute(() => { p.style.translate = new Translate(0, -24); p.style.opacity = 0; }).StartingIn(1400);
            p.schedule.Execute(() => p.RemoveFromHierarchy()).StartingIn(3200);
        }

        private VisualElement _review;
        private Label _reviewStars, _reviewText;
        private float _reviewTimer;

        private void BuildReview()
        {
            _review = Ui.El("review card hidden");
            _review.pickingMode = PickingMode.Ignore;
            _review.Add(_reviewStars = Ui.Text("", "review__stars"));
            _review.Add(_reviewText = Ui.Text("", "review__text"));
            _notice.parent.Insert(_notice.parent.IndexOf(_notice), _review);
        }

        /// <summary>Отзыв клиента после закрытия дела: сколько звёзд и за что сняты — отсюда складывается рейтинг.</summary>
        private void ShowReview(CaseResult r)
        {
            _reviewStars.text = $"★ {r.Review} из 5";
            _reviewStars.EnableInClassList("ok-text", r.Review >= 5);
            _reviewStars.EnableInClassList("error-text", r.Review <= 3);
            _reviewText.text = $"{r.Case.Client.Name}: {ReviewReason(r)}";
            _reviewTimer = 6f;
            Ui.Show(_review, true);
        }

        internal static string ReviewReason(CaseResult r) =>
            r.ReviewNotes.Count == 0 ? "всё хорошо" : string.Join(", ", r.ReviewNotes);

        private void OnCaseClosed(CaseResult r)
        {
            var cs = r.Case;
            ShowReview(r);
            if (r.Mistakes.Count == 0 && r.Decision != Decision.None) _audio.Play(AudioSignals.Sound.Ok);
            else if (r.Mistakes.Count > 0) _audio.Play(AudioSignals.Sound.Error);
            _runners.Remove(cs);
            _pendingNodes.Remove(cs);
            _lastTabsHash = -1;
        }

        // ================= Журнал дела =================

        private void Log(CaseState cs, string text, string kind = null)
        {
            if (!_log.TryGetValue(cs, out var list)) _log[cs] = list = new List<(float, string, string)>();
            list.Add((_sim.Clock, text, kind));
            if (cs == _sim.Active) RefreshSide();
        }

        // ================= Диалоги =================

        private void OnDialogueRequested(CaseState cs, string node)
        {
            if (!_session.Yarn.Has(node)) return;
            bool closing = node.EndsWith("_AfterAccept") || node.EndsWith("_AfterRefuse") || node.EndsWith("_Explain") && !_sim.OpenCases.Contains(cs);
            if (closing || !_sim.OpenCases.Contains(cs))
            {
                // прощальная реплика закрытого дела — показываем коротко
                var lines = CollectLines(node, cs);
                if (lines.Count > 0)
                {
                    _farewellCase = cs;
                    _farewellText = string.Join("\n", lines.Select(l => (l.Speaker == "Вы" ? "Вы: " : "") + l.Text));
                    _farewellSpeaker = lines.FirstOrDefault(l => l.Speaker != "Вы")?.Speaker ?? cs.Client.Name;
                    _farewellTimer = 3.5f + lines.Count;
                }
                return;
            }
            if (!_pendingNodes.TryGetValue(cs, out var q)) _pendingNodes[cs] = q = new Queue<string>();
            var runner = GetRunner(cs);
            if (runner.IsRunning) { q.Enqueue(node); return; } // не прерываем узел: в нём могут быть команды
            runner.Start(node);
            AfterRunnerStep(cs, runner);
        }

        private string _farewellSpeaker;

        private List<YarnLine> CollectLines(string node, CaseState cs)
        {
            var result = new List<YarnLine>();
            var r = new YarnRunner(_session.Yarn, cmd => HandleCommand(cs, cmd, onlyEmotion: true));
            r.Start(node);
            while (r.CurrentLine != null) { result.Add(r.CurrentLine); r.Advance(); }
            return result;
        }

        private YarnRunner GetRunner(CaseState cs)
        {
            if (!_runners.TryGetValue(cs, out var r))
                _runners[cs] = r = new YarnRunner(_session.Yarn, cmd => HandleCommand(cs, cmd, false));
            return r;
        }

        private void HandleCommand(CaseState cs, YarnCommand cmd, bool onlyEmotion)
        {
            switch (cmd.Name)
            {
                case "emotion":
                    if (cmd.Args.Length > 0) _emotion[cs] = cmd.Args[0];
                    if (cs == _sim.Active) RefreshPortrait();
                    break;
                case "go_fitting":
                    if (onlyEmotion) break;
                    _sim.StartFitting(cs);
                    break;
                case "back_from_fitting":
                    break; // возвращение уже обработала симуляция
                case "flag":
                    if (onlyEmotion || cmd.Args.Length == 0) break;
                    _sim.SetFlag(cs, cmd.Args[0]);
                    if (cmd.Args[0] == "opened_at_counter") Log(cs, $"Клиент вскрыл товар у стойки, в кадре · {_sim.ClockText}", "found");
                    if (cmd.Args[0] == "defect_claimed_at_counter") Log(cs, "Клиент заявил брак при вскрытии у стойки", "bad");
                    if (cs == _sim.Active) RefreshCounter(); // пакет → вскрытый товар, подсветка заявленного брака
                    break;
            }
        }

        private void AfterRunnerStep(CaseState cs, YarnRunner runner)
        {
            if (runner.CurrentLine != null)
                Log(cs, (runner.CurrentLine.Speaker == "Вы" ? "Вы: " : "«") + runner.CurrentLine.Text + (runner.CurrentLine.Speaker == "Вы" ? "" : "»"));
            if (runner.OptionsNext)
            {
                // вопрос показываем сразу вместе с ответами, отдельного «дальше» не нужно
                _question[cs] = runner.CurrentLine;
                runner.Advance();
            }
            // ушёл в примерочную — поторопить у стойки уже некому, терпение на паузе
            if (_sim.InFitting(cs) && _pendingNodes.TryGetValue(cs, out var waiting) && waiting.Count > 0)
                _pendingNodes[cs] = new Queue<string>(waiting.Where(n => !n.EndsWith("_Pressure")));
            if (!runner.IsRunning && _pendingNodes.TryGetValue(cs, out var q) && q.Count > 0)
            {
                runner.Start(q.Dequeue());
                AfterRunnerStep(cs, runner);
            }
            RefreshBubble();
        }

        private void AdvanceDialogue()
        {
            var cs = _sim.Active;
            if (cs == null || !_runners.TryGetValue(cs, out var r) || r.CurrentOptions != null) return;
            if (r.CurrentLine == null) return;
            r.Advance();
            AfterRunnerStep(cs, r);
        }

        private void ChooseOption(int i)
        {
            var cs = _sim.Active;
            if (cs == null || !_runners.TryGetValue(cs, out var r) || r.CurrentOptions == null) return;
            var text = r.CurrentOptions.Options[i].Text;
            Log(cs, "Вы: " + text);
            _sim.SpendReply();
            r.Choose(i);
            AfterRunnerStep(cs, r);
        }

        // ================= Горячие клавиши =================

        private void HandleHotkeys()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (Root.panel?.focusController?.focusedElement is TextField) { if (kb.escapeKey.wasPressedThisFrame) CloseOverlay(); return; }

            if (kb.escapeKey.wasPressedThisFrame) { CloseOverlay(); SetMode(ToolMode.None); }
            if (OverlayOpen)
            {
                if (kb.fKey.wasPressedThisFrame && _overlayKind == OverlayKind.Rulebook) CloseOverlay();
                return;
            }
            if (NeedsAnswer)
            {
                // обязательный ответ: доступны только варианты и справочник
                if (kb.fKey.wasPressedThisFrame) { OpenRulebook(); return; }
                HandleAnswerKeys(kb);
                return;
            }
            if (kb.wKey.wasPressedThisFrame) ToggleWarehouse();
            if (kb.tabKey.wasPressedThisFrame) _sim.NextTab();
            if (kb.fKey.wasPressedThisFrame) OpenRulebook();
            if (kb.zKey.wasPressedThisFrame) CycleSpeed();
            if (kb.hKey.wasPressedThisFrame) ToggleMentor();
            if (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)
            {
                if (CanSkip) StartSkip();
                else AdvanceDialogue();
            }

            if (_sim.Location == PlayerLocation.Warehouse)
            {
                if (kb.qKey.wasPressedThisFrame) ShowNotice("Сканер готов: кликните по пакету в ячейке");
                return;
            }
            if (kb.qKey.wasPressedThisFrame) ToolScanner();
            if (kb.eKey.wasPressedThisFrame) ToolLoupe();
            if (kb.rKey.wasPressedThisFrame) ToolScale();
            if (kb.tKey.wasPressedThisFrame) ToolCamera();
            if (kb.cKey.wasPressedThisFrame) ToolCompare();
            if (kb.mKey.wasPressedThisFrame) ToolManager();
            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) OnDecision(Decision.Give);
            if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) OnDecision(Decision.PartialRefusal);
            if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) OnDecision(Decision.AcceptReturn);
            if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) OnDecision(Decision.DefectReturn);
            if (kb.digit5Key.wasPressedThisFrame || kb.numpad5Key.wasPressedThisFrame) OnDecision(Decision.Refuse);
        }

        private void HandleAnswerKeys(Keyboard kb)
        {
            int count = _runners[_sim.Active].CurrentOptions.Options.Count;
            var digits = new[] { (kb.digit1Key, kb.numpad1Key), (kb.digit2Key, kb.numpad2Key), (kb.digit3Key, kb.numpad3Key), (kb.digit4Key, kb.numpad4Key) };
            for (int i = 0; i < digits.Length && i < count; i++)
                if (digits[i].Item1.wasPressedThisFrame || digits[i].Item2.wasPressedThisFrame) { ChooseOption(i); break; }
        }

        private void ToggleWarehouse()
        {
            if (_sim.Location == PlayerLocation.Counter)
            {
                if (_sim.Active == null) { ShowNotice("Сначала откройте дело: Q — скан QR клиента"); return; }
                if (_sim.Active.Client.Kind == CaseKind.Return) { ShowNotice("Возврат: товар у клиента, склад не нужен"); return; }
                SetMode(ToolMode.None);
                _sim.GoToWarehouse();
                Ui.Show(_counter, false);
                Ui.Show(_warehouse, true);
                RefreshWarehouse();
            }
            else
            {
                _sim.GoToCounter();
                Ui.Show(_warehouse, false);
                Ui.Show(_counter, true);
                RefreshCounter();
            }
        }
    }
}

using System.Linq;
using Polka.Model;
using Polka.Sim;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Polka.UI
{
    /// <summary>Справочник (F), выбор пункта регламента для решений 4/5, выбор «объяснить/просто отказать», сообщения.</summary>
    public sealed partial class ShiftScreen
    {
        private enum OverlayKind { None, Rulebook, RulePicker, Choice, Message }

        private VisualElement _overlay, _overlayList, _overlayActions;
        private Label _overlayTitle, _overlaySub;
        private TextField _overlaySearch;
        private OverlayKind _overlayKind = OverlayKind.None;
        private System.Action<string> _onRulePicked;

        private bool OverlayOpen => _overlayKind != OverlayKind.None;

        private void BuildOverlays()
        {
            _overlay = Root.Q("overlay");
            _overlayList = Root.Q("overlay-list");
            _overlayActions = Root.Q("overlay-actions");
            _overlayTitle = Root.Q<Label>("overlay-title");
            _overlaySub = Root.Q<Label>("overlay-sub");
            _overlaySearch = Root.Q<TextField>("overlay-search");
            _overlaySearch.textEdition.placeholder = "Поиск по номеру или тексту: «4.1», «бирка», «камера»…";
            _overlaySearch.RegisterValueChangedCallback(_ => FillRules());
            Root.Q<Button>("overlay-close").clicked += CloseOverlay;
            _overlay.RegisterCallback<ClickEvent>(e => { if (e.target == _overlay) CloseOverlay(); });
        }

        private void OpenOverlay(OverlayKind kind, string title, string sub, bool search)
        {
            _overlayKind = kind;
            _overlayTitle.text = title;
            _overlaySub.text = sub ?? "";
            Ui.Show(_overlaySub, !string.IsNullOrEmpty(sub));
            Ui.Show(_overlaySearch, search);
            _overlaySearch.SetValueWithoutNotify("");
            _overlayList.Clear();
            _overlayActions.Clear();
            Ui.Show(_overlay, true);
        }

        private void CloseOverlay()
        {
            if (_overlay == null) return;
            _overlayKind = OverlayKind.None;
            _onRulePicked = null;
            _focusSearchPending = false;
            Ui.Show(_overlay, false);
            _overlaySearch?.Blur();
        }

        // ---------------- справочник ----------------

        private void OpenRulebook()
        {
            if (_overlayKind == OverlayKind.Rulebook) { CloseOverlay(); return; }
            OpenOverlay(OverlayKind.Rulebook, "Регламент «Полки»", "Справочник — 0 минут, но очередь ждёт. F или Esc — закрыть.", true);
            FillRules();
        }

        private void FillRules()
        {
            _overlayList.Clear();
            string q = (_overlaySearch.value ?? "").Trim().ToLowerInvariant();
            int lastSection = -1;
            foreach (var r in _session.Db.Rules)
            {
                if (q.Length > 0 && !r.Id.StartsWith(q) && !r.Text.ToLowerInvariant().Contains(q)) continue;
                if (r.Section != lastSection)
                {
                    lastSection = r.Section;
                    _overlayList.Add(Ui.Text(SectionTitle(r.Section), "rule-section"));
                }
                var row = Ui.El("rule-row");
                row.Add(Ui.Text(r.Id, "rule-row__id"));
                row.Add(Ui.Text(r.Text, "rule-row__text body"));
                if (_overlayKind == OverlayKind.RulePicker)
                {
                    row.AddToClassList("rule-row--click");
                    var id = r.Id;
                    row.RegisterCallback<ClickEvent>(_ => { var cb = _onRulePicked; CloseOverlay(); cb?.Invoke(id); });
                }
                _overlayList.Add(row);
            }
        }

        private static string SectionTitle(int s) => s switch
        {
            0 => "0. Общие правила",
            1 => "1. Идентификация заказа и товара",
            2 => "2. Выдача, осмотр и примерка",
            3 => "3. Возврат полученного товара надлежащего качества",
            4 => "4. Товары, не подлежащие возврату",
            5 => "5. Брак",
            6 => "6. Подмена и сомнения",
            _ => s.ToString()
        };

        // ---------------- решения ----------------

        private void OnDecision(Decision d)
        {
            if (OverlayOpen) return;
            var blocker = _sim.DecisionBlocker(d);
            if (blocker != null) { ShowNotice(blocker); _audio.Play(AudioSignals.Sound.Error); return; }
            var cs = _sim.Active;
            // Решение не ждёт конца реплики. Но если за ней вопрос или клиент уходит мерить — сначала это
            FinishLines(cs);
            if (NeedsAnswer) return;
            blocker = _sim.DecisionBlocker(d);
            if (blocker != null) { ShowNotice(blocker); return; }

            if (!DecisionText.NeedsRule(d)) { Finish(d, null, false); return; }

            OpenOverlay(OverlayKind.RulePicker, $"«{DecisionText.Title(d)}» — выберите пункт регламента",
                "Без пункта это не отказ, а каприз. Поиск по номеру или тексту.", true);
            _onRulePicked = rule =>
            {
                if (d == Decision.Refuse) AskExplain(rule);
                else Finish(d, rule, false);
            };
            FillRules();
            _focusSearchPending = true;
        }

        private bool _focusSearchPending;

        /// <summary>
        /// Фокус в поиск — только когда клавиша решения отпущена: иначе её цифра (4/5) печатается в поле
        /// и фильтрует список, пряча нужный пункт.
        /// </summary>
        private void TickSearchFocus()
        {
            if (!_focusSearchPending) return;
            var kb = Keyboard.current;
            if (kb != null && kb.anyKey.isPressed) return;
            _focusSearchPending = false;
            _overlaySearch.schedule.Execute(() => { if (_overlayKind == OverlayKind.RulePicker) _overlaySearch.Focus(); });
        }

        private void AskExplain(string rule)
        {
            var cs = _sim.Active;
            var r = _session.Db.Rule(rule);
            OpenOverlay(OverlayKind.Choice, $"Отказать по пункту {rule}", r?.Text, false);
            bool hasExplain = cs != null && !cs.Explained;
            if (hasExplain)
                _overlayList.Add(Ui.Btn("Объяснить правило — клиент не снизит оценку (+1 мин)", "btn choice", () => { CloseOverlay(); Finish(Decision.Refuse, rule, true); }));
            _overlayList.Add(Ui.Btn(cs != null && cs.Explained ? "Отказать (правило уже объяснено)" : "Просто отказать — минус звезда в отзыве", "btn choice", () => { CloseOverlay(); Finish(Decision.Refuse, rule, false); }));
        }

        private void Finish(Decision d, string rule, bool explain)
        {
            var cs = _sim.Active;
            if (cs == null) return;
            if (explain) _sim.MarkExplained(cs);
            Log(cs, $"Решение: {DecisionText.Title(d)}" + (rule != null ? $", п. {rule}" : ""));
            var result = _sim.Decide(d, rule);
            if (result == null) return;
            if (explain) OnDialogueRequested(cs, cs.Client.YarnNodeBase() + "_Explain");
            SetMode(ToolMode.None);
            _selectedItem = _sim.Active?.Items[0].ItemId;
            _lastWeight = -1;
            _lastTabsHash = -1;
            RefreshAll();
        }

        // ---------------- сообщение ----------------

        private void ShowMessage(string title, string text)
        {
            OpenOverlay(OverlayKind.Message, title, null, false);
            _overlayList.Add(Ui.Text(text, "body"));
            _overlayActions.Add(Ui.Btn("Понятно", "btn btn--accent", CloseOverlay));
        }
    }
}

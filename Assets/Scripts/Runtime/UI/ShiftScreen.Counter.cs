using System.Collections.Generic;
using System.Linq;
using Polka.Model;
using Polka.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace Polka.UI
{
    public enum ToolMode { None, Loupe, Compare }

    /// <summary>Экран стойки: инструменты, клиент, товар с признаками, карточка/журнал, панель решений.</summary>
    public sealed partial class ShiftScreen
    {
        private const float ImgW = 554f, ImgH = 396f, SrcW = 700f, SrcH = 500f;

        private VisualElement _tools, _portrait, _bubble, _bubbleOptions, _fittingSign, _emptyCounter, _patienceBox;
        private VisualElement _patienceFill, _deskItems, _itemStage, _itemImage, _itemOverlays, _itemZones, _scales;
        private VisualElement _sideCard, _sideLog, _decisions, _camCounter, _lens;
        private Label _patienceValue, _bubbleSpeaker, _bubbleText, _bubbleHint, _itemCaption, _toolMode;
        private Label _scalesValue, _scalesNote, _emptyTitle, _emptyHint, _fittingText, _itemEmptyTitle;
        private Button _skipButton, _itemEmptyButton;
        private VisualElement _itemEmpty, _itemEmptyIcon;
        private Button _tabCard, _tabLog;
        private readonly Dictionary<string, VisualElement> _toolButtons = new Dictionary<string, VisualElement>();
        private readonly Dictionary<Decision, VisualElement> _decisionButtons = new Dictionary<Decision, VisualElement>();
        private Label _managerBadge;
        private VisualElement _managerButton;

        private string _selectedItem;
        private ToolMode _mode = ToolMode.None;
        private string _compareField;
        private bool _showLog;
        private float _camTimer;
        private int _lastWeight = -1;
        private string _lastWeightItem;

        // ---------------- построение ----------------

        private void BuildCounter()
        {
            Art.Apply(Root.Q("counter-bg"), "Backgrounds/counter_bg", "Backgrounds/counter_bg.png");
            Root.Q("counter-bg").Q<Label>(className: "placeholder__label")?.RemoveFromHierarchy(); // фон-заглушка без подписи по центру
            _tools = Root.Q("tools");
            _portrait = Root.Q("portrait");
            _bubble = Root.Q("bubble");
            _bubbleOptions = Root.Q("bubble-options");
            _bubbleSpeaker = Root.Q<Label>("bubble-speaker");
            _bubbleText = Root.Q<Label>("bubble-text");
            _bubbleHint = Root.Q<Label>("bubble-hint");
            _fittingSign = Root.Q("fitting-sign");
            _fittingText = Root.Q<Label>("fitting-text");
            _emptyCounter = Root.Q("empty-counter");
            _emptyTitle = Root.Q<Label>("empty-title");
            _emptyHint = Root.Q<Label>("empty-hint");
            BuildMentor();
            _skipButton = new Button(StartSkip) { text = "⏩  Перемотать до клиента · Пробел" };
            _skipButton.AddToClassList("btn");
            _skipButton.AddToClassList("empty-counter__skip");
            _emptyCounter.Add(_skipButton);
            _patienceBox = Root.Q("patience");
            _patienceFill = Root.Q("patience-fill");
            _patienceValue = Root.Q<Label>("patience-value");
            _deskItems = Root.Q("desk-items");
            _itemStage = Root.Q("item-stage");
            _itemImage = Root.Q("item-image");
            // заглушка «товар не на стойке»: вместо большой пустой картинки — тихая надпись и кнопка склада
            _itemEmpty = Ui.El("item-empty");
            _itemEmptyIcon = Ui.El("item-empty__icon");
            _itemEmpty.Add(_itemEmptyIcon);
            _itemEmptyTitle = Ui.Text("", "item-empty__title");
            _itemEmpty.Add(_itemEmptyTitle);
            _itemEmptyButton = new Button(ToggleWarehouse) { text = "На склад · W" };
            _itemEmptyButton.AddToClassList("btn");
            _itemEmptyButton.AddToClassList("item-empty__btn");
            _itemEmpty.Add(_itemEmptyButton);
            _itemEmpty.pickingMode = PickingMode.Position;
            _itemStage.Add(_itemEmpty);
            Ui.Show(_itemEmpty, false);
            _itemOverlays = Root.Q("item-overlays");
            _itemZones = Root.Q("item-zones");
            _itemCaption = Root.Q<Label>("item-caption");
            _toolMode = Root.Q<Label>("tool-mode");
            _scales = Root.Q("scales");
            _scalesValue = Root.Q<Label>("scales-value");
            _scalesNote = Root.Q<Label>("scales-note");
            _sideCard = Root.Q("side-card");
            _sideLog = Root.Q("side-log");
            _tabCard = Root.Q<Button>("side-tab-card");
            _tabLog = Root.Q<Button>("side-tab-log");
            _decisions = Root.Q("decisions");
            _camCounter = Root.Q("cam-monitor-counter");

            _tabCard.clicked += () => { _showLog = false; RefreshSide(); };
            _tabLog.clicked += () => { _showLog = true; RefreshSide(); };
            _bubble.RegisterCallback<ClickEvent>(_ => AdvanceDialogue());

            AddTool("scanner", "QR", "Сканер", "Q", ToolScanner, "UI/icons/scanner");
            AddTool("warehouse", "▦", "Склад", "W", ToggleWarehouse, "UI/icons/warehouse");
            AddTool("loupe", "◎", "Лупа", "E", ToolLoupe, "UI/icons/loupe");
            AddTool("scale", "⚖", "Весы", "R", ToolScale, "UI/icons/scales");
            AddTool("camera", "◉", "Камера", "T", ToolCamera, "UI/icons/camera");
            AddTool("compare", "⇄", "Сверка", "C", ToolCompare, "UI/icons/compare");
            AddTool("rulebook", "§", "Справочник", "F", OpenRulebook, "UI/icons/rulebook");

            AddDecision(Decision.Give, "✓", "Выдать", "Клавиша 1");
            AddDecision(Decision.PartialRefusal, "½", "Частичный отказ", "Клавиша 2");
            AddDecision(Decision.AcceptReturn, "↩", "Принять возврат", "Клавиша 3");
            AddDecision(Decision.DefectReturn, "⚠", "Возврат: брак", "Клавиша 4 · + пункт");
            AddDecision(Decision.Refuse, "✕", "Отказать", "Клавиша 5 · + пункт");
            _managerButton = Ui.El("decision decision--manager");
            _managerButton.Add(Ui.Text("☎", "decision__icon"));
            var mcol = Ui.El();
            mcol.Add(Ui.Text("Управляющая", "decision__title"));
            _managerBadge = Ui.Text("M · 4 мин · осталось 2", "decision__key");
            mcol.Add(_managerBadge);
            _managerButton.Add(mcol);
            _managerButton.RegisterCallback<ClickEvent>(_ => ToolManager());
            _decisions.Add(_managerButton);

            // зоны товара: лупа-линза и drag на весы
            _lens = Ui.El("loupe-lens hidden");
            _lens.pickingMode = PickingMode.Ignore;
            _itemStage.Add(_lens);
            _itemStage.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (_mode != ToolMode.Loupe) return;
                var p = _itemStage.WorldToLocal(e.position);
                _lens.style.left = p.x - 60; _lens.style.top = p.y - 60;
            });
            _itemStage.RegisterCallback<ClickEvent>(_ => OnItemStageClick());
            SetupDragToScale();
        }

        private void AddTool(string id, string glyph, string label, string key, System.Action action, string icon)
        {
            var b = Ui.El("tool");
            if (Art.Exists(icon)) { var i = Ui.El("tool__icon"); i.style.backgroundImage = new StyleBackground(Art.Load(icon)); b.Add(i); }
            else b.Add(Ui.Text(glyph, "tool__glyph"));
            b.Add(Ui.Text(label, "tool__label"));
            b.Add(Ui.Text(key, "tool__key"));
            b.RegisterCallback<ClickEvent>(_ => action());
            _tools.Add(b);
            _toolButtons[id] = b;
        }

        private void AddDecision(Decision d, string glyph, string title, string key)
        {
            var b = Ui.El("decision");
            b.Add(Ui.Text(glyph, "decision__icon"));
            var col = Ui.El();
            col.Add(Ui.Text(title, "decision__title"));
            col.Add(Ui.Text(key, "decision__key"));
            b.Add(col);
            b.RegisterCallback<ClickEvent>(_ => OnDecision(d));
            _decisions.Add(b);
            _decisionButtons[d] = b;
        }

        // ---------------- обновление ----------------

        private void TickCounter(float dt)
        {
            if (_sim.Active == null)
            {
                RefreshEmptyCounter();
            }
            _camTimer -= dt;
            if (_camTimer <= 0)
            {
                _camTimer = 0.3f;
                CameraMonitor.Build(_camCounter, _sim, compact: true);
                if (_sim.Location == PlayerLocation.Warehouse) CameraMonitor.Build(_camWarehouse, _sim, compact: false);
                RefreshDecisions();
                RefreshTools();
                RefreshMentor();
                if (_sim.Active != null && _sim.InFitting(_sim.Active))
                    _fittingText.text = $"{_sim.Active.Client.Name} в примерочной · ~{Mathf.CeilToInt(_sim.FittingRemaining(_sim.Active))} c";
            }
        }

        private void RefreshEmptyCounter()
        {
            bool queue = _sim.Queue.Count > 0;
            _emptyTitle.text = queue ? $"{_sim.Queue[0].Client.Name} подходит к стойке" : _skipping ? "Ждём клиента…" : "Клиентов пока нет";
            _emptyHint.text = queue ? "Q — отсканировать QR с телефона" : "";
            Ui.Show(_emptyHint, queue);
            Ui.Show(_skipButton, !queue && !_skipping);
        }

        private CaseState _lastCounterCase;
        private string _lastCounterState;

        private void RefreshCounter()
        {
            if (_sim == null) return;
            var cs = _sim.Active;
            bool fitting = cs != null && _sim.InFitting(cs);
            Ui.Show(_emptyCounter, cs == null);
            Ui.Show(_fittingSign, fitting);
            Ui.Show(_patienceBox, cs != null);
            Ui.Show(_portrait, cs != null && !fitting);
            if (cs == null)
            {
                RefreshEmptyCounter();
            }
            if (cs != null && (_selectedItem == null || cs.Items.All(i => i.ItemId != _selectedItem)))
                _selectedItem = cs.Items[0].ItemId;
            RefreshPortrait();
            RefreshDesk();
            RefreshSide();
            RefreshDecisions();
            RefreshTools();
            RefreshBubble();
        }

        private void RefreshPortrait()
        {
            var cs = _sim?.Active;
            if (cs == null) return;
            _emotion.TryGetValue(cs, out var emo);
            string path = Art.Portrait(cs.Client.Id, emo ?? "neutral");
            Art.Apply(_portrait, path, $"{cs.Client.Name}\n{path}.png\n(эмоция: {emo ?? "neutral"})");
        }

        private void RefreshPatience()
        {
            var cs = _sim.Active;
            if (cs == null) return;
            float f = Mathf.Clamp01(cs.PatienceFraction);
            _patienceFill.style.width = Length.Percent(f * 100f);
            _patienceFill.EnableInClassList("bar__fill--low", f < 0.5f);
            int secLeft = Mathf.CeilToInt(cs.PatienceTotal - cs.WaitedSec);
            _patienceValue.text = _sim.InFitting(cs) ? "пауза" : $"{secLeft} c";
        }

        private void RefreshDesk()
        {
            _deskItems.Clear();
            _itemOverlays.Clear();
            _itemZones.Clear();
            var cs = _sim.Active;
            Ui.Show(_itemStage, cs != null);
            Ui.Show(_scales, cs != null);
            if (cs == null) return;

            foreach (var ci in cs.Items)
            {
                var item = _session.Db.Item(ci.ItemId);
                var row = Ui.El("desk-item");
                row.EnableInClassList("desk-item--active", ci.ItemId == _selectedItem);
                var col = Ui.El();
                col.Add(Ui.Text(item.Name, "caption bold"));
                col.Add(Ui.Text(StatusIcon(ci) + " " + ci.StatusText(TimeUtil.Format, cs.IsPickup), "desk-item__status"));
                row.Add(col);
                var id = ci.ItemId;
                row.RegisterCallback<ClickEvent>(_ => { _selectedItem = id; RefreshDesk(); RefreshSide(); });
                _deskItems.Add(row);
            }

            var sel = cs.Get(_selectedItem);
            var it = _session.Db.Item(sel.ItemId);
            bool onCounter = sel.Status != ItemStatus.InWarehouse && sel.Status != ItemStatus.InFitting;
            if (!onCounter)
            {
                bool inFitting = sel.Status == ItemStatus.InFitting;
                Ui.Show(_itemImage, false);
                Ui.Show(_itemEmpty, true);
                _itemEmptyTitle.text = inFitting ? "Товар у клиента в примерочной" : $"Товар ещё на складе · ячейка {cs.Client.Cell}";
                string icon = inFitting ? null : "UI/icons/warehouse";
                _itemEmptyIcon.style.backgroundImage = icon != null && Art.Exists(icon) ? new StyleBackground(Art.Load(icon)) : new StyleBackground();
                Ui.Show(_itemEmptyIcon, !inFitting);
                Ui.Show(_itemEmptyButton, !inFitting);
                _itemCaption.text = it.Name;
                return;
            }
            Ui.Show(_itemImage, true);
            Ui.Show(_itemEmpty, false);

            // При выдаче сотрудник товар не вскрывает (2.3): пока клиент не вскрыл, на стойке лежит пакет.
            bool sealedBag = cs.IsPickup && !sel.OpenedAtCounter && !sel.OpenedOffCamera;
            if (sealedBag)
            {
                string bag = it.BagSprite ?? "Items/bag_grey";
                Art.Apply(_itemImage, bag, $"Пакет «{it.Name}» не вскрыт\nвскрывает клиент — у стойки, в кадре");
                _itemCaption.text = $"{it.Name} · {sel.StatusText(TimeUtil.Format, true)}";
                _scalesValue.text = "— г";
                _scalesNote.text = "при выдаче не нужны";
                return;
            }
            Art.Apply(_itemImage, it.Sprite, $"{it.Name}\n{it.Sprite}.png");
            _itemCaption.text = $"{it.Name} · {sel.StatusText(TimeUtil.Format, cs.IsPickup)}";

            foreach (var f in it.Features)
            {
                if (f.Reveal == RevealKind.Decoy || f.Zone == null || f.Zone.Length < 4) continue;
                bool found = cs.Found(it.Id, f.Id);
                var rect = new Rect(f.Zone[0] * ImgW / SrcW, f.Zone[1] * ImgH / SrcH, f.Zone[2] * ImgW / SrcW, f.Zone[3] * ImgH / SrcH);

                // слой признака: картинка-оверлей, иначе векторный рисунок
                bool claimed = !found && _sim.IsClaimed(cs, f);
                bool show = found || claimed || f.Reveal == RevealKind.Visible;
                if (show)
                {
                    if (!string.IsNullOrEmpty(f.Overlay) && Art.Exists(f.Overlay))
                    {
                        var layer = Ui.El("overlay-layer");
                        layer.style.backgroundImage = new StyleBackground(Art.Load(f.Overlay));
                        layer.pickingMode = PickingMode.Ignore;
                        _itemOverlays.Add(layer);
                    }
                    else _itemOverlays.Add(FeatureDrawing.Create(f.Id, rect));
                }

                var zone = Ui.El("feature-mark");
                zone.style.left = rect.x; zone.style.top = rect.y; zone.style.width = rect.width; zone.style.height = rect.height;
                if (found)
                {
                    zone.AddToClassList("feature-mark--found");
                    zone.Add(Ui.Text("✓ " + (f.Label ?? f.Id), "feature-mark__label"));
                }
                else if (claimed)
                {
                    zone.AddToClassList("feature-mark--claimed");
                    zone.Add(Ui.Text("? Клиент показывает сюда — проверьте лупой (E)", "feature-mark__label"));
                }
                else if (f.Reveal == RevealKind.Visible) zone.AddToClassList("feature-mark--visible");
                var fid = f.Id; var iid = it.Id; var reveal = f.Reveal;
                bool needsLoupe = reveal == RevealKind.Loupe || claimed;
                zone.RegisterCallback<PointerEnterEvent>(_ => { if (_mode == ToolMode.Loupe && needsLoupe && !cs.Found(iid, fid)) zone.AddToClassList("feature-mark--hover"); });
                zone.RegisterCallback<PointerLeaveEvent>(_ => zone.RemoveFromClassList("feature-mark--hover"));
                zone.RegisterCallback<ClickEvent>(e =>
                {
                    if (_mode == ToolMode.Compare) return; // обрабатывает клик по сцене
                    e.StopPropagation();
                    if (_sim.RevealFeature(iid, fid)) { Log(cs, "Найдено: " + (f.Label ?? fid), "found"); _audio.Play(AudioSignals.Sound.Ok); RefreshDesk(); }
                    else if (needsLoupe && _mode != ToolMode.Loupe) ShowNotice("Включите лупу (E), чтобы рассмотреть детали");
                });
                _itemZones.Add(zone);
            }

            // весы
            _scalesValue.text = _lastWeightItem == it.Id && _lastWeight >= 0 ? $"{_lastWeight} г" : "— г";
            _scalesNote.text = _lastWeightItem == it.Id && _lastWeight >= 0
                ? (it.WeightMismatch ? $"✗ в карточке {it.CardWeight} г" : $"✓ в карточке {it.CardWeight} г")
                : "перетащите товар или R";
        }

        private static string StatusIcon(CaseItem ci) =>
            ci.Status == ItemStatus.InWarehouse ? "▦" : ci.Status == ItemStatus.InFitting ? "⌂" : ci.OpenedOffCamera ? "⚠" : ci.OpenedAtCounter ? "◉" : "○";

        private void RefreshSide()
        {
            if (_sim == null) return;
            _tabCard.EnableInClassList("side__tab--on", !_showLog);
            _tabLog.EnableInClassList("side__tab--on", _showLog);
            Ui.Show(_sideCard, !_showLog);
            Ui.Show(_sideLog, _showLog);
            _sideCard.Clear();
            _sideLog.Clear();
            var cs = _sim.Active;
            if (cs == null) { _sideCard.Add(Ui.Text("Нет открытого дела", "caption")); return; }

            // журнал
            if (_log.TryGetValue(cs, out var entries))
                foreach (var (t, text, kind) in entries.AsEnumerable().Reverse())
                {
                    var row = Ui.El("log-entry" + (kind != null ? " log-entry--" + kind : ""));
                    row.Add(Ui.Text(TimeUtil.Format(t), "log-entry__time"));
                    row.Add(Ui.Text(text, "log-entry__text"));
                    _sideLog.Add(row);
                }

            // карточка
            var ci = cs.Get(_selectedItem ?? cs.Items[0].ItemId);
            var it = _session.Db.Item(ci.ItemId);
            if (cs.Client.Kind == CaseKind.Return && !ci.Scanned)
            {
                _sideCard.Add(Ui.Text($"Возврат: {cs.Client.Name}", "body bold"));
                _sideCard.Add(Ui.Text("Отсканируйте QR на пакете возврата (Q) — на экране появится карточка именно этого товара (3.4).", "caption"));
                return;
            }
            var photo = Ui.El("card-photo");
            Art.Apply(photo, it.Sprite, it.Sprite + ".png");
            _sideCard.Add(photo);
            _sideCard.Add(Ui.Text(it.Name, "body bold"));
            CardRow("Артикул", it.Article, null);
            CardRow("Стоимость", Ui.Money(it.Price), null);
            CardRow("Серийный номер", string.IsNullOrEmpty(it.CardSerial) ? "—" : it.CardSerial, "serial");
            CardRow("Вес по карточке", $"{it.CardWeight} г", "weight");
            CardRow("Фото / внешний вид", "см. фото", "look");
            var ret = CardRow("Возвратность", it.Returnable ? "возвратный" : "возврату не подлежит", null);
            ret.Q<Label>(className: "card-row__value").AddToClassList(it.Returnable ? "verdict-ok" : "verdict-bad");
            if (cs.Client.Kind == CaseKind.Return) CardRow("Получен", $"{cs.Client.DaysSinceReceived} дн. назад (срок 14)", null);
            if (!string.IsNullOrEmpty(it.Note) && cs.Client.Kind == CaseKind.Return && !it.Returnable) _sideCard.Add(Ui.Text(it.Note, "caption"));
            CardRow("Статус", ci.StatusText(TimeUtil.Format, cs.IsPickup), null);

            // найденные признаки
            var found = cs.FoundFeatures.Where(k => k.StartsWith(it.Id + "/")).ToList();
            if (found.Count > 0)
            {
                _sideCard.Add(Ui.Text("Улики:", "caption bold"));
                foreach (var k in found)
                {
                    var f = it.FindFeature(k.Substring(it.Id.Length + 1));
                    _sideCard.Add(Ui.Text("✗ " + (f?.Label ?? k), "caption error-text"));
                }
            }
        }

        private VisualElement CardRow(string key, string value, string compareField)
        {
            var row = Ui.El("card-row");
            row.Add(Ui.Text(key, "card-row__key"));
            row.Add(Ui.Text(value, "card-row__value"));
            if (compareField != null && _mode == ToolMode.Compare)
            {
                row.AddToClassList("card-row--click");
                row.EnableInClassList("card-row--selected", _compareField == compareField);
                row.RegisterCallback<ClickEvent>(_ =>
                {
                    _compareField = compareField;
                    ShowNotice("Теперь кликните по товару — сверить с ним поле «" + key + "»");
                    RefreshSide();
                });
            }
            _sideCard.Add(row);
            return row;
        }

        private void RefreshDecisions()
        {
            if (_sim == null) return;
            foreach (var kv in _decisionButtons)
            {
                var blocker = _sim.DecisionBlocker(kv.Key);
                kv.Value.EnableInClassList("decision--disabled", blocker != null);
                kv.Value.tooltip = blocker ?? "";
            }
            _managerBadge.text = $"M · 4 мин · осталось {_sim.ManagerCallsLeft}";
            _managerButton.EnableInClassList("decision--disabled", _sim.ManagerCallsLeft <= 0 || _sim.Active == null);
        }

        private void RefreshTools()
        {
            if (_sim == null) return;
            _toolButtons["loupe"].EnableInClassList("tool--on", _mode == ToolMode.Loupe);
            _toolButtons["compare"].EnableInClassList("tool--on", _mode == ToolMode.Compare);
            bool caseAtCounter = _sim.Active != null && !_sim.InFitting(_sim.Active);
            foreach (var id in new[] { "loupe", "scale", "camera", "compare" })
                _toolButtons[id].EnableInClassList("tool--disabled", !caseAtCounter);
            _toolButtons["scanner"].EnableInClassList("tool--attention", _sim.Active == null && _sim.Queue.Count > 0 && _sim.Location == PlayerLocation.Counter);
            Ui.Show(_toolMode, _mode != ToolMode.None);
            _toolMode.text = _mode == ToolMode.Loupe ? "Лупа: наведите на товар" : _mode == ToolMode.Compare ? "Сверка: поле карточки → товар" : "";
            Ui.Show(_lens, _mode == ToolMode.Loupe);
        }

        private string _bubbleKey;

        private void RefreshBubble()
        {
            if (_sim == null) return;
            var cs = _sim.Active;
            YarnRunnerView(cs, out var speaker, out var text, out var options, out bool canAskOpen);
            bool show = text != null || options != null;
            // Пересобираем только при смене содержимого: иначе кнопки ответов пересоздаются каждый кадр и клик теряется
            var key = show + "|" + speaker + "|" + text + "|" + (options == null ? "" : string.Join("¦", options)) + "|" + canAskOpen
                      + "|" + (_farewellCase != null && cs != _farewellCase);
            if (key == _bubbleKey) return;
            _bubbleKey = key;
            _bubbleOptions.Clear();
            Ui.Show(_bubble, show);
            if (!show) return;
            _bubbleSpeaker.text = speaker ?? "";
            _bubbleText.text = text ?? "";
            Ui.Show(_bubbleText, !string.IsNullOrEmpty(text));
            if (options != null)
                for (int i = 0; i < options.Count; i++)
                {
                    int idx = i;
                    _bubbleOptions.Add(Ui.Btn($"{i + 1}) {options[i]}", "btn bubble__option", () => ChooseOption(idx)));
                }
            if (canAskOpen && options == null)
                _bubbleOptions.Add(Ui.Btn("«Вскройте, пожалуйста, здесь, у стойки» (1 мин)", "btn bubble__option", AskOpen));
            _bubbleHint.text = options != null ? "клик или клавиша 1–" + options.Count
                : canAskOpen ? "по желанию клиента"
                : _farewellCase != null && cs != _farewellCase ? "" : "клик / пробел — дальше";
        }

        private void YarnRunnerView(CaseState cs, out string speaker, out string text, out List<string> options, out bool canAskOpen)
        {
            speaker = null; text = null; options = null; canAskOpen = false;
            if (cs != null && _runners.TryGetValue(cs, out var r) && r.IsRunning)
            {
                if (r.CurrentLine != null) { speaker = r.CurrentLine.Speaker; text = r.CurrentLine.Text; }
                if (r.CurrentOptions != null) options = r.CurrentOptions.Options.Select(o => o.Text).ToList();
                return;
            }
            if (_farewellCase != null)
            {
                speaker = cs != null && cs != _farewellCase ? _farewellSpeaker + " · уходит" : _farewellSpeaker; text = _farewellText;
                return;
            }
            if (cs != null && !_sim.InFitting(cs))
            {
                // выдача: товар у клиента на стойке, ещё не вскрыт — можно попросить вскрыть в кадре (2.3, 6.3)
                canAskOpen = _sim.CanAskOpenAtCounter(cs);
                if (canAskOpen) { speaker = "Вы"; text = "Пакет у клиента. Вскрывает он сам — лучше у стойки, в кадре."; }
            }
        }

        private void AskOpen()
        {
            var cs = _sim.Active;
            if (cs == null) return;
            if (_sim.AskOpenAtCounter())
            {
                Log(cs, $"«Вскройте, пожалуйста, здесь» — клиент вскрыл у стойки, {_sim.ClockText}", "found");
                RefreshCounter();
            }
        }

        // ---------------- инструменты ----------------

        private void SetMode(ToolMode m)
        {
            if (m == ToolMode.Loupe && _mode != ToolMode.Loupe) _sim.ToggleLoupe();
            else if (m != ToolMode.Loupe && _mode == ToolMode.Loupe) _sim.ToggleLoupe();
            _mode = m;
            if (m != ToolMode.Compare) _compareField = null;
            RefreshTools();
            RefreshDesk();
            RefreshSide();
        }

        private void ToolScanner()
        {
            if (_sim.Location == PlayerLocation.Warehouse) { ShowNotice("Сканер готов: кликните по пакету"); return; }
            var cs = _sim.Active;
            if (cs != null && !_sim.InFitting(cs))
            {
                bool NeedScan(CaseItem x) => x.Status != ItemStatus.InWarehouse && x.Status != ItemStatus.InFitting &&
                                             (!x.Scanned || (x.WasInFitting && !x.RecheckedAfterFitting));
                // сначала выделенный пакет, иначе любой другой пакет этого клиента, который ждёт скана
                var ci = cs.Get(_selectedItem ?? cs.Items[0].ItemId);
                if (ci == null || !NeedScan(ci)) ci = cs.Items.FirstOrDefault(NeedScan);
                if (ci != null)
                {
                    _selectedItem = ci.ItemId;
                    if (_sim.ScanItemAtCounter(ci.ItemId))
                    {
                        Log(cs, $"Скан пакета: {_session.Db.Item(ci.ItemId).Name}", "found");
                        RefreshCounter();
                    }
                    return;
                }
                // QR следующего клиента — только когда текущий отпущен; иначе сканер «перескакивает» на чужое дело
                if (_sim.Queue.Count > 0)
                {
                    ShowNotice($"Сначала закончите с клиентом «{cs.Client.Name}» — решение 1–5");
                    return;
                }
            }
            if (_sim.Queue.Count == 0) { ShowNotice("Очередь пуста — сканировать некого"); return; }
            if (_sim.ScanClientQr())
            {
                _audio.Play(AudioSignals.Sound.Ok);
                _lastTabsHash = -1;
                RefreshAll();
            }
        }

        private void ToolLoupe()
        {
            if (_sim.Active == null || _sim.InFitting(_sim.Active)) { ShowNotice("Нет товара на стойке"); return; }
            SetMode(_mode == ToolMode.Loupe ? ToolMode.None : ToolMode.Loupe);
        }

        private void ToolCompare()
        {
            if (_sim.Active == null || _sim.InFitting(_sim.Active)) { ShowNotice("Нет товара на стойке"); return; }
            _showLog = false;
            SetMode(_mode == ToolMode.Compare ? ToolMode.None : ToolMode.Compare);
            if (_mode == ToolMode.Compare) ShowNotice("Сверка: кликните поле карточки справа, затем товар");
        }

        private void ToolScale()
        {
            var cs = _sim.Active;
            if (cs == null) { ShowNotice("Нет открытого дела"); return; }
            var ci = cs.Get(_selectedItem);
            if (ci.Status == ItemStatus.InWarehouse || ci.Status == ItemStatus.InFitting) { ShowNotice("Товара нет на стойке"); return; }
            Weigh(ci.ItemId);
        }

        private void Weigh(string itemId)
        {
            int w = _sim.Weigh(itemId);
            if (w < 0) return;
            _lastWeight = w;
            _lastWeightItem = itemId;
            var it = _session.Db.Item(itemId);
            Log(_sim.Active, it.WeightMismatch ? $"Весы: {w} г при {it.CardWeight} г в карточке — расхождение {it.WeightDeviation:P0}" : $"Весы: {w} г — совпадает",
                it.WeightMismatch ? "bad" : null);
            if (it.WeightMismatch) _audio.Play(AudioSignals.Sound.Error);
            RefreshDesk();
            RefreshSide();
        }

        private void ToolCamera()
        {
            var cs = _sim.Active;
            if (cs == null) { ShowNotice("Нет открытого дела"); return; }
            if (_sim.CameraRecord())
            {
                Log(cs, $"Камера: состояние принесённого товара зафиксировано, {_sim.ClockText}", "found");
                RefreshCounter();
            }
        }

        private void ToolManager()
        {
            if (_sim.Active == null) { ShowNotice("Нет открытого дела"); return; }
            if (_sim.ManagerCallsLeft <= 0) { ShowNotice("Вызовы управляющей закончились"); return; }
            var hint = _sim.CallManager();
            if (hint == null) return;
            Log(_sim.Active, hint);
            ShowMessage("Управляющая", hint);
            RefreshDecisions();
        }

        private void OnItemStageClick()
        {
            if (_mode != ToolMode.Compare || _sim.Active == null) return;
            if (_compareField == null) { ShowNotice("Сначала кликните поле карточки справа (серийник, вес, фото)"); return; }
            var cs = _sim.Active;
            var it = _session.Db.Item(_selectedItem);
            if (_compareField == "weight")
            {
                ShowNotice("Вес на глаз не сверить — положите товар на весы (R)");
                return;
            }
            var res = _sim.Compare(it.Id, _compareField == "serial" ? "serial" : "look");
            if (res == false)
            {
                Log(cs, $"Сверка серийника: на товаре {it.ActualSerial} ≠ {it.CardSerial} ✗", "bad");
                _audio.Play(AudioSignals.Sound.Error);
            }
            else if (res == true) Log(cs, _compareField == "serial" ? $"Сверка серийника: совпало ✓" : "Сверка с фото: совпало ✓", "found");
            _compareField = null;
            RefreshDesk();
            RefreshSide();
        }

        // ---------------- drag на весы ----------------

        private VisualElement _ghost;

        private void SetupDragToScale()
        {
            _itemImage.RegisterCallback<PointerDownEvent>(e =>
            {
                if (_mode != ToolMode.None || _sim.Active == null) return;
                var ci = _sim.Active.Get(_selectedItem);
                if (ci.Status == ItemStatus.InWarehouse || ci.Status == ItemStatus.InFitting) return;
                _ghost = Ui.El("drag-ghost placeholder");
                var it = _session.Db.Item(ci.ItemId);
                Art.Apply(_ghost, it.Sprite, it.Name);
                _ghost.pickingMode = PickingMode.Ignore;
                Root.Add(_ghost);
                MoveGhost(e.position);
                _itemImage.CapturePointer(e.pointerId);
            });
            _itemImage.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (_ghost == null) return;
                MoveGhost(e.position);
                _scales.EnableInClassList("scales--drop", _scales.worldBound.Contains(e.position));
            });
            _itemImage.RegisterCallback<PointerUpEvent>(e =>
            {
                if (_ghost == null) return;
                _itemImage.ReleasePointer(e.pointerId);
                _ghost.RemoveFromHierarchy();
                _ghost = null;
                _scales.RemoveFromClassList("scales--drop");
                if (_scales.worldBound.Contains(e.position)) Weigh(_selectedItem);
            });
        }

        private void MoveGhost(Vector2 worldPos)
        {
            var p = Root.WorldToLocal(worldPos);
            _ghost.style.left = p.x - 70;
            _ghost.style.top = p.y - 50;
        }
    }
}

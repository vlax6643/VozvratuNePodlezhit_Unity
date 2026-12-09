using System.Collections.Generic;
using Polka.Core;
using Polka.Dialogue;
using UnityEngine.UIElements;

namespace Polka.UI
{
    /// <summary>Брифинг: Галина Петровна, реплики узла Galina_Briefing, цели смены.</summary>
    public sealed class BriefingScreen : IScreen
    {
        public VisualElement Root { get; }
        private readonly GameSession _session;
        private readonly Label _line, _progress;
        private readonly VisualElement _portrait;
        private readonly Button _next;
        private readonly List<YarnLine> _lines = new List<YarnLine>();
        private int _index;
        private string _emotion = "neutral";

        public BriefingScreen(GameSession session, System.Action onOpenShift)
        {
            _session = session;
            Root = Ui.Instantiate("UI/Briefing");
            _line = Root.Q<Label>("line");
            _progress = Root.Q<Label>("progress");
            _portrait = Root.Q("portrait");
            _next = Root.Q<Button>("btn-next");
            _next.clicked += Next;
            Root.Q<Button>("btn-open").clicked += onOpenShift;
            _line.RegisterCallback<ClickEvent>(_ => Next());
        }

        public void OnShow()
        {
            var goals = _session.Db.Shift.Goals;
            Root.Q<Label>("goal-rating").text = $"Рейтинг пункта ≥ {Ui.Rating(goals.Rating)} (сейчас 4,6 — среднее 20 последних отзывов)";
            Root.Q<Label>("goal-money").text = $"Деньги пункта ≥ {Ui.Money(goals.Money)} (+40 ₽ за выдачу, +20 ₽ за верный возврат или отказ)";

            // Собираем реплики узла; команды emotion меняют портрет
            _lines.Clear();
            var emotions = new List<string>();
            string current = "neutral";
            var runner = new YarnRunner(_session.Yarn, cmd => { if (cmd.Name == "emotion" && cmd.Args.Length > 0) current = cmd.Args[0]; });
            runner.Start("Galina_Briefing");
            while (runner.CurrentLine != null) { _lines.Add(runner.CurrentLine); emotions.Add(current); runner.Advance(); }
            _emotion = emotions.Count > 0 ? emotions[0] : "neutral";
            _index = 0;
            Show();
        }

        private void Next()
        {
            if (_index < _lines.Count - 1) { _index++; Show(); }
        }

        private void Show()
        {
            Art.Apply(_portrait, Art.Portrait("galina", _emotion), "Characters/galina_neutral.png\n(портрет наставницы)");
            if (_lines.Count == 0) { _line.text = "…"; return; }
            _line.text = _lines[_index].Text;
            _progress.text = $"{_index + 1} / {_lines.Count}";
            _next.SetEnabled(_index < _lines.Count - 1);
        }

        public void OnHide() { }
        public void Tick(float dt) { }
    }
}

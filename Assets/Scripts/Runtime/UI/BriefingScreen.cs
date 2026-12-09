using System.Collections.Generic;
using Polka.Core;
using Polka.Dialogue;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Polka.UI
{
    /// <summary>Брифинг: сцена у стойки, Галина Петровна говорит реплики узла Galina_Briefing; в конце — цели смены.</summary>
    public sealed class BriefingScreen : IScreen
    {
        public VisualElement Root { get; }
        private readonly GameSession _session;
        private readonly System.Action _onOpenShift;
        private readonly Label _line, _hint;
        private readonly VisualElement _portrait, _dots, _goals;
        private readonly Button _skip;
        private readonly List<YarnLine> _lines = new List<YarnLine>();
        private readonly List<string> _emotions = new List<string>();
        private int _index;

        private static readonly (string key, string what)[] Keys =
        {
            ("Q", "сканер"), ("W", "склад"), ("E", "лупа"), ("R", "весы"), ("T", "камера"), ("C", "сверка"),
            ("F", "справочник"), ("1–5", "решения"), ("M", "управляющая"), ("H", "наставница"), ("Z", "скорость"), ("Tab", "вкладки"),
        };

        public BriefingScreen(GameSession session, System.Action onOpenShift)
        {
            _session = session;
            _onOpenShift = onOpenShift;
            Root = Ui.Instantiate("UI/Briefing");
            _line = Root.Q<Label>("line");
            _hint = Root.Q<Label>("hint");
            _portrait = Root.Q("portrait");
            _dots = Root.Q("dots");
            _goals = Root.Q("goals");
            _skip = Root.Q<Button>("btn-skip");
            _skip.clicked += () => { _index = _lines.Count - 1; Show(); };
            Root.Q<Button>("btn-open").clicked += onOpenShift;
            Root.Q("bubble").RegisterCallback<ClickEvent>(e => { if (!(e.target is Button)) Next(); });

            var keys = Root.Q("keys");
            foreach (var (key, what) in Keys)
            {
                var k = Ui.El("briefing__key");
                k.Add(Ui.Text(key, "briefing__keycap"));
                k.Add(Ui.Text(what, "caption"));
                keys.Add(k);
            }
        }

        public void OnShow()
        {
            Art.Apply(Root.Q("bg"), "Backgrounds/counter_bg");
            var goals = _session.Db.Shift.Goals;
            Root.Q<Label>("goal-rating").text = $"Рейтинг ≥ {Ui.Rating(goals.Rating)}";
            Root.Q<Label>("goal-rating-sub").text = "сейчас 4,6 — среднее 20 последних отзывов";
            Root.Q<Label>("goal-money").text = $"Деньги ≥ {Ui.Money(goals.Money)}";
            Root.Q<Label>("goal-money-sub").text = "+40 ₽ за выдачу, +20 ₽ за верный возврат или отказ";

            // Собираем реплики узла; команды emotion меняют портрет
            _lines.Clear();
            _emotions.Clear();
            string current = "neutral";
            var runner = new YarnRunner(_session.Yarn, cmd => { if (cmd.Name == "emotion" && cmd.Args.Length > 0) current = cmd.Args[0]; });
            runner.Start("Galina_Briefing");
            for (int i = 0; i < 50 && runner.CurrentLine != null; i++) { _lines.Add(runner.CurrentLine); _emotions.Add(current); runner.Advance(); }

            _dots.Clear();
            for (int i = 0; i < _lines.Count; i++) _dots.Add(Ui.El("briefing__dot"));
            _index = 0;
            Show();
        }

        private bool AtEnd => _index >= _lines.Count - 1;

        private void Next()
        {
            if (!AtEnd) { _index++; Show(); }
        }

        private void Show()
        {
            var emotion = _index < _emotions.Count ? _emotions[_index] : "neutral";
            Art.Apply(_portrait, Art.Portrait("galina", emotion), "Characters/galina_neutral.png\n(портрет наставницы)");
            _line.text = _lines.Count == 0 ? "…" : _lines[_index].Text;
            for (int i = 0; i < _dots.childCount; i++) _dots[i].EnableInClassList("briefing__dot--on", i == _index);
            Ui.Show(_hint, !AtEnd);
            Ui.Show(_skip, !AtEnd);
            Ui.Show(_goals, AtEnd);
        }

        public void OnHide() { }

        public void Tick(float dt)
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)
            {
                if (AtEnd) _onOpenShift();
                else Next();
            }
            else if (kb.escapeKey.wasPressedThisFrame && !AtEnd) { _index = _lines.Count - 1; Show(); }
        }
    }
}

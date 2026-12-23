using System;
using System.IO;
using System.Linq;
using Polka.Core;
using Polka.Logging;
using Polka.Model;
using Polka.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Polka.UI
{
    /// <summary>Разбор смены: итоги, ошибки с пунктом и ценой, комментарий наставницы, 5 навыков, CSV-лог.</summary>
    public sealed class DebriefScreen : IScreen
    {
        public VisualElement Root { get; }
        private readonly GameSession _session;
        private readonly VisualElement _zoom;

        public DebriefScreen(GameSession session, Action onRetry, Action onMenu)
        {
            _session = session;
            Root = Ui.Instantiate("UI/Debrief");
            _zoom = Root.Q("zoom");
            Root.Q<Button>("btn-retry").clicked += onRetry;
            Root.Q<Button>("btn-menu").clicked += onMenu;
            Root.Q<Button>("zoom-close").clicked += () => Ui.Show(_zoom, false);
        }

        public void OnShow()
        {
            var sim = _session.Sim;
            var db = _session.Db;
            Ui.Show(_zoom, false);
            Root.Q<Label>("subtitle").text = $"{db.Shift.Title} · {_session.PlayerName} · {DateTime.Now:dd.MM.yyyy HH:mm}";

            var verdict = Root.Q<Label>("verdict");
            bool ok = sim.GoalsMet;
            verdict.text = ok ? "✓ Смена засчитана" : "✗ Смена не засчитана — можно переиграть";
            verdict.EnableInClassList("debrief__verdict--ok", ok);
            verdict.EnableInClassList("debrief__verdict--fail", !ok);

            // итоги
            var stats = Root.Q("stats");
            stats.Clear();
            Stat(stats, "Деньги пункта", Ui.Money(sim.Economy.Money),
                $"выручка {Ui.Money(sim.Economy.Income)} · потери {Ui.Money(sim.Economy.Losses)} · цель ≥ {Ui.Money(db.Shift.Goals.Money)} {(sim.Economy.Money >= db.Shift.Goals.Money ? "✓" : "✗")}");
            Stat(stats, "Рейтинг", "★ " + Ui.Rating(sim.Rating.Rating),
                $"цель ≥ {Ui.Rating(db.Shift.Goals.Rating)} {(sim.Rating.Rating >= db.Shift.Goals.Rating - 1e-4f ? "✓" : "✗")} · жалоб: {sim.Rating.Complaints}");
            Stat(stats, "Клиенты", $"{sim.Served} / {sim.TotalClients}", $"обслужено · ушли из очереди: {sim.LeftCount}");

            // ошибки
            var list = Root.Q<ScrollView>("mistakes");
            list.Clear();
            var all = sim.Results.OrderBy(r => r.Case.ArriveMinute)
                .SelectMany(r => r.Mistakes.Select(m => (r, m))).ToList();
            Root.Q<Label>("mistakes-title").text = all.Count == 0 ? "Ошибок нет" : $"Ошибки смены: {all.Count}";
            if (all.Count == 0) list.Add(Ui.Text("Все дела закрыты верно. Так держать!", "body ok-text"));
            foreach (var (r, m) in all)
            {
                var def = db.Mistake(m.Code);
                var row = Ui.El("mistake-row");
                row.Add(Ui.Text("!", "mistake-row__icon"));
                var main = Ui.El("mistake-row__main");
                main.Add(Ui.Text($"{r.Case.Client.Name} · {def.Title}", "body bold"));
                string did = r.Decision == Decision.None ? "не дождался обслуживания"
                    : $"сделано: «{DecisionText.Title(r.Decision)}»" + (string.IsNullOrEmpty(r.Rule) ? "" : $", п. {r.Rule}");
                // решение и пункт верны, ошибка в другом (не хватило проверки, лишний звонок) — не пишем «нужно: то же самое»
                bool decisionRight = r.Decision == r.Expected.Decision &&
                                     (!DecisionText.NeedsRule(r.Decision) || r.Expected.Rules.Contains(r.Rule));
                main.Add(Ui.Text(decisionRight ? $"Решение верное: «{r.Expected.Describe()}». Ошибка — в том, как к нему пришли."
                    : $"{did} → нужно: «{r.Expected.Describe()}»", "caption"));
                var ruleText = db.Rule(r.Expected.MainRule)?.Text;
                if (!string.IsNullOrEmpty(ruleText))
                    main.Add(Ui.Text((DecisionText.NeedsRule(r.Expected.Decision) ? "Пункт" : "Почему: регламент, п.") + $" {r.Expected.MainRule}: {ruleText}", "caption"));
                // Г.3: какой признак был и каким инструментом его можно было найти
                var keyItem = r.Expected.ItemId != null ? db.Item(r.Expected.ItemId) : null;
                if (keyItem != null)
                    foreach (var f in keyItem.Features.Where(f => f.IsRelevant))
                    {
                        bool found = r.Case.Found(keyItem.Id, f.Id);
                        main.Add(Ui.Text($"{(found ? "✓" : "✗")} {f.Label ?? f.Id} — {FeatureText.Tool(f.Reveal)}{(found ? ", найдено" : ", не найдено")}",
                            "caption " + (found ? "ok-text" : "error-text")));
                    }
                if (!string.IsNullOrEmpty(m.Comment)) main.Add(Ui.Text(m.Comment, "caption"));
                row.Add(main);
                row.Add(Ui.Text(m.Money == 0 ? (def.Half ? "½ ошибки" : "0 ₽") : Ui.Money(m.Money), "mistake-row__price"));
                var rr = r; var mm = m;
                row.RegisterCallback<ClickEvent>(_ => ShowZoom(rr, mm));
                list.Add(row);
            }

            // отзывы: из чего сложился рейтинг
            list.Add(Ui.Text("Отзывы клиентов", "body bold"));
            foreach (var r in sim.Results.OrderBy(r => r.Case.ArriveMinute))
                list.Add(Ui.Text($"★ {r.Review} · {r.Case.Client.Name}: {ShiftScreen.ReviewReason(r)}",
                    "caption" + (r.Review >= 5 ? " ok-text" : r.Review <= 3 ? " error-text" : "")));

            // наставница
            Art.Apply(Root.Q("mentor-portrait"), Art.Portrait("galina", all.Count == 0 ? "happy" : "neutral"), "galina");
            var worst = all.OrderBy(x => x.m.Money).ThenByDescending(x => db.Mistake(x.m.Code).RatingDelta == 0 ? 0 : 1).Select(x => x.m).FirstOrDefault();
            string code = worst?.Code ?? "NONE";
            Root.Q<Label>("mentor-text").text = db.MentorComments.TryGetValue(code, out var mc)
                ? string.Join(" ", mc.Lines) : "Смена позади. Посмотрим на ошибки вместе.";

            // навыки
            var skills = Root.Q("skills");
            skills.Clear();
            foreach (var s in SkillScorer.All)
            {
                int v = sim.Skills.Value(s);
                var box = Ui.El("skill");
                var head = Ui.El("skill__head");
                head.Add(Ui.Text(DecisionText.SkillTitle(s), "body bold"));
                head.Add(Ui.Text(v < 0 ? "— · нет данных" : $"{v} · {SkillScorer.Level(v)}", "caption"));
                box.Add(head);
                var bar = Ui.El("bar");
                var fill = Ui.El("bar__fill");
                fill.style.width = Length.Percent(Mathf.Max(0, v));
                fill.EnableInClassList("bar__fill--ok", v >= 80);
                fill.EnableInClassList("bar__fill--low", v >= 0 && v < 60);
                bar.Add(fill);
                box.Add(bar);
                skills.Add(box);
            }

            WriteCsv();
        }

        private void WriteCsv()
        {
            var label = Root.Q<Label>("csv");
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "logs");
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, CsvLogger.FileName(_session.PlayerName, DateTime.Now));
                File.WriteAllText(path, CsvLogger.Build(_session.PlayerName, _session.Sim), new System.Text.UTF8Encoding(true));
                _session.LastCsvPath = path;
                label.text = "CSV-лог решений: " + path;
            }
            catch (Exception e)
            {
                label.text = "Не удалось записать CSV: " + e.Message;
                Debug.LogError("[Polka] CSV: " + e);
            }
        }

        private static void Stat(VisualElement host, string title, string value, string sub)
        {
            var c = Ui.El("card stat");
            c.Add(Ui.Text(title, "caption bold"));
            c.Add(Ui.Text(value, "stat__value"));
            c.Add(Ui.Text(sub, "caption"));
            host.Add(c);
        }

        private void ShowZoom(CaseResult r, MistakeRecord m)
        {
            var db = _session.Db;
            Ui.Show(_zoom, true);
            var item = m.ItemId != null ? db.Item(m.ItemId) : null;
            Root.Q<Label>("zoom-title").text = $"{r.Case.Client.Name}: {db.Mistake(m.Code).Title}";
            var img = Root.Q("zoom-image");
            img.Clear();
            Art.Apply(img, item?.Sprite, item != null ? $"{item.Name}\n{item.Sprite}.png" : "—");
            var f = item != null && m.FeatureId != null ? item.FindFeature(m.FeatureId) : null;
            if (f?.Zone != null && f.Zone.Length == 4)
            {
                var rect = new Rect(f.Zone[0], f.Zone[1], f.Zone[2], f.Zone[3]);
                img.Add(FeatureDrawing.Create(f.Id, rect));
                var mark = Ui.El("feature-mark feature-mark--hover");
                mark.style.left = rect.x; mark.style.top = rect.y; mark.style.width = rect.width; mark.style.height = rect.height;
                img.Add(mark);
            }
            string feat = f != null ? $"Признак: {f.Label ?? f.Id}. " : "";
            Root.Q<Label>("zoom-text").text = feat + (m.Comment ?? "");
        }

        public void OnHide() { }
        public void Tick(float dt) { }
    }
}

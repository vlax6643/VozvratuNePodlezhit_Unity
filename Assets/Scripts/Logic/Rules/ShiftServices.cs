using System.Collections.Generic;
using System.Linq;
using Polka.Model;

namespace Polka.Rules
{
    /// <summary>Деньги пункта за смену: доход и потери.</summary>
    public sealed class EconomyService
    {
        public int Income { get; private set; }
        public int Losses { get; private set; }   // ≤ 0
        public int Money => Income + Losses;

        public void Apply(CaseResult r)
        {
            Income += r.Income;
            Losses += r.Losses;
        }
    }

    /// <summary>Рейтинг пункта: среднее последних 20 отзывов.</summary>
    public sealed class RatingService
    {
        public const int Window = 20;
        private readonly List<int> _reviews;
        public int Complaints { get; private set; }

        public RatingService(IEnumerable<int> history) { _reviews = new List<int>(history); }

        public float Rating =>
            _reviews.Count == 0 ? 5f : (float)_reviews.Skip(System.Math.Max(0, _reviews.Count - Window)).Average();

        public IReadOnlyList<int> Reviews => _reviews;

        public void Add(int review, bool complaint = false)
        {
            _reviews.Add(System.Math.Max(1, System.Math.Min(5, review)));
            if (complaint) Complaints++;
        }

        public void Apply(CaseResult r) => Add(r.Review, r.Complaint);
    }

    /// <summary>Профиль навыков: верные / все события навыка × 100. WRONG_REASON = 0,5.</summary>
    public sealed class SkillScorer
    {
        private readonly Dictionary<Skill, (float correct, int total)> _acc = new Dictionary<Skill, (float, int)>();
        public static readonly Skill[] All =
            { Skill.Attention, Skill.Regulation, Skill.Speed, Skill.Steadiness, Skill.Independence };

        public void Add(SkillEvent e)
        {
            _acc.TryGetValue(e.Skill, out var v);
            _acc[e.Skill] = (v.correct + e.Correct, v.total + 1);
        }

        public void Apply(CaseResult r) { foreach (var e in r.SkillEvents) Add(e); }

        public int Events(Skill s) => _acc.TryGetValue(s, out var v) ? v.total : 0;

        /// <summary>0..100; -1 — событий не было.</summary>
        public int Value(Skill s)
        {
            if (!_acc.TryGetValue(s, out var v) || v.total == 0) return -1;
            return (int)System.Math.Round(v.correct / v.total * 100f);
        }

        public static string Level(int value) =>
            value < 0 ? "нет данных" : value >= 80 ? "готов" : value >= 60 ? "с наставником" : "нужна тренировка";
    }
}

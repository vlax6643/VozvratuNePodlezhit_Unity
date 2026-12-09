using System.Globalization;
using System.Linq;
using System.Text;
using Polka.Model;
using Polka.Rules;
using Polka.Sim;

namespace Polka.Logging
{
    /// <summary>CSV-лог решений (раздел 7.3): строка на дело + итоговая строка.</summary>
    public static class CsvLogger
    {
        public const string Header =
            "player,client_id,case_type,arrive,closed,decision,rule,expected_decision,expected_rule,correct," +
            "mistake_code,money_delta,review,found_features,inspected_before_fitting,used_manager,pressure_triggered";

        public static string Build(string player, ShiftSimulation sim)
        {
            var sb = new StringBuilder();
            sb.AppendLine(Header);
            foreach (var r in sim.Results.OrderBy(r => r.Case.ArriveMinute))
                sb.AppendLine(Row(player, r));

            var inv = CultureInfo.InvariantCulture;
            sb.AppendLine();
            sb.AppendLine("player,money,rating,served,left,goals_met,attention,regulation,speed,steadiness,independence");
            sb.AppendLine(string.Join(",",
                Esc(player),
                sim.Economy.Money.ToString(inv),
                sim.Rating.Rating.ToString("0.00", inv),
                sim.Served.ToString(inv),
                sim.LeftCount.ToString(inv),
                sim.GoalsMet ? "1" : "0",
                Skill(sim, Model.Skill.Attention), Skill(sim, Model.Skill.Regulation), Skill(sim, Model.Skill.Speed),
                Skill(sim, Model.Skill.Steadiness), Skill(sim, Model.Skill.Independence)));
            return sb.ToString();
        }

        private static string Skill(ShiftSimulation sim, Skill s)
        {
            int v = sim.Skills.Value(s);
            return v < 0 ? "" : v.ToString(CultureInfo.InvariantCulture);
        }

        public static string Row(string player, CaseResult r)
        {
            var cs = r.Case;
            var inv = CultureInfo.InvariantCulture;
            string correct = r.Correctness >= 1f ? "1" : r.Correctness > 0f ? "0.5" : "0";
            bool inspectedBeforeFitting = cs.Flags.Contains("inspected_before_fitting") ||
                                          cs.Items.Any(i => i.WasInFitting && !i.FittedUninspected);
            return string.Join(",",
                Esc(player),
                cs.Client.Id,
                cs.Client.Kind == CaseKind.Pickup ? "pickup" : "return",
                TimeUtil.Format(cs.ArriveMinute),
                TimeUtil.Format(cs.ClosedMinute),
                cs.Left ? "left" : DecisionText.Code(r.Decision),
                Esc(r.Rule),
                DecisionText.Code(r.Expected.Decision),
                Esc(r.Expected.MainRule),
                correct,
                Esc(r.MistakeCodesJoined),
                r.MoneyDelta.ToString(inv),
                r.Review.ToString(inv),
                Esc(string.Join(";", cs.FoundFeatures.OrderBy(x => x))),
                inspectedBeforeFitting ? "1" : "0",
                cs.UsedManager ? "1" : "0",
                cs.PressureTriggered ? "1" : "0");
        }

        public static string Esc(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.IndexOfAny(new[] { ',', '"', '\n', ';' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
        }

        public static string FileName(string player, System.DateTime now)
        {
            var safe = new string((string.IsNullOrWhiteSpace(player) ? "player" : player)
                .Select(ch => char.IsLetterOrDigit(ch) ? ch : '_').ToArray());
            return $"{safe}_{now:yyyy-MM-dd_HH-mm-ss}.csv";
        }
    }
}

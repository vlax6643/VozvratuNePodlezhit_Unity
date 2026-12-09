using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Polka.Model
{
    public static class MistakeCodes
    {
        public const string SwapAccepted = "SWAP_ACCEPTED";
        public const string NonReturnAccepted = "NONRETURN_ACCEPTED";
        public const string ViolationAccepted = "VIOLATION_ACCEPTED";
        public const string DefectAfterFittingAccepted = "DEFECT_AFTER_FITTING_ACCEPTED";
        public const string WrongOrder = "WRONG_ORDER";
        public const string DefectMissed = "DEFECT_MISSED";
        public const string UnjustifiedRefusal = "UNJUSTIFIED_REFUSAL";
        public const string WrongReason = "WRONG_REASON";
        public const string GaveIn = "GAVE_IN";
        public const string ClientLeft = "CLIENT_LEFT";
        public const string NeedlessManager = "NEEDLESS_MANAGER";
    }

    /// <summary>Описание ошибки из mistakes.json.</summary>
    public sealed class MistakeDef
    {
        [JsonProperty("code")] public string Code;
        [JsonProperty("title")] public string Title;
        /// <summary>Число, либо особые строки "-price" и "-price-1000".</summary>
        [JsonProperty("money")] public JToken MoneyRaw;
        [JsonProperty("ratingDelta")] public int RatingDelta;
        [JsonProperty("complaint")] public bool Complaint;
        [JsonProperty("skill")] public string SkillRaw;
        [JsonProperty("half")] public bool Half;

        /// <summary>Денежное последствие с учётом цены товара (отрицательное = потеря).</summary>
        public int MoneyFor(int itemPrice)
        {
            if (MoneyRaw == null) return 0;
            if (MoneyRaw.Type == JTokenType.Integer) return MoneyRaw.Value<int>();
            var s = MoneyRaw.Value<string>();
            return s switch
            {
                "-price" => -itemPrice,
                "-price-1000" => -itemPrice - 1000,
                _ => int.TryParse(s, out var v) ? v : 0
            };
        }

        public Skill Skill => SkillRaw switch
        {
            "attention" => Skill.Attention,
            "speed" => Skill.Speed,
            "steadiness" => Skill.Steadiness,
            "independence" => Skill.Independence,
            _ => Skill.Regulation
        };
    }

    /// <summary>Ошибка, совершённая в конкретном деле.</summary>
    public sealed class MistakeRecord
    {
        public string Code;
        public int Money;
        public string ItemId;      // товар, к которому относится ошибка (для разбора)
        public string FeatureId;   // пропущенный признак (для подсветки в разборе)
        public string Comment;     // «что нужно было»

        public override string ToString() => $"{Code} ({Money} ₽)";
    }

    public sealed class MentorComment
    {
        [JsonProperty("code")] public string Code;
        [JsonProperty("lines")] public string[] Lines;
    }
}

namespace Polka.Model
{
    /// <summary>Кнопки панели решений (клавиши 1…5).</summary>
    public enum Decision
    {
        None = 0,
        Give = 1,            // Выдать
        PartialRefusal = 2,  // Частичный отказ
        AcceptReturn = 3,    // Принять возврат
        DefectReturn = 4,    // Возврат: брак (нужен пункт)
        Refuse = 5           // Отказать (нужен пункт)
    }

    public enum CaseKind { Pickup, Return }

    public enum ClientType { Normal, Hurried }

    /// <summary>Статус позиции в деле (значок + текст, не только цвет).</summary>
    public enum ItemStatus
    {
        InWarehouse,     // на складе
        AtCounter,       // выдан на проверку (отсканирован)
        InFitting,       // в примерочной
        ReturnedFromFitting, // вернулся из примерочной
        Done
    }

    public enum Skill { Attention, Regulation, Speed, Steadiness, Independence }

    public static class DecisionText
    {
        public static string Title(Decision d) => d switch
        {
            Decision.Give => "Выдать",
            Decision.PartialRefusal => "Частичный отказ",
            Decision.AcceptReturn => "Принять возврат",
            Decision.DefectReturn => "Возврат: брак",
            Decision.Refuse => "Отказать",
            _ => "—"
        };

        public static bool NeedsRule(Decision d) => d == Decision.DefectReturn || d == Decision.Refuse;

        public static string Code(Decision d) => d switch
        {
            Decision.Give => "give",
            Decision.PartialRefusal => "partial_refusal",
            Decision.AcceptReturn => "accept_return",
            Decision.DefectReturn => "defect_return",
            Decision.Refuse => "refuse",
            _ => "none"
        };

        public static Decision Parse(string code) => code switch
        {
            "give" => Decision.Give,
            "partial_refusal" => Decision.PartialRefusal,
            "accept_return" => Decision.AcceptReturn,
            "defect_return" => Decision.DefectReturn,
            "refuse" => Decision.Refuse,
            _ => Decision.None
        };

        public static string SkillTitle(Skill s) => s switch
        {
            Skill.Attention => "Внимание",
            Skill.Regulation => "Регламент",
            Skill.Speed => "Скорость",
            Skill.Steadiness => "Устойчивость",
            Skill.Independence => "Самостоятельность",
            _ => s.ToString()
        };
    }
}

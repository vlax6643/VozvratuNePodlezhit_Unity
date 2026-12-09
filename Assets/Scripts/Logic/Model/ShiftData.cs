using System.Collections.Generic;
using Newtonsoft.Json;

namespace Polka.Model
{
    public sealed class FittingData
    {
        [JsonProperty("item")] public string Item;
        /// <summary>partial_refusal — вернул без брака; defect_claim — вернулся с претензией на брак; keep — оставил.</summary>
        [JsonProperty("outcome")] public string Outcome;
        [JsonProperty("durationSec")] public float DurationSec = 25f;
        /// <summary>Узел Yarn при возвращении из примерочной.</summary>
        [JsonProperty("backNode")] public string BackNode;
    }

    public sealed class ExpectedData
    {
        [JsonProperty("decision")] public string Decision;
        [JsonProperty("rule")] public string Rule;
        [JsonProperty("returnedItem")] public string ReturnedItem;
        [JsonProperty("branch")] public string Branch;
    }

    public sealed class ClientData
    {
        [JsonProperty("id")] public string Id;
        [JsonProperty("name")] public string Name;
        /// <summary>"m" / "f" — для согласования глаголов в уведомлениях.</summary>
        [JsonProperty("gender")] public string Gender = "f";
        [JsonProperty("arrive")] public string Arrive;
        [JsonProperty("type")] public string TypeRaw = "normal";
        [JsonProperty("honest")] public bool Honest = true;
        [JsonProperty("case")] public string CaseRaw = "pickup";
        [JsonProperty("items")] public List<string> Items = new List<string>();
        [JsonProperty("decoys")] public List<string> Decoys = new List<string>();
        [JsonProperty("cell")] public int? Cell;
        /// <summary>Узел Yarn при открытии дела (скан QR клиента / подход к стойке).</summary>
        [JsonProperty("yarnNode")] public string YarnNode;
        // DECISION: узел, который запускается, когда все товары заказа на стойке
        // (для клиентов с примеркой: им нужен товар в руках, чтобы уйти мерить).
        [JsonProperty("counterNode")] public string CounterNode;
        [JsonProperty("fitting")] public FittingData Fitting;
        /// <summary>Спорное дело — для навыка «Самостоятельность» (вызов управляющей не ошибка).</summary>
        [JsonProperty("disputed")] public bool Disputed;
        /// <summary>Сколько дней назад получен товар (для возвратов).</summary>
        [JsonProperty("daysSinceReceived")] public int DaysSinceReceived;
        /// <summary>Ожидаемое решение по ветке по умолчанию (для документации и тестов).</summary>
        [JsonProperty("expected")] public List<ExpectedData> Expected = new List<ExpectedData>();

        [JsonIgnore] public ClientType Type => TypeRaw == "hurried" ? ClientType.Hurried : ClientType.Normal;
        [JsonIgnore] public CaseKind Kind => CaseRaw == "return" ? CaseKind.Return : CaseKind.Pickup;
        [JsonIgnore] public int ArriveMinute => TimeUtil.Parse(Arrive);
    }

    public sealed class GoalsData
    {
        [JsonProperty("rating")] public float Rating = 4.3f;
        [JsonProperty("money")] public int Money;
    }

    public sealed class PhaseData
    {
        [JsonProperty("name")] public string Name;
        [JsonProperty("from")] public string From;
        [JsonProperty("patienceSec")] public float PatienceSec;
    }

    public sealed class ShiftData
    {
        [JsonProperty("id")] public string Id;
        [JsonProperty("title")] public string Title;
        [JsonProperty("start")] public string Start = "10:00";
        [JsonProperty("end")] public string End = "20:00";
        [JsonProperty("maxOpenCases")] public int MaxOpenCases = 2;
        [JsonProperty("managerCalls")] public int ManagerCalls = 2;
        [JsonProperty("goals")] public GoalsData Goals = new GoalsData();
        [JsonProperty("ratingHistory")] public List<int> RatingHistory = new List<int>();
        [JsonProperty("phases")] public List<PhaseData> Phases = new List<PhaseData>();
        [JsonProperty("hurriedPatienceFactor")] public float HurriedPatienceFactor = 0.5f;
        [JsonProperty("clients")] public List<ClientData> Clients = new List<ClientData>();

        [JsonIgnore] public int StartMinute => TimeUtil.Parse(Start);
        [JsonIgnore] public int EndMinute => TimeUtil.Parse(End);

        /// <summary>Базовое терпение (реальные секунды) для клиента, пришедшего в указанную минуту.</summary>
        public float PatienceAt(int minute, ClientType type)
        {
            float p = 120f;
            foreach (var ph in Phases)
                if (minute >= TimeUtil.Parse(ph.From)) p = ph.PatienceSec;
            return type == ClientType.Hurried ? p * HurriedPatienceFactor : p;
        }
    }

    public static class TimeUtil
    {
        public static int Parse(string hhmm)
        {
            if (string.IsNullOrEmpty(hhmm)) return 0;
            var parts = hhmm.Split(':');
            return int.Parse(parts[0]) * 60 + int.Parse(parts[1]);
        }

        public static string Format(float minutes)
        {
            int m = (int)minutes;
            return $"{m / 60:00}:{m % 60:00}";
        }
    }
}

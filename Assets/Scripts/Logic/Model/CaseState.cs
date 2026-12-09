using System.Collections.Generic;
using System.Linq;

namespace Polka.Model
{
    /// <summary>Позиция в деле.</summary>
    public sealed class CaseItem
    {
        public string ItemId;
        public ItemStatus Status;
        /// <summary>Игровая минута осмотра в кадре; null — не осмотрен.</summary>
        public float? InspectedAt;
        /// <summary>Ушёл в примерочную без осмотра в кадре — брак по 5.1 оформить нельзя до конца дела.</summary>
        public bool FittedUninspected;
        public bool WasInFitting;
        /// <summary>Повторный скан/осмотр после примерки (для частичного отказа по 2.1).</summary>
        public bool RecheckedAfterFitting;
        /// <summary>Пакет отсканирован (со склада или пакет возврата у стойки).</summary>
        public bool Scanned;

        public string StatusText(System.Func<float, string> fmt) =>
            FittedUninspected ? "был в примерочной · без осмотра в кадре"
            : WasInFitting ? (InspectedAt.HasValue ? $"осмотрен в кадре {fmt(InspectedAt.Value)} · был в примерочной" : "был в примерочной")
            : InspectedAt.HasValue ? $"осмотрен в кадре {fmt(InspectedAt.Value)}"
            : Status == ItemStatus.InWarehouse ? "на складе"
            : Scanned ? "выдан на проверку · не осмотрен"
            : "не осмотрен";
    }

    /// <summary>
    /// Состояние одного дела (клиента). Чистые данные: заполняются игровым кодом,
    /// читаются DecisionEvaluator и CSV-логом.
    /// </summary>
    public sealed class CaseState
    {
        public ClientData Client;
        public readonly List<CaseItem> Items = new List<CaseItem>();

        /// <summary>Найденные признаки: (itemId, featureId).</summary>
        public readonly HashSet<string> FoundFeatures = new HashSet<string>();
        public readonly HashSet<string> Flags = new HashSet<string>();

        public float ArriveMinute;      // игровая минута прихода
        public float OpenedMinute;      // когда открыто дело (скан QR)
        public float ClosedMinute;
        public float PatienceTotal;     // реальные секунды
        public float WaitedSec;         // израсходованное терпение, реальные секунды (без примерочной)

        public bool PressureTriggered;
        public bool PressureBeforeDecision;
        public bool UsedManager;
        public bool Explained;
        public bool Left;               // ушёл из очереди
        public bool ClaimedDefectAfterFitting; // вернулся из примерочной с претензией на брак
        public int CorrectBagScans;     // для навыка «Внимание»
        public int WrongBagScans;

        public CaseItem Get(string itemId) => Items.First(i => i.ItemId == itemId);

        public static string Key(string itemId, string featureId) => itemId + "/" + featureId;

        public bool Found(string itemId, string featureId) => FoundFeatures.Contains(Key(itemId, featureId));

        public bool AllScanned => Items.All(i => i.Scanned);

        public bool AnyFittingHappened => Items.Any(i => i.WasInFitting);

        public float PatienceFraction => PatienceTotal <= 0 ? 1f : 1f - WaitedSec / PatienceTotal;

        public bool WaitedOverHalf => WaitedSec > PatienceTotal * 0.5f;

        public static CaseState Create(ClientData client, float patience)
        {
            var cs = new CaseState { Client = client, ArriveMinute = client.ArriveMinute, PatienceTotal = patience };
            foreach (var id in client.Items)
                cs.Items.Add(new CaseItem
                {
                    ItemId = id,
                    Status = client.Kind == CaseKind.Pickup ? ItemStatus.InWarehouse : ItemStatus.AtCounter
                });
            return cs;
        }
    }
}

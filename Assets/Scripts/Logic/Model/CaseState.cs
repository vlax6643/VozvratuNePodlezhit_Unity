using System.Collections.Generic;
using System.Linq;

namespace Polka.Model
{
    /// <summary>
    /// Позиция в деле. При выдаче товар осматривает клиент, а не сотрудник (регламент 2.3):
    /// статус «вскрыт у стойки / вне камер» ставится автоматически по тому, где клиент вскрыл товар.
    /// </summary>
    public sealed class CaseItem
    {
        public string ItemId;
        public ItemStatus Status;
        /// <summary>Игровая минута, когда клиент вскрыл товар у стойки (в кадре); null — не вскрыт у стойки.</summary>
        public float? OpenedAt;
        /// <summary>Клиент унёс товар в примерочную невскрытым и вскрыл там — брак по нему на пункте не оформляется (5.2).</summary>
        public bool OpenedOffCamera;
        public bool WasInFitting;
        /// <summary>После примерки пакет позиции отсканирован и товар осмотрен повторно у стойки (2.5).</summary>
        public bool RecheckedAfterFitting;
        /// <summary>Пакет отсканирован (со склада или пакет возврата у стойки).</summary>
        public bool Scanned;

        public bool OpenedAtCounter => OpenedAt.HasValue;

        /// <summary>Статус для выдачи (А.3) и возврата: всегда текстом, не только цветом.</summary>
        public string StatusText(System.Func<float, string> fmt, bool pickup)
        {
            if (!pickup) return Scanned ? "пакет возврата отсканирован" : "принесён клиентом · пакет не отсканирован";
            if (Status == ItemStatus.InWarehouse) return "на складе";
            if (Status == ItemStatus.InFitting) return OpenedOffCamera ? "в примерочной · невскрытым" : "в примерочной";
            if (OpenedOffCamera) return "вскрыт вне камер" + (RecheckedAfterFitting ? " · повторный скан ✓" : "");
            if (WasInFitting) return "был в примерочной" + (RecheckedAfterFitting ? " · повторный скан ✓" : " · нужен повторный скан (2.5)");
            if (OpenedAt.HasValue) return $"вскрыт у стойки {fmt(OpenedAt.Value)}";
            return Scanned ? "выдан на проверку · не вскрыт" : "не вскрыт";
        }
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
        /// <summary>Клиент вскрыл товар у стойки и сразу заявил брак (флаг Yarn defect_claimed_at_counter).</summary>
        public bool DefectClaimedAtCounter;
        /// <summary>Вернулся из примерочной с претензией на брак.</summary>
        public bool ClaimedDefectAfterFitting;
        /// <summary>Событие DEFECT_MISSED: товар с браком ушёл в примерочную невскрытым (игрок не предложил вскрыть у стойки, 2.4).</summary>
        public bool DefectMissed;
        public int CorrectBagScans;     // для навыка «Внимание»
        public int WrongBagScans;

        // Проверки при возврате (для GAVE_IN, таблица А.5)
        public bool CameraRecorded;     // T: состояние принесённого товара зафиксировано
        public bool LoupeUsed;
        public bool Weighed;
        public bool SerialCompared;

        public CaseItem Get(string itemId) => Items.First(i => i.ItemId == itemId);

        public static string Key(string itemId, string featureId) => itemId + "/" + featureId;

        public bool Found(string itemId, string featureId) => FoundFeatures.Contains(Key(itemId, featureId));

        public bool AllScanned => Items.All(i => i.Scanned);

        public bool AnyFittingHappened => Items.Any(i => i.WasInFitting);

        public bool IsPickup => Client.Kind == CaseKind.Pickup;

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

using System.Collections.Generic;
using Newtonsoft.Json;

namespace Polka.Model
{
    /// <summary>Способ, которым раскрывается признак на товаре.</summary>
    public enum RevealKind
    {
        Visible,  // виден сразу
        Loupe,    // только в режиме лупы, наведением на зону
        Scale,    // только при взвешивании
        Compare,  // только в режиме сверки (серийник)
        Claim,    // заявляет клиент репликой (брак); подсвечивается сам, инструмент не нужен
        Decoy     // служебная метка «чужой пакет»
    }

    public sealed class Feature
    {
        [JsonProperty("id")] public string Id;
        [JsonProperty("reveal")] public string RevealRaw;
        [JsonProperty("overlay")] public string Overlay;
        /// <summary>Прямоугольник зоны в координатах картинки 700×500: x, y, w, h.</summary>
        [JsonProperty("zone")] public int[] Zone;
        [JsonProperty("label")] public string Label;
        /// <summary>Брак (повод для «Возврат: брак» при осмотре в кадре).</summary>
        [JsonProperty("defect")] public bool Defect;
        /// <summary>Пункты регламента, по которым признак — основание отказа (первый — основной).</summary>
        [JsonProperty("rules")] public List<string> Rules = new List<string>();
        /// <summary>Тип нарушения: swap / violation (для кода ошибки при приёме).</summary>
        [JsonProperty("kind")] public string Kind;

        [JsonIgnore] public bool IsHidden => Reveal == RevealKind.Loupe || Reveal == RevealKind.Scale || Reveal == RevealKind.Compare;
        [JsonIgnore] public bool IsRelevant => Defect || Rules.Count > 0;

        [JsonIgnore]
        public RevealKind Reveal => RevealRaw switch
        {
            "loupe" => RevealKind.Loupe,
            "scale" => RevealKind.Scale,
            "compare" => RevealKind.Compare,
            "decoy" => RevealKind.Decoy,
            "claim" => RevealKind.Claim,
            _ => RevealKind.Visible
        };
    }

    public sealed class Item
    {
        [JsonProperty("id")] public string Id;
        [JsonProperty("name")] public string Name;
        [JsonProperty("category")] public string Category;
        [JsonProperty("price")] public int Price;
        [JsonProperty("cardWeight")] public int CardWeight;
        [JsonProperty("actualWeight")] public int ActualWeight;
        [JsonProperty("cardSerial")] public string CardSerial;
        [JsonProperty("actualSerial")] public string ActualSerial;
        [JsonProperty("returnable")] public bool Returnable;
        /// <summary>Для невозвратных: пункты-основания отказа (первый — основной), напр. ["4.1","4.3"].</summary>
        [JsonProperty("nonReturnRules")] public List<string> NonReturnRules = new List<string>();
        [JsonProperty("article")] public string Article;
        [JsonProperty("cell")] public int? Cell;
        [JsonProperty("decoy")] public bool IsDecoy;
        [JsonProperty("sprite")] public string Sprite;
        [JsonProperty("bagSprite")] public string BagSprite;
        [JsonProperty("note")] public string Note;
        [JsonProperty("features")] public List<Feature> Features = new List<Feature>();

        [JsonIgnore] public bool IsExpensive => Price >= 10000;

        /// <summary>Расхождение фактического веса с карточкой, доля (0.32 = 32%).</summary>
        [JsonIgnore]
        public float WeightDeviation =>
            CardWeight <= 0 ? 0f : System.Math.Abs(ActualWeight - CardWeight) / (float)CardWeight;

        [JsonIgnore] public bool WeightMismatch => WeightDeviation > 0.10f;

        [JsonIgnore]
        public bool SerialMismatch =>
            !string.IsNullOrEmpty(CardSerial) && CardSerial != ActualSerial;

        public Feature FindFeature(string id) => Features.Find(f => f.Id == id);
    }
}

using Newtonsoft.Json;

namespace Polka.Model
{
    /// <summary>Пункт регламента «Полки».</summary>
    public sealed class Rule
    {
        [JsonProperty("id")] public string Id;
        [JsonProperty("section")] public int Section;
        [JsonProperty("text")] public string Text;

        public override string ToString() => $"{Id} {Text}";
    }
}

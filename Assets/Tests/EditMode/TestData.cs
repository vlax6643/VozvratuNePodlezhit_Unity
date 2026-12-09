using System.IO;
using Polka.Data;

namespace Polka.Tests
{
    /// <summary>Загружает настоящие JSON смены из Assets/Resources/Data (без запуска сцены).</summary>
    public static class TestData
    {
        private static GameDatabase _cached;

        public static GameDatabase Db => _cached ??= LoadFresh();

        public static GameDatabase LoadFresh()
        {
            string dir = Path.Combine(UnityEngine.Application.dataPath, "Resources", "Data");
            string Read(string f) => File.ReadAllText(Path.Combine(dir, f));
            return JsonDataLoader.Load(Read("items.json"), Read("shift_demo.json"), Read("rules.json"),
                Read("mistakes.json"), Read("mentor_comments.json"));
        }
    }
}

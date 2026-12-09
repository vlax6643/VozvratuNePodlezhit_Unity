using Polka.Data;
using Polka.Dialogue;
using Polka.Sim;
using UnityEngine;

namespace Polka.Core
{
    /// <summary>Данные одного запуска: база, сценарий диалогов, имя игрока, текущая смена.</summary>
    public sealed class GameSession
    {
        public GameDatabase Db { get; private set; }
        public YarnScript Yarn { get; private set; }
        public string PlayerName = "";
        public ShiftSimulation Sim { get; private set; }
        public string LastCsvPath;

        public static GameSession Load()
        {
            string T(string path)
            {
                var ta = Resources.Load<TextAsset>(path);
                if (ta == null) throw new System.IO.FileNotFoundException("Нет Resources/" + path);
                return ta.text;
            }

            return new GameSession
            {
                Db = JsonDataLoader.Load(T("Data/items"), T("Data/shift_demo"), T("Data/rules"),
                    T("Data/mistakes"), T("Data/mentor_comments")),
                Yarn = YarnScript.Parse(T("Dialogue/shift_demo"))
            };
        }

        /// <summary>Новая смена с нуля (данные перечитываются, чтобы переигровка была чистой).</summary>
        public ShiftSimulation NewShift()
        {
            var fresh = Load();
            Db = fresh.Db;
            Yarn = fresh.Yarn;
            Sim = new ShiftSimulation(Db);
            return Sim;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Polka.Model;

namespace Polka.Data
{
    /// <summary>Все данные смены в памяти. Источник — JSON-строки (из Resources или из файлов в тестах).</summary>
    public sealed class GameDatabase
    {
        public readonly Dictionary<string, Item> Items = new Dictionary<string, Item>();
        public readonly List<Rule> Rules = new List<Rule>();
        public readonly Dictionary<string, MistakeDef> Mistakes = new Dictionary<string, MistakeDef>();
        public readonly Dictionary<string, MentorComment> MentorComments = new Dictionary<string, MentorComment>();
        public ShiftData Shift;

        public Item Item(string id) =>
            Items.TryGetValue(id, out var it) ? it : throw new KeyNotFoundException($"Нет товара {id}");

        public Rule Rule(string id) => Rules.FirstOrDefault(r => r.Id == id);

        public MistakeDef Mistake(string code) =>
            Mistakes.TryGetValue(code, out var m) ? m : throw new KeyNotFoundException($"Нет ошибки {code}");

        public ClientData Client(string id) => Shift.Clients.First(c => c.Id == id);
    }

    public static class JsonDataLoader
    {
        public static GameDatabase Load(string itemsJson, string shiftJson, string rulesJson,
            string mistakesJson, string mentorJson)
        {
            var db = new GameDatabase();
            foreach (var it in Parse<List<Item>>(itemsJson, "items.json")) db.Items[it.Id] = it;
            db.Rules.AddRange(Parse<List<Rule>>(rulesJson, "rules.json"));
            foreach (var m in Parse<List<MistakeDef>>(mistakesJson, "mistakes.json")) db.Mistakes[m.Code] = m;
            if (!string.IsNullOrEmpty(mentorJson))
                foreach (var c in Parse<List<MentorComment>>(mentorJson, "mentor_comments.json")) db.MentorComments[c.Code] = c;
            db.Shift = Parse<ShiftData>(shiftJson, "shift_demo.json");
            Validate(db);
            return db;
        }

        private static T Parse<T>(string json, string name)
        {
            try { return JsonConvert.DeserializeObject<T>(json); }
            catch (Exception e) { throw new FormatException($"Ошибка разбора {name}: {e.Message}", e); }
        }

        /// <summary>Проверка ссылочной целостности: все товары, пункты и узлы существуют.</summary>
        public static void Validate(GameDatabase db)
        {
            var errors = new List<string>();
            foreach (var c in db.Shift.Clients)
            {
                foreach (var id in c.Items.Concat(c.Decoys))
                    if (!db.Items.ContainsKey(id)) errors.Add($"{c.Id}: нет товара {id}");
                if (c.Kind == CaseKind.Pickup && c.Cell == null) errors.Add($"{c.Id}: у выдачи нет ячейки");
                if (c.Fitting != null && !c.Items.Contains(c.Fitting.Item)) errors.Add($"{c.Id}: примерка не своего товара");
                foreach (var e in c.Expected)
                    if (!string.IsNullOrEmpty(e.Rule) && db.Rule(e.Rule) == null) errors.Add($"{c.Id}: нет пункта {e.Rule}");
            }
            foreach (var it in db.Items.Values)
            {
                foreach (var f in it.Features)
                foreach (var r in f.Rules)
                    if (db.Rule(r) == null) errors.Add($"{it.Id}/{f.Id}: нет пункта {r}");
                foreach (var r in it.NonReturnRules)
                    if (db.Rule(r) == null) errors.Add($"{it.Id}: нет пункта {r}");
            }
            if (errors.Count > 0) throw new FormatException("Ошибки в данных:\n" + string.Join("\n", errors));
        }
    }
}

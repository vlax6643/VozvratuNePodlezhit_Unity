using System;
using System.Collections.Generic;
using System.Linq;

namespace Polka.Dialogue
{
    // DECISION: собственный мини-парсер подмножества Yarn Spinner: узлы (title/---/===),
    // реплики «Имя: текст», варианты «-> текст» с вложенными строками по отступу,
    // команды <<name args>>. Формат файла остаётся совместимым с Yarn Spinner.

    public abstract class YarnStatement { }

    public sealed class YarnLine : YarnStatement
    {
        public string Speaker;
        public string Text;
        public override string ToString() => string.IsNullOrEmpty(Speaker) ? Text : $"{Speaker}: {Text}";
    }

    public sealed class YarnCommand : YarnStatement
    {
        public string Name;
        public string[] Args;
        public override string ToString() => $"<<{Name} {string.Join(" ", Args)}>>";
    }

    public sealed class YarnOption
    {
        public string Text;
        public List<YarnStatement> Body = new List<YarnStatement>();
    }

    public sealed class YarnOptions : YarnStatement
    {
        public List<YarnOption> Options = new List<YarnOption>();
    }

    public sealed class YarnNode
    {
        public string Title;
        public List<YarnStatement> Body = new List<YarnStatement>();
    }

    public sealed class YarnScript
    {
        public readonly Dictionary<string, YarnNode> Nodes = new Dictionary<string, YarnNode>();

        public bool Has(string title) => !string.IsNullOrEmpty(title) && Nodes.ContainsKey(title);

        public static YarnScript Parse(string source)
        {
            var script = new YarnScript();
            var lines = source.Replace("\r\n", "\n").Split('\n');
            int i = 0;
            while (i < lines.Length)
            {
                // Заголовок узла
                string title = null;
                while (i < lines.Length && lines[i].Trim() != "---")
                {
                    var t = lines[i].Trim();
                    if (t.StartsWith("title:", StringComparison.Ordinal)) title = t.Substring(6).Trim();
                    i++;
                }
                if (i >= lines.Length) break;
                i++; // ---
                var body = new List<(int indent, string text)>();
                while (i < lines.Length && lines[i].Trim() != "===")
                {
                    var raw = lines[i].Replace("\t", "    ");
                    var text = raw.Trim();
                    if (text.Length > 0 && !text.StartsWith("//", StringComparison.Ordinal))
                        body.Add((raw.Length - raw.TrimStart().Length, text));
                    i++;
                }
                i++; // ===
                if (title == null) throw new FormatException("Узел Yarn без title");
                int pos = 0;
                var node = new YarnNode { Title = title, Body = ParseBlock(body, ref pos, -1) };
                script.Nodes[title] = node;
            }
            return script;
        }

        private static List<YarnStatement> ParseBlock(List<(int indent, string text)> lines, ref int pos, int parentIndent)
        {
            var result = new List<YarnStatement>();
            while (pos < lines.Count)
            {
                var (indent, text) = lines[pos];
                if (indent <= parentIndent) break;

                if (text.StartsWith("->", StringComparison.Ordinal))
                {
                    var group = new YarnOptions();
                    int optIndent = indent;
                    while (pos < lines.Count && lines[pos].indent == optIndent && lines[pos].text.StartsWith("->", StringComparison.Ordinal))
                    {
                        var opt = new YarnOption { Text = lines[pos].text.Substring(2).Trim() };
                        pos++;
                        opt.Body = ParseBlock(lines, ref pos, optIndent);
                        group.Options.Add(opt);
                    }
                    result.Add(group);
                    continue;
                }

                result.Add(ParseSimple(text));
                pos++;
            }
            return result;
        }

        private static YarnStatement ParseSimple(string text)
        {
            if (text.StartsWith("<<", StringComparison.Ordinal) && text.EndsWith(">>", StringComparison.Ordinal))
            {
                var inner = text.Substring(2, text.Length - 4).Trim();
                var parts = inner.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                return new YarnCommand { Name = parts[0], Args = parts.Skip(1).ToArray() };
            }
            int colon = text.IndexOf(": ", StringComparison.Ordinal);
            if (colon > 0 && colon < 40)
                return new YarnLine { Speaker = text.Substring(0, colon).Trim(), Text = text.Substring(colon + 2).Trim() };
            return new YarnLine { Speaker = "", Text = text };
        }
    }

    /// <summary>
    /// Пошаговое исполнение узла. UI вызывает Advance() по клику и Choose(i) для вариантов.
    /// Команды отдаются обработчику (YarnBridge в рантайме, заглушка в тестах).
    /// </summary>
    public sealed class YarnRunner
    {
        private readonly YarnScript _script;
        private readonly Stack<(List<YarnStatement> list, int index)> _stack = new Stack<(List<YarnStatement>, int)>();
        private readonly Action<YarnCommand> _onCommand;

        public string NodeTitle { get; private set; }
        public YarnLine CurrentLine { get; private set; }
        public YarnOptions CurrentOptions { get; private set; }
        public bool IsRunning => _stack.Count > 0 || CurrentLine != null || CurrentOptions != null;

        public YarnRunner(YarnScript script, Action<YarnCommand> onCommand)
        {
            _script = script;
            _onCommand = onCommand;
        }

        public bool Start(string node)
        {
            Stop();
            if (!_script.Has(node)) return false;
            NodeTitle = node;
            _stack.Push((_script.Nodes[node].Body, 0));
            Advance();
            return true;
        }

        public void Stop()
        {
            _stack.Clear();
            CurrentLine = null;
            CurrentOptions = null;
            NodeTitle = null;
        }

        /// <summary>Переходит к следующей реплике или набору вариантов. Команды исполняются сразу.</summary>
        public void Advance()
        {
            CurrentLine = null;
            CurrentOptions = null;
            while (_stack.Count > 0)
            {
                var (list, index) = _stack.Pop();
                if (index >= list.Count) continue;
                _stack.Push((list, index + 1));
                var st = list[index];
                switch (st)
                {
                    case YarnCommand cmd:
                        _onCommand?.Invoke(cmd);
                        if (_stack.Count == 0) return; // обработчик мог остановить диалог
                        continue;
                    case YarnLine line:
                        CurrentLine = line;
                        return;
                    case YarnOptions opts:
                        CurrentOptions = opts;
                        return;
                }
            }
            NodeTitle = null;
        }

        /// <summary>Сразу за текущей репликой (не считая команд) идёт выбор ответа — то есть это вопрос игроку.</summary>
        public bool OptionsNext
        {
            get
            {
                if (CurrentLine == null) return false;
                foreach (var (list, index) in _stack) // от вершины стека вниз
                    for (int i = index; i < list.Count; i++)
                    {
                        if (list[i] is YarnOptions) return true;
                        if (list[i] is YarnLine) return false;
                    }
                return false;
            }
        }

        public void Choose(int index)
        {
            if (CurrentOptions == null || index < 0 || index >= CurrentOptions.Options.Count) return;
            var opt = CurrentOptions.Options[index];
            CurrentOptions = null;
            _stack.Push((opt.Body, 0));
            Advance();
        }
    }
}

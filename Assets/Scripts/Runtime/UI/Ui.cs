using UnityEngine;
using UnityEngine.UIElements;

namespace Polka.UI
{
    /// <summary>Мелкие помощники построения UI из кода и загрузки арта с заглушками.</summary>
    public static class Ui
    {
        public static VisualElement El(string classes = null, string name = null)
        {
            var e = new VisualElement();
            if (name != null) e.name = name;
            AddClasses(e, classes);
            return e;
        }

        public static Label Text(string text, string classes = null)
        {
            var l = new Label(text);
            AddClasses(l, classes);
            return l;
        }

        public static Button Btn(string text, string classes, System.Action onClick)
        {
            var b = new Button(onClick) { text = text };
            AddClasses(b, classes);
            return b;
        }

        public static void AddClasses(VisualElement e, string classes)
        {
            if (string.IsNullOrEmpty(classes)) return;
            foreach (var c in classes.Split(' '))
                if (c.Length > 0) e.AddToClassList(c);
        }

        public static void Show(VisualElement e, bool show) => e?.EnableInClassList("hidden", !show);

        public static TemplateContainer Instantiate(string resourcePath)
        {
            var vta = Resources.Load<VisualTreeAsset>(resourcePath);
            if (vta == null) { Debug.LogError($"[Polka] Нет UXML: Resources/{resourcePath}"); return new TemplateContainer(); }
            var tc = vta.Instantiate();
            tc.style.position = Position.Absolute;
            tc.style.left = 0; tc.style.top = 0; tc.style.right = 0; tc.style.bottom = 0;
            return tc;
        }

        public static string Money(int rub)
        {
            string sign = rub < 0 ? "−" : "";
            return sign + System.Math.Abs(rub).ToString("#,0", System.Globalization.CultureInfo.InvariantCulture).Replace(",", " ") + " ₽";
        }

        public static string SignedMoney(int rub) => (rub > 0 ? "+" : "") + Money(rub);

        public static string Rating(float r) => r.ToString("0.0#", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');
    }

    /// <summary>
    /// Загрузка картинок из Resources/Art/&lt;path&gt;. Если файла нет — элемент получает класс
    /// .placeholder и подпись с именем файла (ТЗ 9.3). Новая картинка с нужным именем подхватывается без правки кода.
    /// </summary>
    public static class Art
    {
        public static Texture2D Load(string path) =>
            string.IsNullOrEmpty(path) ? null : Resources.Load<Texture2D>("Art/" + path);

        public static bool Exists(string path) => Load(path) != null;

        /// <summary>Ставит картинку фоном элемента или превращает его в заглушку.</summary>
        public static void Apply(VisualElement e, string path, string placeholderText = null)
        {
            e.Q<Label>(className: "placeholder__label")?.RemoveFromHierarchy();
            var tex = Load(path);
            if (tex != null)
            {
                e.style.backgroundImage = new StyleBackground(tex);
                e.RemoveFromClassList("placeholder");
                e.AddToClassList("art");
            }
            else
            {
                e.style.backgroundImage = StyleKeyword.None;
                e.AddToClassList("placeholder");
                e.RemoveFromClassList("art");
                var l = new Label(placeholderText ?? (path + ".png")) { pickingMode = PickingMode.Ignore };
                l.AddToClassList("placeholder__label");
                e.Add(l);
            }
        }

        /// <summary>Портрет персонажа с эмоцией; если нет файла эмоции — пробует neutral.</summary>
        public static string Portrait(string id, string emotion)
        {
            var p = $"Characters/{id}_{emotion}";
            if (Exists(p)) return p;
            var n = $"Characters/{id}_neutral";
            return Exists(n) ? n : p;
        }
    }
}

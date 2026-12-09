using UnityEngine;
using UnityEngine.UIElements;

namespace Polka.UI
{
    /// <summary>
    /// Векторные слои-признаки (ТЗ 9.6: «шов — пунктирная линия-разрыв, срезанная бирка — кусок нитки,
    /// переклеенная наклейка — сдвинутый стикер с заломом»). Используются, пока нет PNG-оверлея.
    /// </summary>
    public static class FeatureDrawing
    {
        private static readonly Color Ink = new Color(0.78f, 0.27f, 0.17f);
        private static readonly Color Paper = new Color(1f, 0.98f, 0.94f);

        public static VisualElement Create(string featureId, Rect r)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.AddToClassList("drawn-feature");
            e.style.left = r.x; e.style.top = r.y; e.style.width = r.width; e.style.height = r.height;
            e.generateVisualContent += ctx => Draw(ctx.painter2D, featureId, r.width, r.height);
            return e;
        }

        private static void Draw(Painter2D p, string id, float w, float h)
        {
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;
            switch (id)
            {
                case "seam_split": // разошедшийся шов: зигзаг-разрыв со стежками
                    p.strokeColor = Ink; p.lineWidth = 4;
                    p.BeginPath();
                    p.MoveTo(new Vector2(w * 0.2f, h * 0.1f));
                    for (int i = 1; i <= 6; i++)
                        p.LineTo(new Vector2(w * (i % 2 == 0 ? 0.25f : 0.75f), h * (0.1f + i * 0.13f)));
                    p.Stroke();
                    p.lineWidth = 2;
                    for (int i = 0; i < 5; i++)
                    {
                        float y = h * (0.18f + i * 0.15f);
                        p.BeginPath(); p.MoveTo(new Vector2(w * 0.1f, y)); p.LineTo(new Vector2(w * 0.22f, y + 6)); p.Stroke();
                        p.BeginPath(); p.MoveTo(new Vector2(w * 0.9f, y)); p.LineTo(new Vector2(w * 0.78f, y + 6)); p.Stroke();
                    }
                    break;

                case "tag_cut": // срезанная бирка: торчащая нитка без бирки
                    p.strokeColor = Ink; p.lineWidth = 3;
                    p.BeginPath();
                    p.MoveTo(new Vector2(w * 0.5f, h * 0.1f));
                    p.BezierCurveTo(new Vector2(w * 0.2f, h * 0.4f), new Vector2(w * 0.8f, h * 0.6f), new Vector2(w * 0.45f, h * 0.85f));
                    p.Stroke();
                    p.BeginPath(); p.MoveTo(new Vector2(w * 0.38f, h * 0.8f)); p.LineTo(new Vector2(w * 0.52f, h * 0.9f)); p.Stroke();
                    break;

                case "sticker_reglued": // переклеенная наклейка: сдвинутый стикер с заломом
                    p.fillColor = Paper; p.strokeColor = Ink; p.lineWidth = 3;
                    p.BeginPath();
                    p.MoveTo(new Vector2(w * 0.12f, h * 0.22f));
                    p.LineTo(new Vector2(w * 0.86f, h * 0.08f));
                    p.LineTo(new Vector2(w * 0.92f, h * 0.72f));
                    p.LineTo(new Vector2(w * 0.18f, h * 0.88f));
                    p.ClosePath();
                    p.Fill(); p.Stroke();
                    p.lineWidth = 2;
                    p.BeginPath(); p.MoveTo(new Vector2(w * 0.55f, h * 0.15f)); p.LineTo(new Vector2(w * 0.62f, h * 0.8f)); p.Stroke();
                    p.BeginPath(); p.MoveTo(new Vector2(w * 0.25f, h * 0.45f)); p.LineTo(new Vector2(w * 0.5f, h * 0.4f)); p.Stroke();
                    break;

                case "seal_broken": // вскрытая плёнка: рваный край
                    p.strokeColor = Ink; p.lineWidth = 3;
                    p.BeginPath();
                    p.MoveTo(new Vector2(0, h * 0.5f));
                    for (int i = 1; i <= 8; i++) p.LineTo(new Vector2(w * i / 8f, h * (i % 2 == 0 ? 0.35f : 0.65f)));
                    p.Stroke();
                    break;

                default:
                    p.strokeColor = Ink; p.lineWidth = 3;
                    p.BeginPath(); p.Arc(new Vector2(w / 2, h / 2), Mathf.Min(w, h) * 0.4f, 0, 360); p.Stroke();
                    break;
            }
        }
    }
}

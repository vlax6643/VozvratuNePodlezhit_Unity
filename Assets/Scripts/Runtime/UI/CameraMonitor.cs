using System.Linq;
using Polka.Model;
using Polka.Sim;
using UnityEngine.UIElements;

namespace Polka.UI
{
    /// <summary>Монитор камер: стойка, очередь (силуэты с терпением) и серая зона «примерочная — вне камер».</summary>
    public static class CameraMonitor
    {
        public static void Build(VisualElement host, ShiftSimulation sim, bool compact)
        {
            host.Clear();
            var head = Ui.El("cam__head");
            head.Add(Ui.Text(compact ? "Камеры" : "Видеонаблюдение", "cam__title"));
            head.Add(Ui.El("cam__rec"));
            host.Add(head);

            var view = Ui.El("cam__view");
            var floor = Ui.El("cam__floor");
            // компактный монитор: стойка и очередь в две колонки, иначе силуэты не помещаются по высоте
            if (compact) floor.AddToClassList("cam__floor--split");
            var colCounter = Ui.El("cam__col cam__col--counter");
            colCounter.Add(Ui.Text("Стойка", "cam__zone-label"));
            var counterRow = Ui.El("cam__floor-row");
            foreach (var cs in sim.OpenCases.Where(c => !sim.InFitting(c)))
                counterRow.Add(Silhouette(cs, compact));
            if (counterRow.childCount == 0) counterRow.Add(Ui.Text("—", "cam__zone-label"));
            colCounter.Add(counterRow);
            floor.Add(colCounter);
            var colQueue = Ui.El("cam__col");
            colQueue.Add(Ui.Text($"Очередь: {sim.Queue.Count}", "cam__zone-label"));
            var queueRow = Ui.El("cam__floor-row");
            foreach (var cs in sim.Queue) queueRow.Add(Silhouette(cs, compact));
            colQueue.Add(queueRow);
            floor.Add(colQueue);
            view.Add(floor);

            var fitting = Ui.El("cam__fitting");
            int inFitting = sim.OpenCases.Count(sim.InFitting);
            fitting.Add(Ui.Text("ПРИМЕРОЧНАЯ\nвне камер", "cam__fitting-label"));
            if (inFitting > 0) fitting.Add(Ui.Text($"занято: {inFitting}", "cam__fitting-label"));
            view.Add(fitting);
            host.Add(view);
        }

        private static VisualElement Silhouette(CaseState cs, bool compact)
        {
            var s = Ui.El("silhouette");
            if (cs.Client.Type == ClientType.Hurried) s.AddToClassList("silhouette--hurry");
            if (cs.PatienceFraction < 0.5f) s.AddToClassList("silhouette--low");
            s.Add(Ui.El("silhouette__head"));
            s.Add(Ui.El("silhouette__body"));
            int sec = (int)System.Math.Ceiling(cs.PatienceTotal - cs.WaitedSec);
            s.Add(Ui.Text(compact ? $"{sec}c" : $"{cs.Client.Name.Split(' ')[0]} · {sec} c", "silhouette__label"));
            return s;
        }
    }
}

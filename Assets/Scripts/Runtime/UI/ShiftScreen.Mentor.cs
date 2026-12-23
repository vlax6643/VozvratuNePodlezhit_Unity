using System.Linq;
using Polka.Model;
using Polka.Sim;
using UnityEngine.UIElements;

namespace Polka.UI
{
    /// <summary>
    /// Подсказки наставницы: Галина Петровна по ходу смены говорит, какой следующий шаг по процедуре.
    /// Решение за игрока она не принимает — только «что сделать дальше». H — скрыть/показать.
    /// </summary>
    public sealed partial class ShiftScreen
    {
        private VisualElement _mentor;
        private Label _mentorText;
        private bool _mentorHidden;
        private string _lastTip;

        private void BuildMentor()
        {
            _mentor = Ui.El("mentor card");
            var head = Ui.El("mentor__head");
            var avatar = Ui.El("mentor__avatar");
            var face = Art.Exists("Characters/galina_avatar") ? "Characters/galina_avatar" : "Characters/galina_neutral";
            if (Art.Exists(face)) avatar.style.backgroundImage = new StyleBackground(Art.Load(face));
            head.Add(avatar);
            var col = Ui.El("mentor__col");
            col.Add(Ui.Text("Галина Петровна", "mentor__name"));
            col.Add(Ui.Text("наставница · H — скрыть", "mentor__sub"));
            head.Add(col);
            _mentor.Add(head);
            _mentorText = Ui.Text("", "mentor__text");
            _mentor.Add(_mentorText);
            _mentor.pickingMode = PickingMode.Ignore;
            _counter.Add(_mentor);
        }

        private void ToggleMentor()
        {
            _mentorHidden = !_mentorHidden;
            Ui.Show(_mentor, !_mentorHidden);
        }

        private void RefreshMentor()
        {
            if (_mentor == null || _mentorHidden) return;
            var tip = MentorTip();
            if (tip == _lastTip) return;
            _lastTip = tip;
            _mentorText.text = tip;
            _mentor.RemoveFromClassList("mentor--pulse");
            _mentor.schedule.Execute(() => _mentor.AddToClassList("mentor--pulse")).StartingIn(10);
            _mentor.schedule.Execute(() => _mentor.RemoveFromClassList("mentor--pulse")).StartingIn(700);
        }

        private string MentorTip()
        {
            var cs = _sim.Active;
            if (cs == null)
            {
                if (_sim.Queue.Count > 0) return "Клиент у стойки. Жми Q — сканируй QR с его телефона, откроется дело.";
                return "Пока пусто. Пробел — перемотать до клиента, Z — ускорить время.";
            }
            if (_runners.TryGetValue(cs, out var r) && r.CurrentOptions != null)
            {
                if (cs.IsPickup && cs.Client.Fitting != null && !cs.AnyFittingHappened && cs.Items.Any(i => !i.OpenedAtCounter))
                    return "Хочет в примерочную. Примерочную камеры не видят: если там найдёт брак, оформить его уже не сможем. Можно предложить вскрыть у стойки.";
                return "Клиент ждёт ответа — выбери реплику в облаке.";
            }
            if (_sim.InFitting(cs)) return "Клиент в примерочной, терпение на паузе. Можно заняться другим делом (Tab) или подождать.";

            // Проверки можно делать и под разговор, а вот к решению зовём, только когда клиент договорил
            bool talking = r != null && r.IsRunning && r.NodeTitle?.EndsWith("_Pressure") != true;
            const string listen = "Клиент говорит — послушай, чего он хочет.";

            var items = cs.Items.Select(i => (ci: i, it: _session.Db.Item(i.ItemId))).ToList();
            if (cs.IsPickup)
            {
                if (!cs.AllScanned)
                    return _sim.Location == PlayerLocation.Warehouse
                        ? $"Ячейка {cs.Client.Cell}. Сканируй пакеты по одному, наш — тот, на котором «Бип»."
                        : $"Иди на склад (W), ячейка {cs.Client.Cell}. Без скана выдавать нельзя.";
                var claimed = items.FirstOrDefault(x => x.it.Features.Any(f => _sim.IsClaimed(cs, f) && !cs.Found(x.ci.ItemId, f.Id)));
                if (claimed.it != null) return "Клиент показывает брак. Взгляни на это место лупой (E), потом решим, как оформить.";
                if (talking && (cs.ClaimedDefectAfterFitting || cs.DefectClaimedAtCounter)) return listen;
                if (cs.ClaimedDefectAfterFitting)
                    return "Брак принесли из примерочной, а вскрывали её вне камер. Загляни в раздел 5 регламента (F), прежде чем решать.";
                if (cs.DefectClaimedAtCounter)
                    return "Брак нашли у стойки, при камере. Оформляй «Возврат: брак» (4) и выбери пункт регламента.";
                if (items.Any(x => x.ci.WasInFitting && !x.ci.RecheckedAfterFitting))
                    return "Вернулся из примерочной — сканируй пакет вернувшейся вещи ещё раз (Q) и осмотри её.";
                if (talking) return listen;
                return "Всё готово. Принимай решение внизу: для брака и отказа понадобится пункт регламента.";
            }

            // возврат: проверяет сам сотрудник
            if (!cs.AllScanned) return "Возврат. Сначала сканируй пакет возврата (Q).";
            if (items.Any(x => !x.it.Returnable)) return "Посмотри в карточке строку «Возвратность». Если сомневаешься — справочник (F).";
            if (!cs.CameraRecorded) return "Зафиксируй на камеру, в каком виде принесли товар (T).";
            if (items.Any(x => x.it.Category == "electronics"))
            {
                if (!cs.Weighed) return "Техника. Перетащи товар на весы (R) и сравни с карточкой.";
                if (!cs.SerialCompared) return "Сверь серийник (C): кликни поле в карточке, потом товар.";
            }
            if (items.Any(x => x.it.Category == "clothes") && !cs.LoupeUsed)
                return "Одежда. Включи лупу (E) и осмотри бирку, швы, ярлыки.";
            if (talking) return listen;
            return "Сравни, что нашёл, с регламентом (F), и выбирай решение. Отказ — только с пунктом.";
        }
    }
}

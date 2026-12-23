using System.Linq;
using Polka.Model;
using Polka.Sim;
using UnityEngine.UIElements;

namespace Polka.UI
{
    /// <summary>Экран склада: список позиций, стеллаж 3×6, открытая ячейка с пакетами, монитор камер, сканер.</summary>
    public sealed partial class ShiftScreen
    {
        private VisualElement _whItems, _rack, _cellBags, _camWarehouse;
        private Label _whCase, _whTotal, _cellNumber, _cellHint, _scannerStatus;
        private string _errorBag;
        private CaseState _scannerCase;

        private void BuildWarehouse()
        {
            Art.Apply(Root.Q("warehouse-bg"), "Backgrounds/warehouse_bg", "");
            Root.Q("warehouse-bg").Q<Label>(className: "placeholder__label")?.RemoveFromHierarchy();
            _whItems = Root.Q("wh-items");
            _whCase = Root.Q<Label>("wh-case");
            _whTotal = Root.Q<Label>("wh-total");
            _rack = Root.Q("rack");
            _cellBags = Root.Q("cell-bags");
            _cellNumber = Root.Q<Label>("cell-number");
            _cellHint = Root.Q<Label>("cell-hint");
            _scannerStatus = Root.Q<Label>("scanner-status");
            _camWarehouse = Root.Q("cam-monitor-warehouse");
            Root.Q<Button>("btn-back").clicked += ToggleWarehouse;
        }

        private void RefreshWarehouse()
        {
            if (_sim == null) return;
            var cs = _sim.Active;
            if (cs != _scannerCase)
            {
                // новый клиент — прошлый «Бип» к нему не относится
                _scannerCase = cs;
                _errorBag = null;
                _scannerStatus.text = "";
                _scannerStatus.RemoveFromClassList("ok-text");
                _scannerStatus.RemoveFromClassList("error-text");
            }
            _whItems.Clear();
            _rack.Clear();
            _cellBags.Clear();

            int target = cs?.Client.Cell ?? -1;
            for (int row = 1; row <= 3; row++)
                for (int col = 1; col <= 6; col++)
                {
                    int num = row * 100 + col;
                    var cell = Ui.El("rack-cell");
                    cell.Add(Ui.Text(num.ToString(), "rack-cell__num"));
                    cell.Add(Ui.El("rack-cell__box"));
                    cell.EnableInClassList("rack-cell--target", num == target);
                    _rack.Add(cell);
                }

            if (cs == null || cs.Client.Kind != CaseKind.Pickup)
            {
                _whCase.text = "Нет дела на выдачу";
                _cellNumber.text = "—";
                _cellHint.text = "";
                return;
            }

            _whCase.text = $"{cs.Client.Name} · ячейка {cs.Client.Cell}";
            foreach (var ci in cs.Items)
            {
                var it = _session.Db.Item(ci.ItemId);
                var row = Ui.El("wh-item");
                var photo = Ui.El("wh-item__photo");
                Art.Apply(photo, it.Sprite, "фото");
                row.Add(photo);
                var text = Ui.El("wh-item__text");
                text.Add(Ui.Text(it.Name, "body bold"));
                text.Add(Ui.Text(ci.Scanned ? "выдан на проверку" : "на складе", "caption"));
                row.Add(text);
                var check = Ui.Text(ci.Scanned ? "✓" : "", "wh-item__check");
                check.EnableInClassList("wh-item__check--on", ci.Scanned);
                row.Add(check);
                _whItems.Add(row);
            }
            int done = cs.Items.Count(i => i.Scanned);
            _whTotal.text = $"Отсканировано {done} из {cs.Items.Count}" + (done < cs.Items.Count ? " · без скана выдать нельзя (1.4)" : " · всё найдено, можно к стойке");

            _cellNumber.text = cs.Client.Cell.ToString();
            var bags = _sim.CellBags(cs);
            _cellHint.text = bags.Count == 0 ? "Ячейка пуста — все ваши пакеты у вас" : "Свои и чужие пакеты похожи. Отличить можно только сканом: клик по пакету.";
            foreach (var id in bags)
            {
                var it = _session.Db.Item(id);
                var bag = Ui.El("bag");
                string sprite = it.BagSprite ?? "Items/bag_grey";
                if (Art.Exists(sprite))
                {
                    bag.AddToClassList("bag--art");
                    bag.style.backgroundImage = new StyleBackground(Art.Load(sprite));
                }
                else
                {
                    bag.AddToClassList(sprite.EndsWith("beige") ? "bag--beige" : sprite.EndsWith("box_small") ? "bag--box" : "bag--grey");
                    var qr = Ui.El("bag__qr");
                    qr.Add(Ui.Text("QR"));
                    bag.Add(qr);
                }
                bag.EnableInClassList("bag--error", id == _errorBag);
                var bagId = id;
                bag.RegisterCallback<ClickEvent>(_ => OnBagClick(bagId));
                _cellBags.Add(bag);
            }
        }

        private void OnBagClick(string itemId)
        {
            var res = _sim.ScanBag(itemId);
            switch (res)
            {
                case ScanResult.Ok:
                    _errorBag = null;
                    _scannerStatus.text = "✓ Бип! Товар найден — «выдан на проверку»";
                    _scannerStatus.RemoveFromClassList("error-text");
                    _scannerStatus.AddToClassList("ok-text");
                    Log(_sim.Active, $"Склад: пакет «{_session.Db.Item(itemId).Name}» — свой ✓", "found");
                    break;
                case ScanResult.Decoy:
                    _errorBag = itemId;
                    _scannerStatus.text = "✗ Ошибка: не тот пакет — оставлен в ячейке";
                    _scannerStatus.RemoveFromClassList("ok-text");
                    _scannerStatus.AddToClassList("error-text");
                    Log(_sim.Active, "Склад: чужой пакет — оставлен в ячейке", "bad");
                    break;
            }
            RefreshWarehouse();
        }
    }
}

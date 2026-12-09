using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Polka.UI
{
    public enum ScreenId { MainMenu, Briefing, Shift, Debrief }

    public interface IScreen
    {
        VisualElement Root { get; }
        void OnShow();
        void OnHide();
        void Tick(float dt);
    }

    /// <summary>Показывает ровно один экран, остальные скрыты (display: none).</summary>
    public sealed class ScreenRouter
    {
        private readonly VisualElement _host;
        private readonly Dictionary<ScreenId, IScreen> _screens = new Dictionary<ScreenId, IScreen>();
        public ScreenId Current { get; private set; }
        public IScreen CurrentScreen => _screens.TryGetValue(Current, out var s) ? s : null;

        public ScreenRouter(VisualElement host) { _host = host; }

        public void Register(ScreenId id, IScreen screen)
        {
            _screens[id] = screen;
            screen.Root.AddToClassList("hidden");
            _host.Add(screen.Root);
        }

        public void Go(ScreenId id)
        {
            CurrentScreen?.OnHide();
            foreach (var kv in _screens) Ui.Show(kv.Value.Root, kv.Key == id);
            Current = id;
            CurrentScreen?.OnShow();
        }

        public void Tick(float dt) => CurrentScreen?.Tick(dt);
    }
}

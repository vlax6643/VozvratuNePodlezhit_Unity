using Polka.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Polka.Core
{
    /// <summary>
    /// Единственный объект сцены Boot. Всё остальное (UI, аудио, смена) создаётся из кода:
    /// загрузка данных → UIDocument → роутер экранов (меню → брифинг → смена → разбор).
    /// </summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        public GameSession Session { get; private set; }
        public ScreenRouter Router { get; private set; }
        public VisualElement Root { get; private set; }
        public ShiftScreen Shift { get; private set; }

        public static GameBootstrap Instance { get; private set; }

        private void Awake()
        {
            Instance = this;
            Application.targetFrameRate = 60;
            Session = GameSession.Load();

            var audio = new GameObject("Audio").AddComponent<AudioSignals>();
            audio.transform.SetParent(transform);

            var uiGo = new GameObject("UI");
            uiGo.transform.SetParent(transform);
            var doc = uiGo.AddComponent<UIDocument>();
            doc.panelSettings = Resources.Load<PanelSettings>("UI/PanelSettings");
            if (doc.panelSettings == null) Debug.LogError("[Polka] Нет Resources/UI/PanelSettings — меню Polka → Setup UI Panel Settings");
            Root = doc.rootVisualElement;
            Root.style.flexGrow = 1;

            Router = new ScreenRouter(Root);
            Router.Register(ScreenId.MainMenu, new MainMenuScreen(Session, () => Router.Go(ScreenId.Briefing)));
            Router.Register(ScreenId.Briefing, new BriefingScreen(Session, () => Router.Go(ScreenId.Shift)));
            Shift = new ShiftScreen(Session, audio, () => Router.Go(ScreenId.Debrief));
            Router.Register(ScreenId.Shift, Shift);
            Router.Register(ScreenId.Debrief, new DebriefScreen(Session, () => Router.Go(ScreenId.Briefing), () => Router.Go(ScreenId.MainMenu)));
            Router.Go(ScreenId.MainMenu);
        }

        private void Update() => Router?.Tick(Time.deltaTime);
    }
}

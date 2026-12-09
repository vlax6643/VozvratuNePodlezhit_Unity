using Polka.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Polka.UI
{
    public sealed class MainMenuScreen : IScreen
    {
        public VisualElement Root { get; }
        private readonly TextField _name;

        public MainMenuScreen(GameSession session, System.Action onStart)
        {
            Root = Ui.Instantiate("UI/MainMenu");
            _name = Root.Q<TextField>("player-name");
            _name.value = PlayerPrefs.GetString("polka.player", "");
            _name.textEdition.placeholder = "Например, Анна";
            Root.Q<Button>("btn-start").clicked += () =>
            {
                session.PlayerName = string.IsNullOrWhiteSpace(_name.value) ? "Игрок" : _name.value.Trim();
                PlayerPrefs.SetString("polka.player", session.PlayerName);
                onStart();
            };
            Root.Q<Button>("btn-exit").clicked += () =>
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            };
        }

        public void OnShow() => _name.Focus();
        public void OnHide() { }
        public void Tick(float dt) { }
    }
}

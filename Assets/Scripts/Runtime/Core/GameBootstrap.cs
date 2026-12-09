using UnityEngine;

namespace Polka.Core
{
    /// <summary>
    /// Единственный объект сцены Boot. Всё остальное (UI, аудио, контроллер смены)
    /// создаётся из кода при запуске.
    /// </summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        private void Awake()
        {
            Application.targetFrameRate = 60;
            Debug.Log("[Polka] GameBootstrap: запуск демо «Возврату не подлежит».");
        }
    }
}

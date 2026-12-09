using System.IO;
using Polka.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Polka.EditorTools
{
    /// <summary>
    /// Создаёт сцену Boot.unity (один объект с GameBootstrap) и прописывает её в Build Settings.
    /// Запуск: меню Polka → Setup Boot Scene, или из CLI через script eval.
    /// </summary>
    public static class ProjectSetup
    {
        public const string BootScenePath = "Assets/Scenes/Boot.unity";

        [MenuItem("Polka/Setup Boot Scene")]
        public static string SetupBootScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraGo = new GameObject("Main Camera");
            var cam = cameraGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.984f, 0.957f, 0.918f); // --bg #FBF4EA
            cam.orthographic = true;
            cameraGo.tag = "MainCamera";

            var game = new GameObject("Game");
            game.AddComponent<GameBootstrap>();

            Directory.CreateDirectory(Path.GetDirectoryName(BootScenePath)!);
            EditorSceneManager.SaveScene(scene, BootScenePath);

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(BootScenePath, true) };

            PlayerSettings.companyName = "Polka Demo";
            PlayerSettings.productName = "Vozvratu ne podlezhit (demo)";
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;

            AssetDatabase.SaveAssets();
            return $"Boot scene saved to {BootScenePath}; build scenes = 1";
        }
    }
}

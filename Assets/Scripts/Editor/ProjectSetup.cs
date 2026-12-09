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

        public const string PanelSettingsPath = "Assets/Resources/UI/PanelSettings.asset";
        public const string ThemePath = "Assets/Resources/UI/DefaultTheme.tss";

        /// <summary>PanelSettings (1920×1080, Scale With Screen Size) + тема по умолчанию в Resources/UI.</summary>
        [MenuItem("Polka/Setup UI Panel Settings")]
        public static string SetupUi()
        {
            if (!File.Exists(ThemePath))
            {
                File.WriteAllText(ThemePath, "@import url(\"unity-theme://default\");\n");
                AssetDatabase.ImportAsset(ThemePath, ImportAssetOptions.ForceUpdate);
            }
            var theme = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.ThemeStyleSheet>(ThemePath);

            var ps = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>(PanelSettingsPath);
            if (!ps)
            {
                ps = ScriptableObject.CreateInstance<UnityEngine.UIElements.PanelSettings>();
                AssetDatabase.CreateAsset(ps, PanelSettingsPath);
            }
            ps.themeStyleSheet = theme;
            ps.scaleMode = UnityEngine.UIElements.PanelScaleMode.ScaleWithScreenSize;
            ps.referenceResolution = new Vector2Int(1920, 1080);
            ps.screenMatchMode = UnityEngine.UIElements.PanelScreenMatchMode.Shrink;
            ps.clearColor = true;
            ps.colorClearValue = new Color(0.984f, 0.957f, 0.918f);
            EditorUtility.SetDirty(ps);
            AssetDatabase.SaveAssets();
            return $"PanelSettings: {PanelSettingsPath}, theme: {(theme ? ThemePath : "MISSING")}";
        }

        /// <summary>Окно Game в редакторе → фиксированные 1920×1080 (для скриншотов и проверки раскладки).</summary>
        [MenuItem("Polka/Game View 1920x1080")]
        public static string SetGameView1080() => SetGameView(1920, 1080);

        [MenuItem("Polka/Game View 1366x768")]
        public static string SetGameView768() => SetGameView(1366, 768);

        public static string SetGameView(int w, int h)
        {
            var asm = typeof(Editor).Assembly;
            var sizesType = asm.GetType("UnityEditor.GameViewSizes");
            var single = typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
            var sizes = single.GetProperty("instance").GetValue(null);
            var group = sizesType.GetMethod("GetGroup").Invoke(sizes, new object[] { (int)GameViewSizeGroupType.Standalone });
            var gt = group.GetType();
            int total = (int)gt.GetMethod("GetTotalCount").Invoke(group, null);
            int index = -1;
            for (int i = 0; i < total; i++)
            {
                var sz = gt.GetMethod("GetGameViewSize").Invoke(group, new object[] { i });
                var st = sz.GetType();
                if ((int)st.GetProperty("width").GetValue(sz) == w && (int)st.GetProperty("height").GetValue(sz) == h &&
                    st.GetProperty("sizeType").GetValue(sz).ToString() == "FixedResolution") { index = i; break; }
            }
            if (index < 0)
            {
                var sizeType = asm.GetType("UnityEditor.GameViewSize");
                var kind = asm.GetType("UnityEditor.GameViewSizeType");
                var ctor = sizeType.GetConstructor(new[] { kind, typeof(int), typeof(int), typeof(string) });
                var size = ctor.Invoke(new object[] { System.Enum.Parse(kind, "FixedResolution"), w, h, $"Polka {w}x{h}" });
                gt.GetMethod("AddCustomSize").Invoke(group, new[] { size });
                index = (int)gt.GetMethod("GetTotalCount").Invoke(group, null) - 1;
            }
            var gvType = asm.GetType("UnityEditor.GameView");
            var gv = EditorWindow.GetWindow(gvType, false, null, false);
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            gvType.GetMethod("SizeSelectionCallback", flags).Invoke(gv, new object[] { index, null });
            return $"GameView {w}x{h} (index {index})";
        }
    }
}

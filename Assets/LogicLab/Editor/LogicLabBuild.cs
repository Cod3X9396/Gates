using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LogicLab.EditorTools
{
    /// <summary>
    /// One-click project setup and Windows build.
    ///   Menu:  Logic Lab > Build Windows .exe
    /// The finished game lands in  Builds/Windows/LogicLab.exe  (zip that whole folder to share it).
    /// Command line:  Unity.exe -batchmode -quit -projectPath . -executeMethod LogicLab.EditorTools.LogicLabBuild.BuildWindows
    /// </summary>
    [InitializeOnLoad]
    public static class LogicLabBuild
    {
        const string ScenePath = "Assets/Scenes/Main.unity";
        const string IconPath = "Assets/LogicLab/Icon.png";
        const string OutputDir = "Builds/Windows";
        const string ExeName = "LogicLab.exe";

        static LogicLabBuild()
        {
            // Run once the editor has finished loading.
            EditorApplication.delayCall += () =>
            {
                if (Application.isBatchMode) return;
                ApplyPlayerSettings();
                FixInputHandling(askToRestart: true);
            };
        }

        // ---------------------------------------------------------------- menu items

        [MenuItem("Logic Lab/Build Windows .exe", priority = 1)]
        public static void BuildWindowsMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var report = Build();
            if (report != null && report.summary.result == BuildResult.Succeeded)
            {
                if (EditorUtility.DisplayDialog("Logic Lab", $"Build finished!\n\n{Path.GetFullPath(OutputDir)}\\{ExeName}\n\n" +
                        "To share the game, zip the whole Windows folder (the .exe needs the files next to it).",
                        "Show in Explorer", "OK"))
                    EditorUtility.RevealInFinder(Path.Combine(OutputDir, ExeName));
            }
            else
            {
                EditorUtility.DisplayDialog("Logic Lab", "The build failed. Check the Console window for the red error messages.", "OK");
            }
        }

        [MenuItem("Logic Lab/Open Builds Folder", priority = 2)]
        static void OpenBuildsFolder()
        {
            Directory.CreateDirectory(OutputDir);
            EditorUtility.RevealInFinder(OutputDir + "/");
        }

        [MenuItem("Logic Lab/Open Save Folder", priority = 3)]
        static void OpenSaveFolder() => EditorUtility.RevealInFinder(Application.persistentDataPath + "/");

        [MenuItem("Logic Lab/Fix Project Settings", priority = 20)]
        static void FixSettingsMenu()
        {
            ApplyPlayerSettings();
            EnsureScene();
            if (!FixInputHandling(askToRestart: true))
                EditorUtility.DisplayDialog("Logic Lab", "Project settings look good.", "OK");
        }

        /// <summary>Entry point for command-line builds.</summary>
        public static void BuildWindows()
        {
            var report = Build();
            if (Application.isBatchMode)
                EditorApplication.Exit(report != null && report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }

        // ---------------------------------------------------------------- the build

        static BuildReport Build()
        {
            ApplyPlayerSettings();
            FixInputHandling(askToRestart: false);
            EnsureScene();

            Directory.CreateDirectory(OutputDir);
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = Path.Combine(OutputDir, ExeName),
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(options);
            var s = report.summary;
            Debug.Log($"[Logic Lab] Build {s.result}: {Path.GetFullPath(options.locationPathName)} " +
                      $"({s.totalSize / (1024 * 1024)} MB, {s.totalErrors} errors, {s.totalTime.TotalSeconds:0}s)");
            return report;
        }

        static void ApplyPlayerSettings()
        {
            // Company + product name decide where saves live (AppData\LocalLow\<company>\<product>),
            // so set them once and keep them the same between the editor and the .exe.
            if (PlayerSettings.companyName == "DefaultCompany" || string.IsNullOrEmpty(PlayerSettings.companyName))
                PlayerSettings.companyName = "LogicLab";
            if (PlayerSettings.productName != "Logic Lab") PlayerSettings.productName = "Logic Lab";
            if (string.IsNullOrEmpty(PlayerSettings.bundleVersion) || PlayerSettings.bundleVersion == "0.1")
                PlayerSettings.bundleVersion = "1.0.0";

            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.visibleInBackground = true;
            PlayerSettings.colorSpace = ColorSpace.Gamma;
            PlayerSettings.SplashScreen.backgroundColor = new Color(0.075f, 0.085f, 0.115f);

            EnsureIcon();
        }

        /// <summary>
        /// The game reads the keyboard and mouse with Unity's classic Input Manager.
        /// New Unity 6 projects can be set to the new Input System only, so switch to "Both".
        /// Returns true if it had to change something.
        /// </summary>
        static bool FixInputHandling(bool askToRestart)
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets == null || assets.Length == 0) return false;
            var so = new SerializedObject(assets[0]);
            var prop = so.FindProperty("activeInputHandler");
            if (prop == null || prop.intValue != 1) return false; // 0 = old, 1 = new only, 2 = both

            prop.intValue = 2;
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            Debug.Log("[Logic Lab] Set Active Input Handling to \"Both\" so the game can read the mouse and keyboard.");
            if (askToRestart && EditorUtility.DisplayDialog("Logic Lab",
                    "Logic Lab switched \"Active Input Handling\" to \"Both\" so the game can read your mouse and keyboard.\n\n" +
                    "Unity needs to restart for this to take effect.", "Restart now", "Later"))
                EditorApplication.OpenProject(Directory.GetCurrentDirectory());
            return true;
        }

        /// <summary>The build needs one scene. The game builds itself from code, so an empty scene is enough.</summary>
        static void EnsureScene()
        {
            if (!File.Exists(ScenePath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
                var setup = Application.isBatchMode ? NewSceneMode.Single : NewSceneMode.Additive;
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, setup);
                EditorSceneManager.SaveScene(scene, ScenePath);
                if (setup == NewSceneMode.Additive) EditorSceneManager.CloseScene(scene, true);
                AssetDatabase.Refresh();
            }
            var scenes = EditorBuildSettings.scenes;
            if (scenes.Length != 1 || scenes[0].path != ScenePath || !scenes[0].enabled)
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        // ---------------------------------------------------------------- icon

        static void EnsureIcon()
        {
            if (!File.Exists(IconPath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(IconPath));
                File.WriteAllBytes(IconPath, DrawIcon(256).EncodeToPNG());
                AssetDatabase.ImportAsset(IconPath);
            }
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            if (icon == null) return;
            var current = PlayerSettings.GetIcons(NamedBuildTarget.Unknown, IconKind.Any);
            if (current.Length == 1 && current[0] == icon) return;
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
        }

        /// <summary>Draws the app icon: a glowing green AND gate with wires, on a dark rounded square.</summary>
        static Texture2D DrawIcon(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color[size * size];
            var bg = new Color(0.11f, 0.125f, 0.17f);
            var green = new Color(0.36f, 1f, 0.58f);
            var dim = new Color(0.32f, 0.36f, 0.46f);
            float s = size;
            float r = s * 0.18f;

            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f;
                    // rounded square background
                    float cx = Mathf.Clamp(fx, r, s - r), cy = Mathf.Clamp(fy, r, s - r);
                    float corner = Mathf.Clamp01(r - Vector2.Distance(new Vector2(fx, fy), new Vector2(cx, cy)) + 0.5f);
                    Color c = bg;
                    c.a = corner;

                    float u = fx / s, v = fy / s;
                    // input wires (one ON, one OFF) and output wire
                    if (Mathf.Abs(v - 0.62f) < 0.028f && u > 0.1f && u < 0.36f) c = Over(c, green);
                    if (Mathf.Abs(v - 0.38f) < 0.028f && u > 0.1f && u < 0.36f) c = Over(c, dim);
                    if (Mathf.Abs(v - 0.5f) < 0.028f && u > 0.7f && u < 0.9f) c = Over(c, green);

                    // AND gate body: a rectangle with a half-disc on the right
                    bool body = (u >= 0.34f && u <= 0.5f && v >= 0.28f && v <= 0.72f) ||
                                (u > 0.5f && Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) <= 0.22f);
                    bool inner = (u >= 0.37f && u <= 0.5f && v >= 0.31f && v <= 0.69f) ||
                                 (u > 0.5f && Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) <= 0.19f);
                    if (body) c = Over(c, inner ? new Color(0.2f, 0.45f, 0.32f) : green);

                    // soft glow around the output
                    float glow = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(u, v), new Vector2(0.9f, 0.5f)) / 0.12f);
                    if (glow > 0f) c = Over(c, new Color(green.r, green.g, green.b, glow * glow * 0.9f));

                    c.a = Mathf.Min(c.a, corner);
                    px[y * size + x] = c;
                }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        static Color Over(Color under, Color over)
        {
            float a = over.a;
            return new Color(Mathf.Lerp(under.r, over.r, a), Mathf.Lerp(under.g, over.g, a), Mathf.Lerp(under.b, over.b, a), Mathf.Max(under.a, a));
        }
    }
}

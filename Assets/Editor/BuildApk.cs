using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Lullbreakers.EditorTools
{
    /// <summary>Construit l'APK : <c>Unity -batchmode -quit -projectPath . -executeMethod Lullbreakers.EditorTools.BuildApk.Build</c>.</summary>
    public static class BuildApk
    {
        private const string ScenePath = "Assets/Scenes/Main.unity";
        private const string OutputPath = "Builds/Lullbreakers.apk";
        private const string ApplicationId = "com.altaxia.lullbreakers";
        private const int MinSdk = 24;

        public static void Build()
        {
            ConfigurePlayer();
            WriteBuildInfo();
            EnsureAlwaysIncludedShaders();
            EnsureScene();
            Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = OutputPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            Debug.Log($"[BuildApk] {summary.result}, {summary.totalSize / 1024} Ko, {summary.totalErrors} erreurs -> {summary.outputPath}");
            if (summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        /// <summary>Version et date de l'APK, lues par l'écran de chargement et l'aide (Resources/BuildInfo.txt, hors git).</summary>
        private static void WriteBuildInfo()
        {
            File.WriteAllText("Assets/Resources/BuildInfo.txt", $"v{PlayerSettings.bundleVersion} build {DateTime.Now:yyyy-MM-dd HH:mm}");
            AssetDatabase.Refresh();
        }

        private static void ConfigurePlayer()
        {
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget(), ApplicationId);
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)MinSdk;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget(), ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            EditorUserBuildSettings.buildAppBundle = false;
        }

        /// <summary>
        /// L'interface est créée à l'exécution : aucune scène ni ressource ne référence <c>UI/Default</c>,
        /// que le build retire alors (écran rose). On l'inscrit dans les shaders toujours inclus.
        /// </summary>
        private static void EnsureAlwaysIncludedShaders()
        {
            var graphics = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0];
            var settings = new SerializedObject(graphics);
            SerializedProperty list = settings.FindProperty("m_AlwaysIncludedShaders");
            foreach (string name in new[] { "UI/Default", "Sprites/Default" })
            {
                Shader shader = Shader.Find(name);
                if (shader == null) throw new InvalidOperationException($"Shader introuvable : {name}");
                bool present = false;
                for (int i = 0; i < list.arraySize; i++)
                    if (list.GetArrayElementAtIndex(i).objectReferenceValue == shader) present = true;
                if (present) continue;
                list.InsertArrayElementAtIndex(list.arraySize);
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = shader;
            }
            settings.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        private static UnityEditor.Build.NamedBuildTarget NamedBuildTarget() => UnityEditor.Build.NamedBuildTarget.Android;

        private static void EnsureScene()
        {
            if (!File.Exists(ScenePath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
        }
    }
}

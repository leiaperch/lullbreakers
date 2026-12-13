using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Lullbreakers.EditorTools
{
    /// <summary>
    /// <c>Build</c> construit l'APK de test avec les identifiants AdMob de test ; <c>BuildRelease</c> construit l'AAB signé de sortie
    /// (voir HANDOFF.md, « Build de sortie »). Commande : <c>Unity -batchmode -quit -projectPath . -executeMethod Lullbreakers.EditorTools.BuildApk.Build</c>.
    /// </summary>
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
            SetAdMobAppId(TestAdMobAppId);
            WriteRewardedUnit(null);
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

        /// <summary>ID d'application AdMob de TEST de Google, imposé aux builds de test.</summary>
        private const string TestAdMobAppId = "ca-app-pub-3940256099942544~3347511713";

        private const string AdMobSettingsPath = "Assets/GoogleMobileAds/Resources/GoogleMobileAdsSettings.asset";
        private const string RewardedUnitFile = "Assets/Resources/AdMobUnit.txt";

        /// <summary>Écrit l'ID d'application AdMob dans les réglages du plugin, d'où il passe dans le manifeste.</summary>
        private static void SetAdMobAppId(string appId)
        {
            var asset = AssetDatabase.LoadMainAssetAtPath(AdMobSettingsPath);
            if (asset == null)
            {
                // LoadInstance est interne au paquet : il crée l'asset s'il manque.
                var type = Type.GetType("GoogleMobileAds.Editor.GoogleMobileAdsSettings, GoogleMobileAds.Editor");
                var load = type?.GetMethod("LoadInstance", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                asset = load?.Invoke(null, null) as UnityEngine.Object;
            }
            if (asset == null) throw new InvalidOperationException("GoogleMobileAdsSettings introuvable : l'ID d'application AdMob ne peut pas être réglé.");
            var settings = new SerializedObject(asset);
            var id = settings.FindProperty("adMobAndroidAppId");
            if (id == null) throw new InvalidOperationException("Champ adMobAndroidAppId introuvable dans GoogleMobileAdsSettings.");
            if (id.stringValue == appId) return;
            id.stringValue = appId;
            settings.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        /// <summary>Écrit le bloc de pub récompensée de production, lu à l'exécution par <c>AdMobIds</c> ; null supprime le fichier (blocs de test).</summary>
        private static void WriteRewardedUnit(string unitId)
        {
            if (unitId == null)
            {
                if (File.Exists(RewardedUnitFile)) AssetDatabase.DeleteAsset(RewardedUnitFile);
                return;
            }
            File.WriteAllText(RewardedUnitFile, unitId);
            AssetDatabase.Refresh();
        }

        // ---- Build de sortie ------------------------------------------------------------------------------------

        private const string ReleaseOutputPath = "Builds/Release/Lullbreakers.aab";
        private const string DefaultReleaseConfig = "Assets/Editor/Release/admob-release.json";
        private const string ReleaseConfigVariable = "LB_RELEASE_CONFIG";
        private const int TargetSdk = 36;
        private const string VersionCodeArgument = "-lbVersionCode";
        private const string VersionNameArgument = "-lbVersionName";
        private const string KeystorePathVariable = "LB_KEYSTORE_PATH";
        private const string KeystorePassVariable = "LB_KEYSTORE_PASS";
        private const string KeyAliasVariable = "LB_KEY_ALIAS";
        private const string KeyPassVariable = "LB_KEY_PASS";
        private const string GoogleTestPublisher = "3940256099942544";
        private const string PlaceholderPrefix = "REMPLACER";
        private const string MergedManifest = "Library/Bee/Android/Prj/IL2CPP/Gradle/launcher/build/intermediates/packaged_manifests/release/processReleaseManifestForPackage/AndroidManifest.xml";
        private static readonly Regex AppIdPattern = new Regex(@"^ca-app-pub-\d{16}~\d{10}$");
        private static readonly Regex UnitIdPattern = new Regex(@"^ca-app-pub-\d{16}/\d{10}$");

        /// <summary>Permissions que le jeu demande lui-même.</summary>
        private static readonly string[] ExpectedPermissions =
        {
            "android.permission.INTERNET", "android.permission.ACCESS_NETWORK_STATE",
            "com.google.android.gms.permission.AD_ID", "com.android.vending.BILLING",
        };

        /// <summary>Permissions ajoutées par Unity (vibration) et par les bibliothèques Google (publicité, Play Services), connues et acceptées.</summary>
        private static readonly string[] KnownExtraPermissions =
        {
            "android.permission.VIBRATE", "android.permission.WAKE_LOCK", "android.permission.FOREGROUND_SERVICE",
            "android.permission.ACCESS_ADSERVICES_AD_ID", "android.permission.ACCESS_ADSERVICES_ATTRIBUTION",
            "android.permission.ACCESS_ADSERVICES_TOPICS",
        };

        [Serializable]
        private sealed class ReleaseConfig
        {
            public string appId;
            public string rewardedUnitId;
        }

        /// <summary>
        /// AAB signé pour Google Play : IL2CPP, ARM64, API 36, identifiants AdMob de production, aucune option de développement.
        /// Variables : LB_KEYSTORE_PATH, LB_KEYSTORE_PASS, LB_KEY_ALIAS, LB_KEY_PASS. Arguments : -lbVersionCode N (sinon le code actuel + 1), -lbVersionName X.
        /// </summary>
        public static void BuildRelease()
        {
            string previousAppId = null;
            try
            {
                var signing = ReadSigning();
                var config = ReadReleaseConfig();
                ConfigurePlayer();
                ConfigureRelease(signing);
                WriteBuildInfo();
                EnsureAlwaysIncludedShaders();
                previousAppId = TestAdMobAppId;
                SetAdMobAppId(config.appId);
                WriteRewardedUnit(config.rewardedUnitId);
                EnsureScene();
                Directory.CreateDirectory(Path.GetDirectoryName(ReleaseOutputPath));
                var options = new BuildPlayerOptions
                {
                    scenes = new[] { ScenePath },
                    locationPathName = ReleaseOutputPath,
                    target = BuildTarget.Android,
                    targetGroup = BuildTargetGroup.Android,
                    options = BuildOptions.None,
                };
                var summary = BuildPipeline.BuildPlayer(options).summary;
                Debug.Log($"[BuildRelease] {summary.result}, {summary.totalSize / 1024} Ko, {summary.totalErrors} erreurs -> {summary.outputPath}");
                if (summary.result != BuildResult.Succeeded) throw new InvalidOperationException("La construction a échoué.");
                CheckMergedManifest(config.appId);
                Debug.Log($"[BuildRelease] code de version {PlayerSettings.Android.bundleVersionCode}, version {PlayerSettings.bundleVersion}");
            }
            catch (Exception e)
            {
                Debug.LogError("[BuildRelease] ECHEC : " + e.Message);
                EditorApplication.Exit(1);
            }
            finally
            {
                ClearSigning();
                if (previousAppId != null) SetAdMobAppId(previousAppId);
                WriteRewardedUnit(null);
                AssetDatabase.SaveAssets();
            }
        }

        private sealed class Signing
        {
            public string Path, StorePass, Alias, KeyPass;
        }

        private static Signing ReadSigning()
        {
            string Var(string name) => Environment.GetEnvironmentVariable(name);
            var missing = new[] { KeystorePathVariable, KeystorePassVariable, KeyAliasVariable, KeyPassVariable }.Where(n => string.IsNullOrEmpty(Var(n))).ToList();
            if (missing.Count > 0) throw new InvalidOperationException("Variables de signature manquantes : " + string.Join(", ", missing));
            string path = Var(KeystorePathVariable);
            if (!File.Exists(path)) throw new InvalidOperationException($"{KeystorePathVariable} ne désigne aucun fichier : {path}");
            return new Signing { Path = path, StorePass = Var(KeystorePassVariable), Alias = Var(KeyAliasVariable), KeyPass = Var(KeyPassVariable) };
        }

        private static ReleaseConfig ReadReleaseConfig()
        {
            string path = Environment.GetEnvironmentVariable(ReleaseConfigVariable);
            if (string.IsNullOrEmpty(path)) path = DefaultReleaseConfig;
            if (!File.Exists(path)) throw new InvalidOperationException($"Fichier d'identifiants AdMob introuvable : {path}");
            var config = JsonUtility.FromJson<ReleaseConfig>(File.ReadAllText(path));
            Validate("appId", config?.appId, AppIdPattern, "ca-app-pub-XXXXXXXXXXXXXXXX~XXXXXXXXXX", path);
            Validate("rewardedUnitId", config.rewardedUnitId, UnitIdPattern, "ca-app-pub-XXXXXXXXXXXXXXXX/XXXXXXXXXX", path);
            return config;
        }

        private static void Validate(string field, string value, Regex pattern, string format, string path)
        {
            if (string.IsNullOrWhiteSpace(value) || value.StartsWith(PlaceholderPrefix))
                throw new InvalidOperationException($"{field} est encore une valeur factice dans {path} : renseigner l'identifiant du compte AdMob.");
            if (!pattern.IsMatch(value)) throw new InvalidOperationException($"{field} n'a pas le format {format} : {value}");
            if (value.Contains(GoogleTestPublisher)) throw new InvalidOperationException($"{field} est un identifiant de test de Google : {value}");
        }

        /// <summary>Réglages propres au build de sortie ; la signature est effacée à la fin par <see cref="ClearSigning"/>.</summary>
        private static void ConfigureRelease(Signing signing)
        {
            EditorUserBuildSettings.buildAppBundle = true;
            EditorUserBuildSettings.development = false;
            EditorUserBuildSettings.allowDebugging = false;
            EditorUserBuildSettings.connectProfiler = false;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)TargetSdk;
            PlayerSettings.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
            PlayerSettings.SetStackTraceLogType(LogType.Warning, StackTraceLogType.None);
            PlayerSettings.Android.bundleVersionCode = ArgumentValue(VersionCodeArgument, out string code) ? ParseVersionCode(code) : PlayerSettings.Android.bundleVersionCode + 1;
            if (ArgumentValue(VersionNameArgument, out string name)) PlayerSettings.bundleVersion = name;
            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = signing.Path;
            PlayerSettings.Android.keystorePass = signing.StorePass;
            PlayerSettings.Android.keyaliasName = signing.Alias;
            PlayerSettings.Android.keyaliasPass = signing.KeyPass;
        }

        /// <summary>Retire la signature et les réglages propres au build de sortie : aucun mot de passe ni changement de traces ne doit rester dans ProjectSettings.</summary>
        private static void ClearSigning()
        {
            PlayerSettings.SetStackTraceLogType(LogType.Log, StackTraceLogType.ScriptOnly);
            PlayerSettings.SetStackTraceLogType(LogType.Warning, StackTraceLogType.ScriptOnly);
            PlayerSettings.Android.useCustomKeystore = false;
            PlayerSettings.Android.keystoreName = "";
            PlayerSettings.Android.keystorePass = "";
            PlayerSettings.Android.keyaliasName = "";
            PlayerSettings.Android.keyaliasPass = "";
        }

        private static bool ArgumentValue(string name, out string value)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            value = i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
            return value != null;
        }

        private static int ParseVersionCode(string text)
        {
            if (!int.TryParse(text, out int code) || code < 1) throw new InvalidOperationException($"{VersionCodeArgument} attend un entier d'au moins 1 : {text}");
            return code;
        }

        /// <summary>Relit le manifeste fusionné : l'ID d'application AdMob doit être celui de la config, et toute permission inconnue est signalée.</summary>
        private static void CheckMergedManifest(string appId)
        {
            if (!File.Exists(MergedManifest)) throw new InvalidOperationException("Manifeste fusionné introuvable : " + MergedManifest);
            string xml = File.ReadAllText(MergedManifest);
            var match = Regex.Match(xml, "com\\.google\\.android\\.gms\\.ads\\.APPLICATION_ID\"[^>]*android:value=\"([^\"]*)\"");
            if (!match.Success) throw new InvalidOperationException("ID d'application AdMob absent du manifeste fusionné.");
            if (match.Groups[1].Value != appId) throw new InvalidOperationException($"ID d'application AdMob du manifeste ({match.Groups[1].Value}) différent de la config ({appId}).");
            var permissions = Regex.Matches(xml, "<uses-permission[^>]*android:name=\"([^\"]*)\"").Cast<Match>().Select(m => m.Groups[1].Value).ToList();
            Debug.Log("[BuildRelease] permissions : " + string.Join(", ", permissions));
            var unknown = permissions.Where(p => !ExpectedPermissions.Contains(p) && !KnownExtraPermissions.Contains(p) && !p.EndsWith(".DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION")).ToList();
            var absent = ExpectedPermissions.Where(p => !permissions.Contains(p)).ToList();
            if (unknown.Count > 0) throw new InvalidOperationException("Permissions inattendues : " + string.Join(", ", unknown));
            if (absent.Count > 0) throw new InvalidOperationException("Permissions attendues absentes : " + string.Join(", ", absent));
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

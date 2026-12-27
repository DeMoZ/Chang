using System.IO;
using Chang.Resources;
using Unity.Android.Types;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Chang.Editor.Build
{
    public static class AndroidBuild
    {
        public const string OutputFolder = "Builds/Android";
        private const string ApkRoot = "Chang/Build/Android APK ";

        [MenuItem(ApkRoot + "(dev)")]
        private static void BuildDev() => Build(AppEnvironment.Dev, BuildOptions.Development);

        [MenuItem(ApkRoot + "(staging)")]
        private static void BuildStaging() => Build(AppEnvironment.Staging, BuildOptions.None);

        [MenuItem(ApkRoot + "(production)")]
        private static void BuildProduction() => Build(AppEnvironment.Production, BuildOptions.None);

        [MenuItem("Chang/Build/Android AAB (production)")]
        private static void BuildProductionAab() => Build(AppEnvironment.Production, BuildOptions.None, buildAppBundle: true);

        [MenuItem("Chang/Build/Increment Android Version Code")]
        private static void IncrementVersionCode()
        {
            int previous = PlayerSettings.Android.bundleVersionCode;
            int next = ComputeNextVersionCode(previous);
            PlayerSettings.Android.bundleVersionCode = next;
            AssetDatabase.SaveAssets();
            Debug.Log($"AndroidBuild: AndroidBundleVersionCode incremented from {previous} to {next}");
        }

        internal static string GetOutputPath(string version, string environment, bool buildAppBundle)
        {
            string ext = buildAppBundle ? "aab" : "apk";
            return $"{OutputFolder}/Chang-{version}-{environment}.{ext}";
        }

        internal static int ComputeNextVersionCode(int current) => current < 1 ? 1 : current + 1;

        public static bool Build(string environment, BuildOptions options, bool buildAppBundle = false)
        {
            if (!AndroidKeystorePassword.TryFill())
            {
                return false;
            }

            string version = PlayerSettings.bundleVersion;
            int versionCode = PlayerSettings.Android.bundleVersionCode;
            string path = GetOutputPath(version, environment, buildAppBundle);
            Directory.CreateDirectory(OutputFolder);

            bool previousBuildAppBundle = EditorUserBuildSettings.buildAppBundle;
            DebugSymbolLevel previousSymbolLevel = UserBuildSettings.DebugSymbols.level;
            DebugSymbolFormat previousSymbolFormat = UserBuildSettings.DebugSymbols.format;

            BuildReport report;
            try
            {
                EditorUserBuildSettings.buildAppBundle = buildAppBundle;
                if (buildAppBundle)
                {
                    UserBuildSettings.DebugSymbols.level = DebugSymbolLevel.SymbolTable;
                    UserBuildSettings.DebugSymbols.format = DebugSymbolFormat.Zip;
                }
                else
                {
                    UserBuildSettings.DebugSymbols.level = DebugSymbolLevel.None;
                }

                var buildOptions = new BuildPlayerOptions
                {
                    scenes = EditorBuildSettingsScene.GetActiveSceneList(EditorBuildSettings.scenes),
                    locationPathName = path,
                    target = BuildTarget.Android,
                    options = options,
                };

                PlayerBuildEnvironment.Next = environment;
                report = BuildPipeline.BuildPlayer(buildOptions);
            }
            finally
            {
                PlayerBuildEnvironment.Next = null;
                EditorUserBuildSettings.buildAppBundle = previousBuildAppBundle;
                UserBuildSettings.DebugSymbols.level = previousSymbolLevel;
                UserBuildSettings.DebugSymbols.format = previousSymbolFormat;
            }

            if (report.summary.result != BuildResult.Succeeded)
            {
                Debug.LogError($"Android build failed: {report.summary.result}, errors: {report.summary.totalErrors}");
                return false;
            }

            string hint = buildAppBundle
                ? $"Validate: bundletool validate --bundle=\"{path}\"\n" +
                  $"Verify: jarsigner -verify -verbose -certs \"{path}\""
                : $"Install: adb install -r \"{path}\"";
            Debug.Log($"Android {(buildAppBundle ? "AAB" : "APK")} build {version} (versionCode {versionCode}) for {environment} done: {Path.GetFullPath(path)}\n{hint}");
            return true;
        }
    }
}

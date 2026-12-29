using System.IO;
using System.Text;
using System.Xml.Linq;
using Chang.Resources;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Chang.Editor.Build
{
    /// <summary>
    /// Android APK build for one environment: an app has no page hostname, so the environment (CCD content, Cloud Save)
    /// is written into the build (see <see cref="PlayerBuildEnvironment"/>). Release the Android content
    /// to that environment first (Chang/Content with the Android build target). See Docs/build-and-deploy.md.
    /// </summary>
    public static class AndroidBuild
    {
        public const string OutputFolder = "Builds/Android";
        private const string Root = "Chang/Build/Android APK ";

        [MenuItem(Root + "(dev)")]
        private static void BuildDev() => Build(AppEnvironment.Dev, BuildOptions.Development);

        [MenuItem(Root + "(staging)")]
        private static void BuildStaging() => Build(AppEnvironment.Staging, BuildOptions.None);

        [MenuItem(Root + "(production)")]
        private static void BuildProduction() => Build(AppEnvironment.Production, BuildOptions.None);

        public static bool Build(string environment, BuildOptions options)
        {
            if (!AndroidKeystorePassword.TryFill())
            {
                return false;
            }

            string path = $"{OutputFolder}/Chang-{PlayerSettings.bundleVersion}-{environment}.apk";
            Directory.CreateDirectory(OutputFolder);

            EditorUserBuildSettings.buildAppBundle = false;

            var buildOptions = new BuildPlayerOptions
            {
                scenes = EditorBuildSettingsScene.GetActiveSceneList(EditorBuildSettings.scenes),
                locationPathName = path,
                target = BuildTarget.Android,
                options = options,
            };

            BuildReport report;
            try
            {
                PlayerBuildEnvironment.Next = environment;
                report = BuildPipeline.BuildPlayer(buildOptions);
            }
            finally
            {
                PlayerBuildEnvironment.Next = null;
            }

            if (report.summary.result != BuildResult.Succeeded)
            {
                Debug.LogError($"Android build failed: {report.summary.result}, errors: {report.summary.totalErrors}");
                return false;
            }

            Debug.Log($"Android build {PlayerSettings.bundleVersion} for {environment} done: {Path.GetFullPath(path)}\n" +
                      $"Install: adb install -r \"{path}\"");
            return true;
        }

        internal static string EnableHardwareAcceleration(string manifestXml, out bool matched)
        {
            matched = false;
            var doc = XDocument.Parse(manifestXml, LoadOptions.PreserveWhitespace);
            var application = doc.Root?.Element("application");
            if (application == null)
            {
                return manifestXml;
            }

            XNamespace androidNs = "http://schemas.android.com/apk/res/android";
            bool changed = false;
            foreach (var activity in application.Elements("activity"))
            {
                string name = activity.Attribute(androidNs + "name")?.Value;
                if (name is "com.unity3d.player.UnityPlayerActivity" or "com.unity3d.player.UnityPlayerGameActivity")
                {
                    matched = true;
                    if (activity.Attribute(androidNs + "hardwareAccelerated")?.Value != "true")
                    {
                        activity.SetAttributeValue(androidNs + "hardwareAccelerated", "true");
                        changed = true;
                    }
                }
            }

            if (!changed)
            {
                return manifestXml;
            }

            using var stream = new MemoryStream();
            using (var writer = new StreamWriter(stream, new UTF8Encoding(false), 1024, leaveOpen: true))
            {
                doc.Save(writer, SaveOptions.DisableFormatting);
            }

            return Encoding.UTF8.GetString(stream.ToArray());
        }
    }

    internal sealed class AndroidWebViewManifestPostprocessor : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 1;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string manifestPath = Path.Combine(path, "src", "main", "AndroidManifest.xml");
            if (!File.Exists(manifestPath))
            {
                Debug.LogWarning($"{nameof(AndroidWebViewManifestPostprocessor)}: manifest not found at {manifestPath}");
                return;
            }

            string xml = File.ReadAllText(manifestPath, Encoding.UTF8);
            string updated = AndroidBuild.EnableHardwareAcceleration(xml, out bool matched);
            if (!matched)
            {
                Debug.LogWarning($"{nameof(AndroidWebViewManifestPostprocessor)}: no Unity activity updated in {manifestPath}");
                return;
            }

            if (updated != xml)
            {
                File.WriteAllText(manifestPath, updated, new UTF8Encoding(false));
            }
        }
    }
}

using System;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace Chang.Tests.EditMode
{
    public class BuildVersionCheckTests
    {
        private static Type GetBuildVersionCheckType()
        {
            Type type = Type.GetType("Chang.Services.BuildVersionCheckService, Assembly-CSharp");
            Assert.IsNotNull(type, "BuildVersionCheckService type");
            return type;
        }

        private static Type GetStoreLinksConfigType()
        {
            Type type = Type.GetType("Chang.Services.StoreLinksConfig, Assembly-CSharp");
            Assert.IsNotNull(type, "StoreLinksConfig type");
            return type;
        }

        private static Type GetContentReleaseType()
        {
            Type type = Type.GetType("Chang.Editor.Build.ContentRelease, Assembly-CSharp-Editor");
            Assert.IsNotNull(type, "ContentRelease type");
            return type;
        }

        private static bool ShouldCheckPlatform(RuntimePlatform platform, bool isEditor)
        {
            MethodInfo method = GetBuildVersionCheckType().GetMethod("ShouldCheckPlatform", BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(method, "ShouldCheckPlatform method");
            return (bool)method.Invoke(null, new object[] { platform, isEditor });
        }

        private static string ParseVersion(string json)
        {
            MethodInfo method = GetBuildVersionCheckType().GetMethod("ParseVersion", BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(method, "ParseVersion method");
            return (string)method.Invoke(null, new object[] { json });
        }

        private static bool IsMismatch(string currentVersion, string expectedVersion)
        {
            MethodInfo method = GetBuildVersionCheckType().GetMethod("IsMismatch", BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(method, "IsMismatch method");
            return (bool)method.Invoke(null, new object[] { currentVersion, expectedVersion });
        }

        private static string ResolveStoreUrl(RuntimePlatform platform, string bundleId, string androidOverride, string iosOverride)
        {
            MethodInfo method = GetStoreLinksConfigType().GetMethod("ResolveStoreUrl",
                BindingFlags.Public | BindingFlags.Static,
                null,
                new[] { typeof(RuntimePlatform), typeof(string), typeof(string), typeof(string) },
                null);
            Assert.IsNotNull(method, "ResolveStoreUrl method");
            return (string)method.Invoke(null, new object[] { platform, bundleId, androidOverride, iosOverride });
        }

        private static string SerializeVersionFile(string version)
        {
            MethodInfo method = GetContentReleaseType().GetMethod("SerializeVersionFile", BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(method, "SerializeVersionFile method");
            return (string)method.Invoke(null, new object[] { version });
        }

        private static string ComputeMd5Hex(byte[] bytes)
        {
            MethodInfo method = GetContentReleaseType().GetMethod("ComputeMd5Hex", BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(method, "ComputeMd5Hex method");
            return (string)method.Invoke(null, new object[] { bytes });
        }

        private static (byte[] bytes, long size, string md5) BuildVersionPayload(string version)
        {
            MethodInfo method = GetContentReleaseType().GetMethod("BuildVersionPayload", BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(method, "BuildVersionPayload method");
            return ((byte[], long, string))method.Invoke(null, new object[] { version });
        }

        [TestCase(RuntimePlatform.Android, false, true)]
        [TestCase(RuntimePlatform.IPhonePlayer, false, true)]
        [TestCase(RuntimePlatform.Android, true, false)]
        [TestCase(RuntimePlatform.IPhonePlayer, true, false)]
        [TestCase(RuntimePlatform.WebGLPlayer, false, false)]
        [TestCase(RuntimePlatform.OSXPlayer, false, false)]
        [TestCase(RuntimePlatform.WindowsPlayer, false, false)]
        [TestCase(RuntimePlatform.OSXEditor, true, false)]
        public void ShouldCheckPlatform_MatchesMobilePlayersOnly(RuntimePlatform platform, bool isEditor, bool expected)
        {
            Assert.AreEqual(expected, ShouldCheckPlatform(platform, isEditor));
        }

        [Test]
        public void ParseVersion_ExtractsAndTrimsValidJson()
        {
            Assert.AreEqual("0.1.3", ParseVersion("{\"version\":\"0.1.3\"}"));
            Assert.AreEqual("0.1.3", ParseVersion("{\"version\":\"  0.1.3  \"}"));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("{}")]
        [TestCase("{\"version\":\"\"}")]
        [TestCase("{\"version\":\"   \"}")]
        [TestCase("not-json")]
        public void ParseVersion_InvalidOrEmpty_ReturnsNull(string json)
        {
            Assert.IsNull(ParseVersion(json));
        }

        [TestCase("0.1.3", "0.1.3", false)]
        [TestCase(" 0.1.3 ", "0.1.3", false)]
        [TestCase("0.1.2", "0.1.3", true)]
        [TestCase("0.1.4", "0.1.3", true)]
        [TestCase("0.1.3", "", false)]
        [TestCase("0.1.3", "   ", false)]
        [TestCase("0.1.3", null, false)]
        public void IsMismatch_ComparesStrictlyWhenExpectedPresent(string current, string expected, bool mismatch)
        {
            Assert.AreEqual(mismatch, IsMismatch(current, expected));
        }

        [Test]
        public void ResolveStoreUrl_AndroidUsesDefaultOrOverride()
        {
            Assert.AreEqual(
                "https://play.google.com/store/apps/details?id=com.roman.kolychev.Chang",
                ResolveStoreUrl(RuntimePlatform.Android, "com.roman.kolychev.Chang", "", ""));

            Assert.AreEqual(
                "https://play.google.com/store/apps/details?id=custom.id",
                ResolveStoreUrl(RuntimePlatform.Android, "com.roman.kolychev.Chang", "  https://play.google.com/store/apps/details?id=custom.id  ", ""));

            Assert.IsNull(ResolveStoreUrl(RuntimePlatform.Android, "   ", "", ""));
        }

        [Test]
        public void ResolveStoreUrl_IosReturnsOverrideOrNull()
        {
            Assert.IsNull(ResolveStoreUrl(RuntimePlatform.IPhonePlayer, "com.roman.kolychev.Chang", "", ""));
            Assert.IsNull(ResolveStoreUrl(RuntimePlatform.IPhonePlayer, "com.roman.kolychev.Chang", "", "   "));
            Assert.AreEqual(
                "https://apps.apple.com/app/id1234567890",
                ResolveStoreUrl(RuntimePlatform.IPhonePlayer, "com.roman.kolychev.Chang", "", "  https://apps.apple.com/app/id1234567890  "));
        }

        [TestCase(RuntimePlatform.WebGLPlayer)]
        [TestCase(RuntimePlatform.OSXPlayer)]
        [TestCase(RuntimePlatform.WindowsPlayer)]
        public void ResolveStoreUrl_NonMobileReturnsNull(RuntimePlatform platform)
        {
            Assert.IsNull(ResolveStoreUrl(platform, "com.roman.kolychev.Chang", "https://example.com/a", "https://example.com/i"));
        }

        [Test]
        public void ContentRelease_VersionPayload_HasExpectedJsonSizeAndMd5()
        {
            Assert.AreEqual("{\"version\":\"0.1.3\"}", SerializeVersionFile("0.1.3"));
            Assert.AreEqual("5d41402abc4b2a76b9719d911017c592", ComputeMd5Hex(Encoding.UTF8.GetBytes("hello")));

            var (bytes, size, md5) = BuildVersionPayload("0.1.3");
            string json = Encoding.UTF8.GetString(bytes);
            Assert.AreEqual("{\"version\":\"0.1.3\"}", json);
            Assert.AreEqual(bytes.LongLength, size);
            Assert.AreEqual(32, md5.Length);
            Assert.AreEqual(md5.ToLowerInvariant(), md5);
            Assert.AreEqual(ComputeMd5Hex(bytes), md5);
        }

        [Test]
        public void ContentRelease_BuildReleaseEntriesJson_ReplacesOldVersionJsonOnly()
        {
            MethodInfo method = GetContentReleaseType().GetMethod("BuildReleaseEntriesJson", BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(method, "BuildReleaseEntriesJson method");

            string json = (string)method.Invoke(null, new object[]
            {
                new[] { "e-cat", "e-old-ver", "e-bundle" },
                new[] { "v-cat", "v-old-ver", "v-bundle" },
                new[] { "catalog_0.1.3.json", "version.json", "base_abc.bundle" },
                "e-new-ver",
                "v-new-ver",
            });

            Assert.AreEqual(
                "{\"entries\":[{\"entryid\":\"e-cat\",\"versionid\":\"v-cat\"},{\"entryid\":\"e-bundle\",\"versionid\":\"v-bundle\"},{\"entryid\":\"e-new-ver\",\"versionid\":\"v-new-ver\"}]}",
                json);
        }

        [Test]
        public void ContentRelease_StripQuery_RemovesSignedUrlParameters()
        {
            MethodInfo method = GetContentReleaseType().GetMethod("StripQuery", BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(method, "StripQuery method");

            string sanitized = (string)method.Invoke(null, new object[]
            {
                "https://storage.googleapis.com/bucket/file?X-Goog-Signature=secret123&Expires=999",
            });

            Assert.AreEqual("https://storage.googleapis.com/bucket/file", sanitized);
            Assert.IsNull(method.Invoke(null, new object[] { null }));
        }
    }
}

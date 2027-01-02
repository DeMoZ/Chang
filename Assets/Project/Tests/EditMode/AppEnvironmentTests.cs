using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

namespace Chang.Tests.EditMode
{
    public class AppEnvironmentTests
    {
        private static readonly string[] Environments = { "dev", "staging", "production" };
        private static readonly string[] Platforms = { "WebGL", "Android", "StandaloneOSX", "iOS" };

        private static (bool found, string bucketId, string badge) TryGetCcd(string environment, string platform)
        {
            Type type = Type.GetType("Chang.Resources.AppEnvironment, Assembly-CSharp");
            Assert.IsNotNull(type, "AppEnvironment type");
            MethodInfo method = type.GetMethod("TryGetCcd", BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(method, "TryGetCcd method");
            var args = new object[] { environment, platform, null, null };
            bool found = (bool)method.Invoke(null, args);
            return (found, (string)args[2], (string)args[3]);
        }

        private static (bool found, string url) TryGetCcdEntryUrl(string cloudProjectId, string environment,
            string platform, string entryPath)
        {
            Type type = Type.GetType("Chang.Resources.AppEnvironment, Assembly-CSharp");
            Assert.IsNotNull(type, "AppEnvironment type");
            MethodInfo method = type.GetMethod(
                "TryGetCcdEntryUrl",
                BindingFlags.Public | BindingFlags.Static,
                null,
                new[] { typeof(string), typeof(string), typeof(string), typeof(string), typeof(string).MakeByRefType() },
                null);
            Assert.IsNotNull(method, "TryGetCcdEntryUrl method");
            var args = new object[] { cloudProjectId, environment, platform, entryPath, null };
            bool found = (bool)method.Invoke(null, args);
            return (found, (string)args[4]);
        }

        [Test]
        public void EveryEnvironmentAndPlatform_HasLiveBadgeAndGuidBucket(
            [ValueSource(nameof(Environments))] string environment,
            [ValueSource(nameof(Platforms))] string platform)
        {
            var (found, bucketId, badge) = TryGetCcd(environment, platform);

            Assert.IsTrue(found, $"{environment} {platform}");
            Assert.AreEqual("live", badge, $"{environment} {platform}");
            Assert.IsTrue(Guid.TryParse(bucketId, out _), $"{environment} {platform} bucket {bucketId}");
        }

        [Test]
        public void NoEnvironmentUsesLatestBadge()
        {
            foreach (string environment in Environments)
            {
                foreach (string platform in Platforms)
                {
                    Assert.AreNotEqual("latest", TryGetCcd(environment, platform).badge, $"{environment} {platform}");
                }
            }
        }

        [Test]
        public void EnvironmentsHaveDifferentBucketsPerPlatform([ValueSource(nameof(Platforms))] string platform)
        {
            string[] buckets = Environments.Select(e => TryGetCcd(e, platform).bucketId).ToArray();

            Assert.AreEqual(Environments.Length, buckets.Distinct().Count(), platform);
        }

        [Test]
        public void UnknownPlatform_IsNotFound()
        {
            Assert.IsFalse(TryGetCcd("dev", "Unknown").found);
        }

        [Test]
        public void TryGetCcdEntryUrl_BuildsExpectedUrlPerEnvironmentAndPlatform(
            [ValueSource(nameof(Environments))] string environment,
            [ValueSource(nameof(Platforms))] string platform)
        {
            var (_, bucketId, badge) = TryGetCcd(environment, platform);
            var (found, url) = TryGetCcdEntryUrl("proj-123", environment, platform, "version.json");

            Assert.IsTrue(found, $"{environment} {platform}");
            Assert.AreEqual(
                $"https://proj-123.client-api.unity3dusercontent.com/client_api/v1/environments/{environment}/buckets/{bucketId}/release_by_badge/{badge}/entry_by_path/content/?path=version.json",
                url);
        }

        [Test]
        public void TryGetCcdEntryUrl_EscapesEntryPath()
        {
            var (_, bucketId, badge) = TryGetCcd("dev", "Android");
            var (found, url) = TryGetCcdEntryUrl("proj-123", "dev", "Android", "folder/my file.json");

            Assert.IsTrue(found);
            Assert.AreEqual(
                $"https://proj-123.client-api.unity3dusercontent.com/client_api/v1/environments/dev/buckets/{bucketId}/release_by_badge/{badge}/entry_by_path/content/?path=folder%2Fmy%20file.json",
                url);
        }

        [Test]
        public void TryGetCcdEntryUrl_MissingInputsOrUnknownPlatform_ReturnsFalse()
        {
            Assert.IsFalse(TryGetCcdEntryUrl("", "dev", "Android", "version.json").found);
            Assert.IsFalse(TryGetCcdEntryUrl("proj-123", "dev", "Unknown", "version.json").found);
            Assert.IsFalse(TryGetCcdEntryUrl("proj-123", "unknown-env", "Android", "version.json").found);
            Assert.IsFalse(TryGetCcdEntryUrl("proj-123", "dev", "Android", "   ").found);
        }
    }
}

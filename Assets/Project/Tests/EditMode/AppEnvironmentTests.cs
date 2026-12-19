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
    }
}

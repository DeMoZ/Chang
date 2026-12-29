using Chang.Editor.Build;
using NUnit.Framework;

namespace Chang.Editor.Tests
{
    public class AndroidBuildTests
    {
        [TestCase("0.1.2", "dev", false, "Builds/Android/Chang-0.1.2-dev.apk")]
        [TestCase("0.1.2", "staging", false, "Builds/Android/Chang-0.1.2-staging.apk")]
        [TestCase("0.1.2", "production", false, "Builds/Android/Chang-0.1.2-production.apk")]
        [TestCase("0.1.2", "production", true, "Builds/Android/Chang-0.1.2-production.aab")]
        public void GetOutputPath_ReturnsExpectedPath(string version, string environment, bool buildAppBundle, string expected)
        {
            Assert.AreEqual(expected, AndroidBuild.GetOutputPath(version, environment, buildAppBundle));
        }

        [TestCase(1, 2)]
        [TestCase(42, 43)]
        [TestCase(0, 1)]
        [TestCase(-1, 1)]
        [TestCase(-100, 1)]
        public void ComputeNextVersionCode_ReturnsNextValidCode(int current, int expected)
        {
            Assert.AreEqual(expected, AndroidBuild.ComputeNextVersionCode(current));
        }
    }
}

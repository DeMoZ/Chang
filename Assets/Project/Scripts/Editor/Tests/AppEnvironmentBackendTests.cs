using Chang.Resources;
using NUnit.Framework;

namespace Chang.Editor.Tests
{
    public class AppEnvironmentBackendTests
    {
        [TestCase(AppEnvironment.Dev, "https://dev-api.kruchaang.win")]
        [TestCase(AppEnvironment.Staging, "https://api.kruchaang.win")]
        [TestCase(AppEnvironment.Production, "https://api.kruchaang.win")]
        public void GetBackendUrl_ReturnsExpectedEndpoint(string environment, string expectedUrl)
        {
            Assert.AreEqual(expectedUrl, AppEnvironment.GetBackendUrl(environment));
        }

        [Test]
        public void GetBackendUrl_UnknownEnvironment_FallsBackToDev()
        {
            Assert.AreEqual(AppEnvironment.DevBackendUrl, AppEnvironment.GetBackendUrl("unknown"));
            Assert.AreEqual(AppEnvironment.DevBackendUrl, AppEnvironment.GetBackendUrl(null));
        }

        [Test]
        public void BackendUrl_MatchesCurrentEnvironment()
        {
            Assert.AreEqual(AppEnvironment.GetBackendUrl(AppEnvironment.Current), AppEnvironment.BackendUrl);
        }
    }
}

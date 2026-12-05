using Chang.Resources;
using NUnit.Framework;

public class AppEnvironmentTests
{
    [TestCase(AppEnvironment.Dev, "https://dev-api.kruchaang.win")]
    [TestCase(AppEnvironment.Staging, "https://api.kruchaang.win")]
    [TestCase(AppEnvironment.Production, "https://api.kruchaang.win")]
    public void BackendUrl_ByEnvironment(string environmentName, string expected)
    {
        Assert.AreEqual(expected, AppEnvironment.GetBackendUrl(environmentName));
    }

    [TestCase(AppEnvironment.Dev, "https://content.kruchaang.win/dev/")]
    [TestCase(AppEnvironment.Staging, "https://content.kruchaang.win/staging/")]
    [TestCase(AppEnvironment.Production, "https://content.kruchaang.win/production/")]
    public void ContentUrl_ByEnvironment(string environmentName, string expected)
    {
        Assert.AreEqual(expected, AppEnvironment.GetContentUrl(environmentName));
    }

    [Test]
    public void UnknownEnvironment_ReturnsNull()
    {
        Assert.IsNull(AppEnvironment.GetBackendUrl("unknown"));
        Assert.IsNull(AppEnvironment.GetContentUrl("unknown"));
    }
}

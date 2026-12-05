using Chang.Games.Surfaces;
using NUnit.Framework;

public class GameSurfaceTests
{
    [TestCase("https://mytharmy.kruchaang.win/play?x=1#old", "https://mytharmy.kruchaang.win")]
    [TestCase("http://localhost:8081/index.html", "http://localhost:8081")]
    [TestCase("https://example.com:443/a", "https://example.com")]
    [TestCase("javascript:alert(1)", null)]
    [TestCase("not a url", null)]
    public void GetOrigin(string url, string expected)
    {
        Assert.AreEqual(expected, GameUrls.GetOrigin(url));
    }

    [Test]
    public void WithHostMarker_ReplacesFragment()
    {
        Assert.AreEqual("https://g.example/play#host=chang&v=1", GameUrls.WithHostMarker("https://g.example/play#old"));
    }

    [Test]
    public void BuildNavigateUrl_PutsEncodedValuesInFragment()
    {
        var url = GameUrls.BuildNavigateUrl("https://g.example/play", "a.b+c/d=", "dev", "https://kruchaang.win/#games");
        Assert.AreEqual("https://g.example/play#host=chang&v=1&token=a.b%2Bc%2Fd%3D&env=dev&return=https%3A%2F%2Fkruchaang.win%2F%23games", url);
        Assert.IsFalse(url.Contains("?"));
    }

    [Test]
    public void BuildReturnUrl_GamesAndGame()
    {
        Assert.AreEqual("https://kruchaang.win/#games", GameUrls.BuildReturnUrl("https://kruchaang.win/"));
        Assert.AreEqual("https://kruchaang.win/app#game=myth%20army", GameUrls.BuildReturnUrl("https://kruchaang.win/app#x", "myth army"));
    }

    [TestCase("#games", true, null)]
    [TestCase("#game=myth-army", true, "myth-army")]
    [TestCase("#game=myth%20army", true, "myth army")]
    [TestCase("#game=", false, null)]
    [TestCase("#other", false, null)]
    [TestCase("", false, null)]
    [TestCase(null, false, null)]
    public void ReturnRequest_Parse(string fragment, bool expectedRequest, string expectedGameId)
    {
        var request = GameReturnRequest.Parse(fragment);
        Assert.AreEqual(expectedRequest, request != null);
        if (request != null)
            Assert.AreEqual(expectedGameId, request.GameId);
    }

    [TestCase("#tgWebAppData=query_id%3DAA&tgWebAppVersion=7.0", true)]
    [TestCase("#tgWebAppPlatform=ios", true)]
    [TestCase("#foo=1&tgWebAppPlatform=android", true)]
    [TestCase("#games", false)]
    [TestCase("", false)]
    [TestCase(null, false)]
    public void IsTelegramHash(string hash, bool expected)
    {
        Assert.AreEqual(expected, GamePlatform.IsTelegramHash(hash));
    }
}

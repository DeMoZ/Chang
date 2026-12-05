using System.Collections.Generic;
using Chang.Games;
using Chang.Games.Surfaces;
using Newtonsoft.Json;
using NUnit.Framework;

public class GameCatalogTests
{
    private static GameCatalogEntry Entry(string id, int minHost, params string[] platforms) => new()
    {
        Id = id,
        Protocol = 1,
        MinHostProtocol = minHost,
        Platforms = new List<string>(platforms),
    };

    [Test]
    public void Filter_KeepsOnlyCurrentPlatform()
    {
        var entries = new[]
        {
            Entry("both", 1, GamePlatform.WebGL, GamePlatform.Telegram),
            Entry("android-only", 1, GamePlatform.Android),
        };

        Assert.AreEqual(new[] { "both" }, Ids(GameCatalog.Filter(entries, GamePlatform.Telegram, 1)));
        Assert.AreEqual(new[] { "android-only" }, Ids(GameCatalog.Filter(entries, GamePlatform.Android, 1)));
        Assert.IsEmpty(GameCatalog.Filter(entries, GamePlatform.Ios, 1));
    }

    [Test]
    public void Filter_DropsGamesNeedingNewerHost()
    {
        var entries = new[] { Entry("new", 2, GamePlatform.WebGL), Entry("old", 1, GamePlatform.WebGL) };

        Assert.AreEqual(new[] { "old" }, Ids(GameCatalog.Filter(entries, GamePlatform.WebGL, 1)));
        Assert.AreEqual(new[] { "new", "old" }, Ids(GameCatalog.Filter(entries, GamePlatform.WebGL, 2)));
    }

    [Test]
    public void Filter_KeepsCatalogOrderAndSkipsBrokenEntries()
    {
        var noPlatforms = Entry("no-platforms", 1);
        noPlatforms.Platforms = null;
        var entries = new[]
        {
            Entry("b", 1, GamePlatform.WebGL), null, noPlatforms, Entry("", 1, GamePlatform.WebGL), Entry("a", 1, GamePlatform.WebGL),
        };

        Assert.AreEqual(new[] { "b", "a" }, Ids(GameCatalog.Filter(entries, GamePlatform.WebGL, 1)));
    }

    [Test]
    public void Text_FallsBackToEnglish()
    {
        var texts = new Dictionary<string, string> { { "en", "Myth Army" }, { "ru", "Армия мифов" }, { "th", "" } };

        Assert.AreEqual("Армия мифов", GameCatalogEntry.GetText(texts, "ru"));
        Assert.AreEqual("Myth Army", GameCatalogEntry.GetText(texts, "de"));
        Assert.AreEqual("Myth Army", GameCatalogEntry.GetText(texts, "th"));
        Assert.AreEqual("Myth Army", GameCatalogEntry.GetText(texts, null));
        Assert.IsNull(GameCatalogEntry.GetText(null, "en"));
    }

    [TestCase("Russian", "ru")]
    [TestCase("ChineseTraditional", "zh-TW")]
    [TestCase("English", "en")]
    [TestCase("Unknown", "en")]
    public void LanguageCode_FromSheetLanguage(string sheetLanguage, string expected)
    {
        Assert.AreEqual(expected, GameLanguageCodes.Get(sheetLanguage));
    }

    [Test]
    public void Catalog_ParsesBackendJson()
    {
        const string json = "{\"schema\":1,\"games\":[{\"id\":\"myth-army\",\"iconUrl\":\"https://x/i.png\",\"title\":{\"en\":\"Myth Army\"},\"description\":{\"en\":\"d\"},\"url\":\"https://x\",\"protocol\":1,\"minHostProtocol\":1,\"platforms\":[\"webgl\"],\"webLaunchMode\":\"iframe\",\"products\":[\"p\"]}]}";

        var catalog = JsonConvert.DeserializeObject<GameCatalog>(json);

        Assert.AreEqual(1, catalog.Schema);
        Assert.AreEqual("myth-army", catalog.Games[0].Id);
        Assert.AreEqual("Myth Army", catalog.Games[0].GetTitle("th"));
        Assert.AreEqual("iframe", catalog.Games[0].WebLaunchMode);
    }

    private static string[] Ids(List<GameCatalogEntry> entries) => entries.ConvertAll(e => e.Id).ToArray();
}

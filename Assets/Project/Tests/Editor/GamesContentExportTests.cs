using System.Collections.Generic;
using System.IO;
using System.Linq;
using Chang.Editor.Content;
using Chang.Games.Contracts.Tests;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Word = Chang.Core.Word;

public class GamesContentExportTests
{
    private string _folder;

    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"games-content-{System.Guid.NewGuid():N}");
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, true);
        }
    }

    [Test]
    public void Export_EveryMediaPathExistsInOutput()
    {
        GamesContentExport.Result result = GamesContentExport.Export(_folder);
        JObject content = JObject.Parse(File.ReadAllText(Path.Combine(result.Directory, "base.json")));

        string[] media = GamesContentExport.CollectMedia(content);

        Assert.That(media, Is.Not.Empty);
        Assert.That(media.Where(path => !File.Exists(Path.Combine(result.Directory, path))), Is.Empty);
    }

    [Test]
    public void Export_MatchesContentBaseSchema()
    {
        GamesContentExport.Result result = GamesContentExport.Export(_folder);
        JObject content = JObject.Parse(File.ReadAllText(Path.Combine(result.Directory, "base.json")));
        var validator = JsonSchemaValidator.FromFile("Assets/Project/Tests/Editor/content-base.schema.json");

        Assert.That(validator.Validate(content), Is.Empty);
    }

    [Test]
    public void Schema_RejectsBrokenBase()
    {
        var validator = JsonSchemaValidator.FromFile("Assets/Project/Tests/Editor/content-base.schema.json");

        Assert.That(validator.Validate(JObject.Parse("{\"schema\":1,\"contentVersion\":\"XYZ\",\"learnLanguage\":\"th\",\"books\":{\"vocabulary\":[],\"sentences\":[]},\"words\":[{\"key\":\"a\"}],\"sentences\":[]}")), Is.Not.Empty);
    }

    [Test]
    public void Export_SameContentGivesSameVersion()
    {
        GamesContentExport.Result first = GamesContentExport.Export(_folder);
        GamesContentExport.Result second = GamesContentExport.Export(_folder);

        Assert.That(second.ContentVersion, Is.EqualTo(first.ContentVersion));
        Assert.That(first.ContentVersion, Has.Length.EqualTo(12));
        Assert.That(first.ContentVersion, Does.Match("^[0-9a-f]{12}$"));
    }

    [Test]
    public void Export_HasRequiredFields()
    {
        GamesContentExport.Result result = GamesContentExport.Export(_folder);
        JObject content = JObject.Parse(File.ReadAllText(Path.Combine(result.Directory, "base.json")));

        Assert.That((int)content["schema"], Is.EqualTo(GamesContentExport.SchemaVersion));
        Assert.That((string)content["contentVersion"], Is.EqualTo(result.ContentVersion));
        Assert.That((string)content["learnLanguage"], Is.EqualTo("th"));
        Assert.That(content["books"]["vocabulary"], Is.Not.Empty);
        Assert.That(content["books"]["sentences"], Is.Not.Empty);
        Assert.That(content["words"], Is.Not.Empty);
        Assert.That(content["sentences"], Is.Not.Empty);

        foreach (JToken word in content["words"])
        {
            Assert.That((string)word["key"], Is.Not.Empty);
            Assert.That(word["learnWord"], Is.Not.Null);
            Assert.That(word["phonetics"], Is.Not.Null);
            Assert.That(word["translations"], Is.Not.Null);
            Assert.That(word["media"], Is.Not.Null);
        }

        foreach (JToken sentence in content["sentences"])
        {
            Assert.That((string)sentence["key"], Is.Not.Empty);
            Assert.That(sentence["translations"], Is.Not.Null);
            Assert.That(sentence["words"], Is.Not.Empty);
            Assert.That(sentence["words"].All(w => w["wordKey"] != null && w["displayIndex"] != null && w["modifiers"] != null), Is.True);
        }

        Assert.That(content["words"].Any(w => w["translations"]["en"] != null && w["translations"]["ru"] != null), Is.True);
    }

    [Test]
    public void Build_OnlyListsExistingMedia()
    {
        var input = new GamesContentExport.Input
        {
            Words = new List<Word>
            {
                new() { WordKey = "Thai/Vocabulary/Fruits/Coconut", ImageKey = "Thai/Vocabulary/Fruits/Coconut", SoundKey = "Thai/Vocabulary/Fruits/Coconut", LearnWord = "a", Phonetics = "b" },
            },
            MediaExists = path => path == "SoundWords/Thai/Female/Fruits/Coconut.mp3",
        };

        JObject content = GamesContentExport.Build(input);

        Assert.That(GamesContentExport.CollectMedia(content), Is.EqualTo(new[] { "SoundWords/Thai/Female/Fruits/Coconut.mp3" }));
        Assert.That((string)content["words"][0]["media"]["sound"]["female"], Is.EqualTo("SoundWords/Thai/Female/Fruits/Coconut.mp3"));
        Assert.That(content["words"][0]["media"]["image"], Is.Null);
    }

    [Test]
    public void ComputeVersion_ChangesWithMediaHashAndIgnoresOrder()
    {
        var a = new KeyValuePair<string, string>("a.mp3", "1");
        var b = new KeyValuePair<string, string>("b.mp3", "2");

        string version = GamesContentExport.ComputeVersion("{}", new[] { a, b });

        Assert.That(GamesContentExport.ComputeVersion("{}", new[] { b, a }), Is.EqualTo(version));
        Assert.That(GamesContentExport.ComputeVersion("{}", new[] { a, new KeyValuePair<string, string>("b.mp3", "3") }), Is.Not.EqualTo(version));
        Assert.That(GamesContentExport.ComputeVersion("{ }", new[] { a, b }), Is.Not.EqualTo(version));
    }
}

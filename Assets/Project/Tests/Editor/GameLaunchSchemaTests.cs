using System.Collections.Generic;
using Chang.Games;
using Chang.Games.Contracts;
using Chang.Games.Contracts.Tests;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

public class GameLaunchSchemaTests
{
    [Test]
    public void LaunchBuiltByChang_MatchesProtocolSchema()
    {
        var validator = JsonSchemaValidator.FromFile("Assets/Project/Tests/Editor/Games/protocol.schema.json");
        var sent = new List<string>();
        var bridge = new GameBridge(sent.Add);
        SafeAreaPayload safeArea = GameLaunchPayload.ToSafeArea(new Rect(0, 34, 390, 780), 390, 844, 2f);

        bridge.SendLaunch(GameLaunchPayload.Build("jwt", "dev", "https://api.example.test", "https://content.example.test",
            "en", "th", "webgl", safeArea, false, false));

        Assert.That(validator.Validate(JToken.Parse(sent[0])), Is.Empty, sent[0]);
    }
}

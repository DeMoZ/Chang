using System;
using System.Text;
using Chang.Games;
using NUnit.Framework;
using UnityEngine;

public class GameLaunchTests
{
    private static string Jwt(string payloadJson)
    {
        string Encode(string text) => Convert.ToBase64String(Encoding.UTF8.GetBytes(text)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return $"{Encode("{\"alg\":\"none\"}")}.{Encode(payloadJson)}.sig";
    }

    [Test]
    public void GetExpiry_ReadsExpClaim()
    {
        DateTimeOffset? expiry = GameToken.GetExpiry(Jwt("{\"exp\":1800000000,\"sub\":\"p\"}"));
        Assert.AreEqual(DateTimeOffset.FromUnixTimeSeconds(1800000000), expiry);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("abc")]
    [TestCase("a.b.c")]
    public void GetExpiry_InvalidToken_ReturnsNull(string jwt)
    {
        Assert.IsNull(GameToken.GetExpiry(jwt));
    }

    [Test]
    public void GetExpiry_NoExpClaim_ReturnsNull()
    {
        Assert.IsNull(GameToken.GetExpiry(Jwt("{\"sub\":\"p\"}")));
    }

    [Test]
    public void ExpiresWithin_UsesThreshold()
    {
        DateTimeOffset now = DateTimeOffset.FromUnixTimeSeconds(1000000);
        string soon = Jwt($"{{\"exp\":{1000000 + 240}}}");
        string later = Jwt($"{{\"exp\":{1000000 + 360}}}");
        string past = Jwt($"{{\"exp\":{1000000 - 10}}}");

        Assert.IsTrue(GameToken.ExpiresWithin(soon, now, GameToken.RefreshThreshold));
        Assert.IsFalse(GameToken.ExpiresWithin(later, now, GameToken.RefreshThreshold));
        Assert.IsTrue(GameToken.ExpiresWithin(past, now, GameToken.RefreshThreshold));
        Assert.IsFalse(GameToken.ExpiresWithin("garbage", now, GameToken.RefreshThreshold));
    }

    [Test]
    public void HostPause_SetsValuesAndRestoresPrevious()
    {
        float timeScale = Time.timeScale;
        bool audioPause = AudioListener.pause;
        int frameRate = Application.targetFrameRate;
        var pause = new HostPause();
        try
        {
            Time.timeScale = 0.5f;
            Application.targetFrameRate = 30;

            pause.Pause();
            Assert.AreEqual(0f, Time.timeScale);
            Assert.IsTrue(AudioListener.pause);
            Assert.AreEqual(HostPause.PausedFrameRate, Application.targetFrameRate);

            pause.Pause();
            pause.Resume();
            Assert.AreEqual(0.5f, Time.timeScale);
            Assert.AreEqual(audioPause, AudioListener.pause);
            Assert.AreEqual(30, Application.targetFrameRate);

            pause.Resume();
            Assert.AreEqual(0.5f, Time.timeScale);
        }
        finally
        {
            pause.Resume();
            Time.timeScale = timeScale;
            AudioListener.pause = audioPause;
            Application.targetFrameRate = frameRate;
        }
    }

    [Test]
    public void ToSafeArea_ConvertsInsetsToCssPixels()
    {
        var area = GameLaunchPayload.ToSafeArea(new Rect(20, 40, 960, 1800), 1000, 1900, 2f);
        Assert.AreEqual(30f, area.Top);
        Assert.AreEqual(10f, area.Right);
        Assert.AreEqual(20f, area.Bottom);
        Assert.AreEqual(10f, area.Left);
    }

    [Test]
    public void Build_FillsAllFields()
    {
        var payload = GameLaunchPayload.Build("t", "dev", "https://api", "https://content/", "en", "th", "webgl", new Chang.Games.Contracts.SafeAreaPayload(), true, true);
        Assert.AreEqual("t", payload.Token);
        Assert.AreEqual("dev", payload.Env);
        Assert.AreEqual("https://api", payload.ApiUrl);
        Assert.AreEqual("https://content/", payload.ContentUrl);
        Assert.AreEqual("en", payload.UiLang);
        Assert.AreEqual("th", payload.LearnLang);
        Assert.AreEqual("webgl", payload.Platform);
        Assert.IsTrue(payload.Muted);
        Assert.IsTrue(payload.IsGuest);
    }
}

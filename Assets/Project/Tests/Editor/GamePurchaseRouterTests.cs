using System;
using System.Collections.Generic;
using System.Threading;
using Chang.Games;
using Chang.Games.Contracts;
using Chang.Resources;
using Chang.Services.Backend;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using NUnit.Framework;

public class GamePurchaseRouterTests
{
    private sealed class FakeBackendClient : BackendClient
    {
        public readonly List<(string Method, string Path, string BodyJson)> Calls = new();
        public Func<string, string, string, BackendResult<object>> Handler;

        public override UniTask<BackendResult<T>> SendAsync<T>(string method, string path, object body, bool authorized = true, CancellationToken ct = default)
        {
            string bodyJson = body != null ? JsonConvert.SerializeObject(body) : null;
            Calls.Add((method, path, bodyJson));
            BackendResult<object> raw = Handler(method, path, bodyJson);
            return UniTask.FromResult(new BackendResult<T>
            {
                IsSuccess = raw.IsSuccess,
                StatusCode = raw.StatusCode,
                Error = raw.Error,
            });
        }
    }

    [TestCase(AppEnvironment.Dev)]
    [TestCase(AppEnvironment.Production)]
    public void PurchaseAsync_Guest_ReturnsSigninNeededWithoutRequest(string env)
    {
        var fake = new FakeBackendClient();
        var router = new GamePurchaseRouter(fake, () => UniTask.FromResult(true), () => env);

        string outcome = router.PurchaseAsync("mytharmy.full").GetAwaiter().GetResult();

        Assert.AreEqual(PurchaseResults.SigninNeeded, outcome);
        Assert.IsEmpty(fake.Calls);
    }

    [Test]
    public void PurchaseAsync_DevSignedIn_PostsDevGrantAndReturnsSuccess()
    {
        var fake = new FakeBackendClient
        {
            Handler = (method, path, body) => new BackendResult<object> { IsSuccess = true, StatusCode = 200 },
        };
        var router = new GamePurchaseRouter(fake, () => UniTask.FromResult(false), () => AppEnvironment.Dev);

        string outcome = router.PurchaseAsync("mytharmy.full").GetAwaiter().GetResult();

        Assert.AreEqual(PurchaseResults.Success, outcome);
        Assert.AreEqual(1, fake.Calls.Count);
        Assert.AreEqual("POST", fake.Calls[0].Method);
        Assert.AreEqual("/v1/me/entitlements/dev-grant", fake.Calls[0].Path);
        Assert.AreEqual("{\"productId\":\"mytharmy.full\"}", fake.Calls[0].BodyJson);
    }

    [TestCase(AppEnvironment.Staging)]
    [TestCase(AppEnvironment.Production)]
    public void PurchaseAsync_NonDevSignedIn_ReturnsNotAvailableWithoutRequest(string env)
    {
        var fake = new FakeBackendClient();
        var router = new GamePurchaseRouter(fake, () => UniTask.FromResult(false), () => env);

        string outcome = router.PurchaseAsync("mytharmy.full").GetAwaiter().GetResult();

        Assert.AreEqual(PurchaseResults.NotAvailable, outcome);
        Assert.IsEmpty(fake.Calls);
    }

    [Test]
    public void PurchaseAsync_DevBackendSigninNeeded_ReturnsSigninNeeded()
    {
        var fake = new FakeBackendClient
        {
            Handler = (method, path, body) => new BackendResult<object>
            {
                IsSuccess = false,
                StatusCode = 403,
                Error = new BackendError { Code = "signin_needed", Message = "Sign-in required" },
            },
        };
        var router = new GamePurchaseRouter(fake, () => UniTask.FromResult(false), () => AppEnvironment.Dev);

        string outcome = router.PurchaseAsync("mytharmy.full").GetAwaiter().GetResult();

        Assert.AreEqual(PurchaseResults.SigninNeeded, outcome);
    }

    [TestCase(500, "http-error")]
    [TestCase(0, "network-error")]
    public void PurchaseAsync_DevBackendFailure_ReturnsFailed(long status, string code)
    {
        var fake = new FakeBackendClient
        {
            Handler = (method, path, body) => new BackendResult<object>
            {
                IsSuccess = false,
                StatusCode = status,
                Error = new BackendError { Code = code, Message = "Error" },
            },
        };
        var router = new GamePurchaseRouter(fake, () => UniTask.FromResult(false), () => AppEnvironment.Dev);

        string outcome = router.PurchaseAsync("mytharmy.full").GetAwaiter().GetResult();

        Assert.AreEqual(PurchaseResults.Failed, outcome);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void PurchaseAsync_EmptyProductId_ReturnsFailedWithoutRequest(string productId)
    {
        var fake = new FakeBackendClient();
        var router = new GamePurchaseRouter(fake, () => UniTask.FromResult(false), () => AppEnvironment.Dev);

        string outcome = router.PurchaseAsync(productId).GetAwaiter().GetResult();

        Assert.AreEqual(PurchaseResults.Failed, outcome);
        Assert.IsEmpty(fake.Calls);
    }
}

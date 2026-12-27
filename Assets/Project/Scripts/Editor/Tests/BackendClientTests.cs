using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using Chang.Services.Backend;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Chang.Editor.Tests
{
    public class BackendClientTests
    {
        private sealed class FakeTokenProvider : IBackendTokenProvider
        {
            public string AccessToken { get; set; } = "initial-access-token";
            public bool LastRefreshWasUnauthorized { get; set; }
            public int RefreshCalls;
            public int AuthFailedCalls;
            public bool RefreshResult = true;
            public bool RefreshUnauthorized = true;
            public string RefreshedToken = "refreshed-access-token";

            public UniTask<bool> EnsureValidAccessTokenAsync(bool forceRefresh, CancellationToken ct)
            {
                if (forceRefresh || string.IsNullOrEmpty(AccessToken))
                {
                    RefreshCalls++;
                    if (RefreshResult)
                    {
                        LastRefreshWasUnauthorized = false;
                        AccessToken = RefreshedToken;
                    }
                    else
                    {
                        LastRefreshWasUnauthorized = RefreshUnauthorized;
                    }

                    return UniTask.FromResult(RefreshResult);
                }

                LastRefreshWasUnauthorized = false;
                return UniTask.FromResult(true);
            }

            public void OnAuthenticationFailed()
            {
                AuthFailedCalls++;
            }
        }

        private sealed class SampleDto
        {
            public string Value { get; set; }
        }

        [Test]
        public void RetriesOn429_HonorsRetryAfterHeader()
        {
            var tokenProvider = new FakeTokenProvider();
            var delays = new List<TimeSpan>();
            var attempts = 0;

            var client = new BackendClient(
                "https://dev-api.kruchaang.win",
                tokenProvider,
                (req, ct) =>
                {
                    attempts++;
                    if (attempts == 1)
                    {
                        return UniTask.FromResult(new BackendHttpResponse(429, "{\"error\":{\"code\":\"rate_limited\",\"message\":\"slow down\"}}", retryAfterHeader: "2"));
                    }

                    return UniTask.FromResult(new BackendHttpResponse(200, "{\"Value\":\"ok\"}"));
                },
                (span, ct) =>
                {
                    delays.Add(span);
                    return UniTask.CompletedTask;
                });

            LogAssert.Expect(LogType.Warning, new Regex("HTTP 429"));
            var result = client.GetAsync<SampleDto>("/v1/test").GetAwaiter().GetResult();

            Assert.IsTrue(result.IsSuccess);
            Assert.AreEqual("ok", result.Data.Value);
            Assert.AreEqual(2, attempts);
            Assert.AreEqual(1, delays.Count);
            Assert.AreEqual(2.0, delays[0].TotalSeconds, 0.01);
        }

        [Test]
        public void RetriesOn5xx_CapsAtMaxRetries()
        {
            var tokenProvider = new FakeTokenProvider();
            var attempts = 0;
            var delays = new List<TimeSpan>();

            var client = new BackendClient(
                "https://dev-api.kruchaang.win",
                tokenProvider,
                (req, ct) =>
                {
                    attempts++;
                    return UniTask.FromResult(new BackendHttpResponse(503, "{\"error\":{\"code\":\"unavailable\",\"message\":\"down\"}}"));
                },
                (span, ct) =>
                {
                    delays.Add(span);
                    return UniTask.CompletedTask;
                },
                maxRetries: 3);

            LogAssert.Expect(LogType.Warning, new Regex("HTTP 503"));
            LogAssert.Expect(LogType.Warning, new Regex("HTTP 503"));
            LogAssert.Expect(LogType.Warning, new Regex("HTTP 503"));
            LogAssert.Expect(LogType.Warning, new Regex("HTTP 503"));

            var result = client.GetAsync<SampleDto>("/v1/test").GetAwaiter().GetResult();

            Assert.IsFalse(result.IsSuccess);
            Assert.AreEqual(503, result.StatusCode);
            Assert.AreEqual("unavailable", result.Error.Code);
            Assert.AreEqual(4, attempts);
            Assert.AreEqual(3, delays.Count);
        }

        [Test]
        public void RefreshesOnceOn401_AndRetriesRequestWithNewToken()
        {
            var tokenProvider = new FakeTokenProvider { AccessToken = "expired-secret-token", RefreshedToken = "new-secret-token" };
            var tokensSeen = new List<string>();

            var client = new BackendClient(
                "https://dev-api.kruchaang.win",
                tokenProvider,
                (req, ct) =>
                {
                    tokensSeen.Add(req.BearerToken);
                    if (req.BearerToken == "expired-secret-token")
                    {
                        return UniTask.FromResult(new BackendHttpResponse(401, "{\"error\":{\"code\":\"unauthorized\",\"message\":\"expired\"}}"));
                    }

                    return UniTask.FromResult(new BackendHttpResponse(200, "{\"Value\":\"done\"}"));
                });

            var result = client.GetAsync<SampleDto>("/v1/me").GetAwaiter().GetResult();

            Assert.IsTrue(result.IsSuccess);
            Assert.AreEqual("done", result.Data.Value);
            Assert.AreEqual(1, tokenProvider.RefreshCalls);
            Assert.AreEqual(0, tokenProvider.AuthFailedCalls);
            CollectionAssert.AreEqual(new[] { "expired-secret-token", "new-secret-token" }, tokensSeen);
        }

        [Test]
        public void FailedRefreshOn401_InvokesAuthenticationFailed()
        {
            var tokenProvider = new FakeTokenProvider { AccessToken = "bad-secret-token", RefreshResult = false, RefreshUnauthorized = true };

            var client = new BackendClient(
                "https://dev-api.kruchaang.win",
                tokenProvider,
                (req, ct) => UniTask.FromResult(new BackendHttpResponse(401, "{\"error\":{\"code\":\"unauthorized\",\"message\":\"revoked\"}}")));

            var result = client.GetAsync<SampleDto>("/v1/me").GetAwaiter().GetResult();

            Assert.IsFalse(result.IsSuccess);
            Assert.AreEqual(401, result.StatusCode);
            Assert.AreEqual(1, tokenProvider.RefreshCalls);
            Assert.AreEqual(1, tokenProvider.AuthFailedCalls);
        }

        [Test]
        public void FailedRefreshDueToNetworkError_DoesNotInvokeAuthenticationFailed()
        {
            var tokenProvider = new FakeTokenProvider { AccessToken = "stale-token", RefreshResult = false, RefreshUnauthorized = false };

            var client = new BackendClient(
                "https://dev-api.kruchaang.win",
                tokenProvider,
                (req, ct) => UniTask.FromResult(new BackendHttpResponse(401, "{\"error\":{\"code\":\"unauthorized\",\"message\":\"expired\"}}")));

            var result = client.GetAsync<SampleDto>("/v1/me").GetAwaiter().GetResult();

            Assert.IsFalse(result.IsSuccess);
            Assert.AreEqual(0, result.StatusCode);
            Assert.AreEqual("network_error", result.Error.Code);
            Assert.IsTrue(result.Error.IsNetworkError);
            Assert.AreEqual(1, tokenProvider.RefreshCalls);
            Assert.AreEqual(0, tokenProvider.AuthFailedCalls);
        }

        [Test]
        public void ProactiveRefreshUnauthorized_InvokesAuthenticationFailed()
        {
            var tokenProvider = new FakeTokenProvider { AccessToken = null, RefreshResult = false, RefreshUnauthorized = true };

            var client = new BackendClient(
                "https://dev-api.kruchaang.win",
                tokenProvider,
                (req, ct) => UniTask.FromResult(new BackendHttpResponse(200, "{\"Value\":\"should-not-hit\"}")));

            var result = client.GetAsync<SampleDto>("/v1/me").GetAwaiter().GetResult();

            Assert.IsFalse(result.IsSuccess);
            Assert.AreEqual(401, result.StatusCode);
            Assert.AreEqual(1, tokenProvider.RefreshCalls);
            Assert.AreEqual(1, tokenProvider.AuthFailedCalls);
        }

        [Test]
        public void AnonymousRequest_DoesNotSendBearerTokenOrRefresh()
        {
            var tokenProvider = new FakeTokenProvider { AccessToken = "secret-token-should-not-be-sent" };
            string seenBearer = "unset";

            var client = new BackendClient(
                "https://dev-api.kruchaang.win",
                tokenProvider,
                (req, ct) =>
                {
                    seenBearer = req.BearerToken;
                    return UniTask.FromResult(new BackendHttpResponse(200, "{\"Value\":\"guest\"}"));
                });

            var result = client.SendAnonymousAsync<SampleDto>("POST", "/v1/auth/guest", new { env = "dev" }).GetAwaiter().GetResult();

            Assert.IsTrue(result.IsSuccess);
            Assert.IsNull(seenBearer);
            Assert.AreEqual(0, tokenProvider.RefreshCalls);
        }

        [Test]
        public void ParseError_ExtractsNestedAndFlatShapes()
        {
            var nested = BackendClient.ParseError(409, "{\"error\":{\"code\":\"identity_already_linked\",\"message\":\"Already linked\"}}");
            Assert.AreEqual("identity_already_linked", nested.Code);
            Assert.AreEqual("Already linked", nested.Message);

            var flat = BackendClient.ParseError(409, "{\"code\":\"username_taken\",\"message\":\"Taken\"}");
            Assert.AreEqual("username_taken", flat.Code);
            Assert.AreEqual("Taken", flat.Message);
        }

        [Test]
        public void ErrorLogging_DoesNotPrintAccessToken()
        {
            const string secretToken = "super-secret-access-token-12345";
            var tokenProvider = new FakeTokenProvider { AccessToken = secretToken };
            var loggedMessages = new List<string>();
            Application.LogCallback handler = (condition, stackTrace, type) => loggedMessages.Add(condition);
            Application.logMessageReceived += handler;

            try
            {
                var client = new BackendClient(
                    "https://dev-api.kruchaang.win",
                    tokenProvider,
                    (req, ct) => UniTask.FromResult(new BackendHttpResponse(400, "{\"error\":{\"code\":\"bad_request\",\"message\":\"invalid\"}}")));

                LogAssert.Expect(LogType.Warning, new Regex("HTTP 400 code=bad_request"));
                var result = client.GetAsync<SampleDto>("/v1/test").GetAwaiter().GetResult();
                Assert.IsFalse(result.IsSuccess);
            }
            finally
            {
                Application.logMessageReceived -= handler;
            }

            foreach (string msg in loggedMessages)
            {
                StringAssert.DoesNotContain(secretToken, msg);
            }
        }
    }
}

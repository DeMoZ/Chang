using System.Collections.Generic;
using System.Text.RegularExpressions;
using Chang.Services.Auth;
using Chang.Services.Backend;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Chang.Editor.Tests
{
    public class KruChaangAuthClientTests
    {
        private sealed class CapturingTransport
        {
            public readonly List<BackendHttpRequest> Requests = new();
            public BackendHttpResponse NextResponse = new(200, "{}");

            public UniTask<BackendHttpResponse> SendAsync(BackendHttpRequest request, System.Threading.CancellationToken ct)
            {
                Requests.Add(request);
                return UniTask.FromResult(NextResponse);
            }
        }

        private sealed class StaticTokenProvider : IBackendTokenProvider
        {
            public string AccessToken => "test-access";
            public bool LastRefreshWasUnauthorized => false;
            public UniTask<bool> EnsureValidAccessTokenAsync(bool forceRefresh, System.Threading.CancellationToken ct) => UniTask.FromResult(true);
            public void OnAuthenticationFailed() { }
        }

        [Test]
        public void AuthEndpoints_SerializeRequestsAndDeserializeResponses()
        {
            var transport = new CapturingTransport();
            var backend = new BackendClient("https://dev-api.kruchaang.win", new StaticTokenProvider(), transport.SendAsync);
            var auth = new KruChaangAuthClient(backend);

            transport.NextResponse = new BackendHttpResponse(200, "{\"accessToken\":\"a1\",\"expiresIn\":3600,\"refreshToken\":\"r1\",\"player\":{\"playerId\":\"p1\",\"env\":\"dev\",\"signInProvider\":\"guest\",\"isGuest\":true,\"identities\":[]}}");
            var guest = auth.SignInGuestAsync("dev").GetAwaiter().GetResult();
            Assert.IsTrue(guest.IsSuccess);
            Assert.AreEqual("/v1/auth/guest", new System.Uri(transport.Requests[0].Url).AbsolutePath);
            Assert.IsNull(transport.Requests[0].BearerToken);
            Assert.AreEqual("dev", JObject.Parse(transport.Requests[0].JsonBody).Value<string>("env"));
            Assert.IsTrue(guest.Data.Player.IsGuest);

            var reg = auth.RegisterAsync("dev", "alice", "longpass1").GetAwaiter().GetResult();
            Assert.IsTrue(reg.IsSuccess);
            Assert.AreEqual("/v1/auth/register", new System.Uri(transport.Requests[1].Url).AbsolutePath);
            Assert.AreEqual("alice", JObject.Parse(transport.Requests[1].JsonBody).Value<string>("username"));

            var login = auth.LoginAsync("dev", "alice", "longpass1").GetAwaiter().GetResult();
            Assert.IsTrue(login.IsSuccess);
            Assert.AreEqual("/v1/auth/login", new System.Uri(transport.Requests[2].Url).AbsolutePath);

            var google = auth.SignInWithProviderAsync("dev", new ExternalAuthCredential("google", "id-tok", "nonce-1")).GetAwaiter().GetResult();
            Assert.IsTrue(google.IsSuccess);
            Assert.AreEqual("/v1/auth/google", new System.Uri(transport.Requests[3].Url).AbsolutePath);
            var googleBody = JObject.Parse(transport.Requests[3].JsonBody);
            Assert.AreEqual("id-tok", googleBody.Value<string>("idToken"));
            Assert.AreEqual("nonce-1", googleBody.Value<string>("nonce"));

            var refresh = auth.RefreshAsync("r1").GetAwaiter().GetResult();
            Assert.IsTrue(refresh.IsSuccess);
            Assert.AreEqual("/v1/auth/refresh", new System.Uri(transport.Requests[4].Url).AbsolutePath);

            transport.NextResponse = new BackendHttpResponse(204, "");
            Assert.IsTrue(auth.LogoutAsync("r1").GetAwaiter().GetResult().IsSuccess);
            Assert.AreEqual("test-access", transport.Requests[5].BearerToken);
            Assert.IsTrue(auth.LogoutAllAsync().GetAwaiter().GetResult().IsSuccess);
            Assert.IsTrue(auth.DeleteAccountAsync().GetAwaiter().GetResult().IsSuccess);
            Assert.AreEqual("DELETE", transport.Requests[7].Method);
            Assert.AreEqual("/v1/me", new System.Uri(transport.Requests[7].Url).AbsolutePath);
        }

        [Test]
        public void LinkAndUnlink_ParseOutcomeAndIdentities()
        {
            var transport = new CapturingTransport();
            var backend = new BackendClient("https://dev-api.kruchaang.win", new StaticTokenProvider(), transport.SendAsync);
            var auth = new KruChaangAuthClient(backend);

            transport.NextResponse = new BackendHttpResponse(200,
                "{\"status\":\"switched_and_merged\",\"accessToken\":\"a2\",\"expiresIn\":3600,\"refreshToken\":\"r2\",\"player\":{\"playerId\":\"p2\",\"isGuest\":false,\"identities\":[{\"id\":\"id-1\",\"provider\":\"google\",\"displayLabel\":\"a***@gmail.com\",\"linkedAt\":\"2026-12-28T00:00:00.000Z\"}]}}");

            var link = auth.LinkIdentityAsync(new LinkIdentityRequest { Provider = "google", IdToken = "tok", Nonce = "n1" }).GetAwaiter().GetResult();
            Assert.IsTrue(link.IsSuccess);
            Assert.AreEqual(LinkOutcomes.SwitchedAndMerged, link.Data.Outcome);
            Assert.AreEqual("p2", link.Data.Player.PlayerId);
            Assert.AreEqual("id-1", link.Data.Player.Identities[0].IdentityId);
            Assert.AreEqual("a***@gmail.com", link.Data.Player.Identities[0].DisplayLabel);
            Assert.AreEqual("2026-12-28T00:00:00.000Z", link.Data.Player.Identities[0].CreatedAt);

            transport.NextResponse = new BackendHttpResponse(200, "{\"identities\":[{\"id\":\"id-2\",\"provider\":\"password\",\"displayLabel\":\"alice\",\"linkedAt\":\"2026-12-28T00:00:00.000Z\"}]}");
            var unlink = auth.UnlinkIdentityAsync("id-1").GetAwaiter().GetResult();
            Assert.IsTrue(unlink.IsSuccess);
            Assert.AreEqual("/v1/me/identities/id-1", new System.Uri(transport.Requests[1].Url).AbsolutePath);
            Assert.AreEqual("DELETE", transport.Requests[1].Method);
            Assert.AreEqual(1, unlink.Data.Identities.Count);
        }

        [TestCase(409, AuthErrorCodes.UsernameTaken)]
        [TestCase(401, AuthErrorCodes.InvalidCredentials)]
        [TestCase(409, AuthErrorCodes.IdentityAlreadyLinked)]
        [TestCase(409, AuthErrorCodes.ProviderAlreadyLinked)]
        [TestCase(409, AuthErrorCodes.LastIdentity)]
        [TestCase(403, AuthErrorCodes.ProviderDisabled)]
        [TestCase(429, AuthErrorCodes.RateLimited)]
        public void AuthErrorCodes_AreParsedAccurately(int status, string code)
        {
            var transport = new CapturingTransport
            {
                NextResponse = new BackendHttpResponse(status, $"{{\"error\":{{\"code\":\"{code}\",\"message\":\"err\"}}}}"),
            };
            var backend = new BackendClient("https://dev-api.kruchaang.win", new StaticTokenProvider(), transport.SendAsync, maxRetries: 0);
            var auth = new KruChaangAuthClient(backend);

            LogAssert.Expect(LogType.Warning, new Regex($"HTTP {status} code={code}"));
            var result = auth.LinkIdentityAsync(new LinkIdentityRequest { Provider = "google", IdToken = "tok" }).GetAwaiter().GetResult();

            Assert.IsFalse(result.IsSuccess);
            Assert.AreEqual(status, result.StatusCode);
            Assert.AreEqual(code, result.Error.Code);
        }
    }
}

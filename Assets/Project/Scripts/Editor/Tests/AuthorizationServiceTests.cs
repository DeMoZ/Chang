using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Chang.Services;
using Chang.Services.Auth;
using Chang.Services.Backend;
using Cysharp.Threading.Tasks;
using DMZ.Legacy.LoginScreen;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Chang.Editor.Tests
{
    public class AuthorizationServiceTests
    {
        private sealed class FakeStorage : IRefreshTokenStorage
        {
            public readonly Dictionary<string, string> Data = new();
            public string Load(string key) => Data.TryGetValue(key, out var v) ? v : null;
            public void Save(string key, string value) => Data[key] = value;
            public void Delete(string key) => Data.Remove(key);
        }

        private sealed class FakeProvider : IBackendAuthProvider
        {
            public string Id { get; set; } = "google";
            public bool IsSupported { get; set; } = true;
            public ExternalAuthCredential NextCredential = new("google", "id-token-1", "nonce-1");

            public Task<ExternalAuthCredential> RequestCredentialAsync() => Task.FromResult(NextCredential);
        }

        private sealed class TestHarness : IDisposable
        {
            public readonly LogInModel Model = new();
            public readonly MainScreenBus Bus = new();
            public readonly FakeStorage Storage = new();
            public readonly BackendSessionStore Store;
            public readonly BackendSessionManager Session;
            public readonly FakeProvider Google = new();
            public readonly List<BackendHttpRequest> Requests = new();
            public readonly AuthorizationService Service;

            public Func<BackendHttpRequest, BackendHttpResponse> Handler = _ => new BackendHttpResponse(200, "{}");

            public TestHarness()
            {
                Store = new BackendSessionStore("dev", Storage);
                Session = new BackendSessionManager(Store);
                var backend = new BackendClient("https://dev-api.kruchaang.win", Session, (req, ct) =>
                {
                    Requests.Add(req);
                    return UniTask.FromResult(Handler(req));
                }, maxRetries: 0);
                var authClient = new KruChaangAuthClient(backend);
                Service = new AuthorizationService(Model, Bus, Session, authClient, new IBackendAuthProvider[] { Google }, null, "dev");
            }

            public void Dispose() => Service.Dispose();
        }

        [Test]
        public void ValidateUsername_MatchesBackendRules()
        {
            Assert.AreEqual((NameValidationType)0, AuthorizationService.ValidateUsername("alice_01"));
            Assert.AreEqual((NameValidationType)0, AuthorizationService.ValidateUsername("a@b.c-d"));
            Assert.IsTrue(AuthorizationService.ValidateUsername("ab").HasFlag(NameValidationType.MinLength));
            Assert.IsTrue(AuthorizationService.ValidateUsername(new string('a', 33)).HasFlag(NameValidationType.MaxLength));
            Assert.IsTrue(AuthorizationService.ValidateUsername("bad name").HasFlag(NameValidationType.InvalidCharacters));
        }

        [Test]
        public void ValidatePassword_AllowsSimplePassphrasesOf8To128Chars()
        {
            Assert.AreEqual((PasswordValidationType)0, AuthorizationService.ValidatePassword("simplepass"));
            Assert.AreEqual((PasswordValidationType)0, AuthorizationService.ValidatePassword(new string('p', 128)));
            Assert.IsTrue(AuthorizationService.ValidatePassword("short").HasFlag(PasswordValidationType.MinLength));
            Assert.IsTrue(AuthorizationService.ValidatePassword(new string('p', 129)).HasFlag(PasswordValidationType.MaxLength));
        }

        [Test]
        public void SaveProgressClick_SwitchesToSignUpBeforeClearingInput()
        {
            using var h = new TestHarness();
            LoginViewState stateDuringClear = LoginViewState.SelectLoginType;
            h.Model.CurrentLoginViewState = LoginViewState.Signed;
            h.Model.OnClearInput += () =>
            {
                stateDuringClear = h.Model.CurrentLoginViewState;
                h.Model.OnInputName?.Invoke(string.Empty);
                h.Model.OnInputPassword?.Invoke(string.Empty);
            };

            Assert.DoesNotThrow(() => h.Model.OnSaveProgressClick?.Invoke());
            Assert.AreEqual(LoginViewState.SignUp, stateDuringClear);
        }

        [Test]
        public void GuestSignIn_StoresSessionAndClearsGuestFlagOnLinkedUpgrade()
        {
            using var h = new TestHarness();
            bool flushed = false;
            h.Service.SetGuestUpgradeHandlers(ct =>
            {
                flushed = true;
                return Task.FromResult(true);
            }, () => { });

            string linkModeSeen = null;
            h.Handler = req =>
            {
                if (req.Url.EndsWith("/v1/auth/guest"))
                {
                    return new BackendHttpResponse(200,
                        "{\"accessToken\":\"guest-a\",\"expiresIn\":3600,\"refreshToken\":\"guest-r\",\"player\":{\"playerId\":\"p1\",\"env\":\"dev\",\"signInProvider\":\"guest\",\"isGuest\":true,\"identities\":[]}}");
                }

                linkModeSeen = JObject.Parse(req.JsonBody).Value<string>("mode");
                return new BackendHttpResponse(200,
                    "{\"status\":\"linked\",\"accessToken\":\"named-a\",\"expiresIn\":3600,\"refreshToken\":\"named-r\",\"player\":{\"playerId\":\"p1\",\"env\":\"dev\",\"signInProvider\":\"password\",\"isGuest\":false,\"identities\":[{\"id\":\"id1\",\"provider\":\"password\",\"displayLabel\":\"alice\",\"linkedAt\":\"2026-12-28T00:00:00.000Z\"}]}}");
            };

            h.Service.SignInGuestAsync().GetAwaiter().GetResult();
            Assert.IsTrue(h.Session.IsSignedIn);
            Assert.IsTrue(h.Session.IsGuest);

            h.Model.IsUpgradingGuest = true;
            h.Model.OnInputName?.Invoke("alice");
            h.Model.OnInputPassword?.Invoke("longpassphrase");
            h.Service.HandlePasswordActionAsync(isRegister: true).GetAwaiter().GetResult();

            Assert.IsTrue(flushed);
            Assert.AreEqual("register", linkModeSeen);
            Assert.IsFalse(h.Session.IsGuest);
            Assert.AreEqual("p1", h.Session.PlayerId);
            Assert.AreEqual("named-a", h.Session.AccessToken);
        }

        [Test]
        public void GuestRegisterTakenUsername_StaysGuestAndReportsExistsAlready()
        {
            using var h = new TestHarness();
            h.Service.SetGuestUpgradeHandlers(_ => Task.FromResult(true), () => Assert.Fail("must not switch"));
            h.Store.SetSession("guest-a", 3600, "guest-r", new BackendPlayer { PlayerId = "guest-1", IsGuest = true });

            ResponseType lastResponse = ResponseType.None;
            h.Model.OnLoginRespond += r => lastResponse = r;
            h.Handler = req =>
            {
                Assert.AreEqual("register", JObject.Parse(req.JsonBody).Value<string>("mode"));
                return new BackendHttpResponse(409, "{\"error\":{\"code\":\"username_taken\",\"message\":\"taken\"}}");
            };

            LogAssert.Expect(LogType.Warning, new Regex("HTTP 409 code=username_taken"));
            h.Model.IsUpgradingGuest = true;
            h.Model.OnInputName?.Invoke("existing");
            h.Model.OnInputPassword?.Invoke("longpassphrase");
            h.Service.HandlePasswordActionAsync(isRegister: true).GetAwaiter().GetResult();

            Assert.AreEqual(ResponseType.ExistsAlready, lastResponse);
            Assert.IsTrue(h.Session.IsGuest);
            Assert.AreEqual("guest-1", h.Session.PlayerId);
        }

        [Test]
        public void GuestLoginExistingAccount_SwitchesAndClearsLocalData()
        {
            using var h = new TestHarness();
            bool cleared = false;
            bool switched = false;
            h.Service.SetGuestUpgradeHandlers(_ => Task.FromResult(true), () => cleared = true);
            h.Service.OnAccountSwitched += () => switched = true;

            h.Store.SetSession("guest-a", 3600, "guest-r", new BackendPlayer { PlayerId = "guest-1", IsGuest = true });
            h.Model.IsUpgradingGuest = true;
            h.Model.OnInputName?.Invoke("existing");
            h.Model.OnInputPassword?.Invoke("longpassphrase");
            h.Handler = req =>
            {
                Assert.AreEqual("login", JObject.Parse(req.JsonBody).Value<string>("mode"));
                return new BackendHttpResponse(200,
                    "{\"status\":\"switched_and_merged\",\"accessToken\":\"user-a\",\"expiresIn\":3600,\"refreshToken\":\"user-r\",\"player\":{\"playerId\":\"user-2\",\"isGuest\":false,\"identities\":[{\"id\":\"id2\",\"provider\":\"password\",\"displayLabel\":\"existing\",\"linkedAt\":\"2026-12-28T00:00:00.000Z\"}]}}");
            };

            h.Service.HandlePasswordActionAsync(isRegister: false).GetAwaiter().GetResult();

            Assert.IsTrue(cleared);
            Assert.IsTrue(switched);
            Assert.AreEqual("user-2", h.Session.PlayerId);
        }

        [Test]
        public void GuestFlushFailure_AbortsLinkRequest()
        {
            using var h = new TestHarness();
            h.Service.SetGuestUpgradeHandlers(_ => Task.FromResult(false), () => { });
            h.Store.SetSession("guest-a", 3600, "guest-r", new BackendPlayer { PlayerId = "guest-1", IsGuest = true });

            ResponseType lastResponse = ResponseType.None;
            h.Model.OnLoginRespond += r => lastResponse = r;
            h.Model.IsUpgradingGuest = true;
            h.Service.HandlePasswordActionAsync(isRegister: true).GetAwaiter().GetResult();

            Assert.AreEqual(ResponseType.Error, lastResponse);
            Assert.AreEqual(0, h.Requests.Count);
        }

        [Test]
        public void GuestLinkExistingGoogle_SwitchesAndClearsLocalData()
        {
            using var h = new TestHarness();
            bool cleared = false;
            bool switched = false;
            h.Service.SetGuestUpgradeHandlers(_ => Task.FromResult(true), () => cleared = true);
            h.Service.OnAccountSwitched += () => switched = true;

            h.Store.SetSession("guest-a", 3600, "guest-r", new BackendPlayer { PlayerId = "guest-1", IsGuest = true });
            h.Model.CurrentLoginViewState = LoginViewState.Signed;
            h.Handler = _ => new BackendHttpResponse(200,
                "{\"status\":\"switched_and_merged\",\"accessToken\":\"user-a\",\"expiresIn\":3600,\"refreshToken\":\"user-r\",\"player\":{\"playerId\":\"user-2\",\"isGuest\":false,\"identities\":[{\"id\":\"id2\",\"provider\":\"google\",\"displayLabel\":\"u***@gmail.com\",\"linkedAt\":\"2026-12-28T00:00:00.000Z\"}]}}");

            h.Service.HandleProviderActionAsync("google", isAccountCardLink: false).GetAwaiter().GetResult();

            Assert.IsTrue(cleared);
            Assert.IsTrue(switched);
            Assert.AreEqual("user-2", h.Session.PlayerId);
        }

        [Test]
        public void AuthenticateAsync_RestoresSessionSilently()
        {
            using var h = new TestHarness();
            h.Storage.Save(h.Store.RefreshTokenKey, "saved-refresh");
            h.Handler = req =>
            {
                Assert.IsTrue(req.Url.EndsWith("/v1/auth/refresh"));
                return new BackendHttpResponse(200,
                    "{\"accessToken\":\"restored-a\",\"expiresIn\":3600,\"refreshToken\":\"rotated-r\",\"player\":{\"playerId\":\"p1\",\"isGuest\":false,\"identities\":[]}}");
            };

            bool viewActive = true;
            h.Model.OnSetViewActive += v => viewActive = v;

            h.Service.AuthenticateAsync().GetAwaiter().GetResult();

            Assert.IsFalse(viewActive);
            Assert.IsTrue(h.Session.IsSignedIn);
            Assert.AreEqual("rotated-r", h.Store.GetRefreshToken());
        }

        [Test]
        public void LogOutAsync_OnlineAndOfflineClearLocalSession()
        {
            using var h = new TestHarness();
            bool cleanedUp = false;
            bool loggedOut = false;
            h.Service.SetLogoutCleanupHandler(() => cleanedUp = true);
            h.Service.OnPlayerLoggedOut += () => loggedOut = true;

            h.Store.SetSession("a1", 3600, "r1", new BackendPlayer { PlayerId = "p1", IsGuest = false });
            h.Handler = _ => new BackendHttpResponse(204, "");
            h.Service.LogOutAsync().GetAwaiter().GetResult();

            Assert.IsTrue(cleanedUp);
            Assert.IsTrue(loggedOut);
            Assert.IsFalse(h.Session.IsSignedIn);
            Assert.IsNull(h.Store.GetRefreshToken());

            cleanedUp = false;
            loggedOut = false;
            h.Store.SetSession("a2", 3600, "r2", new BackendPlayer { PlayerId = "p1", IsGuest = false });
            h.Handler = _ => new BackendHttpResponse(0, null, isNetworkError: true);
            LogAssert.Expect(LogType.Warning, new Regex("network_error"));
            h.Service.LogOutAsync().GetAwaiter().GetResult();

            Assert.IsTrue(cleanedUp);
            Assert.IsTrue(loggedOut);
            Assert.IsNull(h.Store.GetRefreshToken());
        }

        [Test]
        public void DeleteAccount_FailureKeepsSessionAndReportsDeleteFailed()
        {
            using var h = new TestHarness();
            bool deletedCallback = false;
            h.Service.SetAccountDeleteHandlers(() => deletedCallback = true);
            ResponseType lastResponse = ResponseType.None;
            h.Model.OnLoginRespond += r => lastResponse = r;

            h.Store.SetSession("a1", 3600, "r1", new BackendPlayer { PlayerId = "p1", IsGuest = false });
            h.Handler = _ => new BackendHttpResponse(0, null, isNetworkError: true);

            LogAssert.Expect(LogType.Warning, new Regex("network_error"));
            h.Service.DeleteAccountAsync().GetAwaiter().GetResult();

            Assert.AreEqual(ResponseType.DeleteFailed, lastResponse);
            Assert.IsFalse(deletedCallback);
            Assert.IsTrue(h.Session.IsSignedIn);
            Assert.AreEqual("r1", h.Store.GetRefreshToken());
        }

        [Test]
        public void DeleteAccount_SuccessClearsSessionAndInvokesCleanup()
        {
            using var h = new TestHarness();
            bool deletedCallback = false;
            bool loggedOutEvent = false;
            h.Service.SetAccountDeleteHandlers(() => deletedCallback = true);
            h.Service.OnPlayerLoggedOut += () => loggedOutEvent = true;

            h.Store.SetSession("a1", 3600, "r1", new BackendPlayer { PlayerId = "p1", IsGuest = false });
            h.Handler = _ => new BackendHttpResponse(204, "");

            h.Service.DeleteAccountAsync().GetAwaiter().GetResult();

            Assert.IsTrue(deletedCallback);
            Assert.IsTrue(loggedOutEvent);
            Assert.IsFalse(h.Session.IsSignedIn);
            Assert.IsNull(h.Store.GetRefreshToken());
        }

        [Test]
        public void RateLimitedAndProviderDisabled_PopulateLastErrorMessage()
        {
            using var h = new TestHarness();
            h.Handler = _ => new BackendHttpResponse(429, "{\"error\":{\"code\":\"rate_limited\",\"message\":\"slow\"}}");
            LogAssert.Expect(LogType.Warning, new Regex("HTTP 429 code=rate_limited"));
            h.Service.SignInGuestAsync().GetAwaiter().GetResult();
            StringAssert.Contains("Too many attempts", h.Service.LastErrorMessage);

            h.Google.IsSupported = false;
            h.Service.HandleProviderActionAsync("google", isAccountCardLink: false).GetAwaiter().GetResult();
            StringAssert.Contains("unavailable", h.Service.LastErrorMessage);
        }

        [Test]
        public void AuthenticateAsync_OfflineRefresh_ThrowsAndPreservesToken()
        {
            using var h = new TestHarness();
            h.Storage.Save(h.Store.RefreshTokenKey, "saved-refresh");
            h.Handler = _ => new BackendHttpResponse(0, null, isNetworkError: true);

            LogAssert.Expect(LogType.Warning, new Regex("network_error"));
            Assert.Throws<InvalidOperationException>(() => h.Service.AuthenticateAsync().GetAwaiter().GetResult());
            Assert.AreEqual("saved-refresh", h.Store.GetRefreshToken());
        }

        [Test]
        public void UnlinkIdentity_UpdatesPlayerIdentitiesAndHandlesLastIdentity()
        {
            using var h = new TestHarness();
            var player = new BackendPlayer
            {
                PlayerId = "p1",
                IsGuest = false,
                Identities = new List<BackendIdentity>
                {
                    new() { IdentityId = "id-google", Provider = "google", DisplayLabel = "u***@gmail.com" },
                    new() { IdentityId = "id-pass", Provider = "password", DisplayLabel = "alice" },
                },
            };
            h.Store.SetSession("a1", 3600, "r1", player);

            h.Handler = req =>
            {
                Assert.AreEqual("DELETE", req.Method);
                Assert.IsTrue(req.Url.EndsWith("/v1/me/identities/id-google"));
                return new BackendHttpResponse(200,
                    "{\"identities\":[{\"id\":\"id-pass\",\"provider\":\"password\",\"displayLabel\":\"alice\",\"linkedAt\":\"2026-12-28T00:00:00.000Z\"}]}");
            };

            h.Service.UnlinkIdentityAsync("id-google").GetAwaiter().GetResult();
            Assert.AreEqual(1, h.Session.Player.Identities.Count);
            Assert.AreEqual("id-pass", h.Session.Player.Identities[0].IdentityId);

            h.Handler = _ => new BackendHttpResponse(409, "{\"error\":{\"code\":\"last_identity\",\"message\":\"last\"}}");
            LogAssert.Expect(LogType.Warning, new Regex("HTTP 409 code=last_identity"));
            h.Service.UnlinkIdentityAsync("id-pass").GetAwaiter().GetResult();
            Assert.AreEqual(1, h.Session.Player.Identities.Count);
        }

        [Test]
        public void NonGuestConflict_SwitchToConflictAccount_SwitchesWithoutMerging()
        {
            using var h = new TestHarness();
            bool cleared = false;
            bool switched = false;
            h.Service.SetGuestUpgradeHandlers(_ => Task.FromResult(true), () => cleared = true);
            h.Service.OnAccountSwitched += () => switched = true;

            h.Store.SetSession("a1", 3600, "r1", new BackendPlayer { PlayerId = "p1", IsGuest = false });
            h.Model.CurrentLoginViewState = LoginViewState.Signed;

            h.Handler = req =>
            {
                if (req.Url.EndsWith("/v1/me/identities/link"))
                {
                    return new BackendHttpResponse(409, "{\"error\":{\"code\":\"identity_already_linked\",\"message\":\"linked\"}}");
                }

                Assert.IsTrue(req.Url.EndsWith("/v1/auth/google"));
                return new BackendHttpResponse(200,
                    "{\"accessToken\":\"a2\",\"expiresIn\":3600,\"refreshToken\":\"r2\",\"player\":{\"playerId\":\"p2\",\"isGuest\":false,\"identities\":[{\"id\":\"id2\",\"provider\":\"google\",\"displayLabel\":\"u***@gmail.com\"}]}}");
            };

            LogAssert.Expect(LogType.Warning, new Regex("HTTP 409 code=identity_already_linked"));
            h.Service.HandleProviderActionAsync("google", isAccountCardLink: true).GetAwaiter().GetResult();
            Assert.AreEqual("p1", h.Session.PlayerId);
            Assert.IsFalse(switched);

            h.Service.SwitchToConflictAccountAsync().GetAwaiter().GetResult();
            Assert.IsTrue(cleared);
            Assert.IsTrue(switched);
            Assert.AreEqual("p2", h.Session.PlayerId);
        }

        [Test]
        public void MapResponseType_RoutesBackendErrorCodes()
        {
            Assert.AreEqual(ResponseType.ExistsAlready, AuthorizationService.MapResponseType(new BackendError(409, AuthErrorCodes.UsernameTaken, "")));
            Assert.AreEqual(ResponseType.InvalidPassword, AuthorizationService.MapResponseType(new BackendError(401, AuthErrorCodes.InvalidCredentials, "")));
            Assert.AreEqual(ResponseType.Error, AuthorizationService.MapResponseType(new BackendError(429, AuthErrorCodes.RateLimited, "")));
        }
    }
}

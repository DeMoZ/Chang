using System;
using System.Collections.Generic;
using System.Threading;
using Chang.Services.Auth;
using Chang.Services.Backend;
using Cysharp.Threading.Tasks;
using NUnit.Framework;

namespace Chang.Editor.Tests
{
    public class BackendSessionTests
    {
        private sealed class InMemoryTokenStorage : IRefreshTokenStorage
        {
            public readonly Dictionary<string, string> Values = new();
            public readonly List<string> Events = new();

            public string Load(string key) => Values.TryGetValue(key, out var val) ? val : null;

            public void Save(string key, string value)
            {
                Values[key] = value;
                Events.Add($"save:{key}={value}");
            }

            public void Delete(string key)
            {
                Values.Remove(key);
                Events.Add($"delete:{key}");
            }
        }

        [Test]
        public void PerEnvironmentStores_AreIsolated()
        {
            var storage = new InMemoryTokenStorage();
            var devStore = new BackendSessionStore("dev", storage);
            var prodStore = new BackendSessionStore("production", storage);

            devStore.SetSession("dev-access", 3600, "dev-refresh", new BackendPlayer { PlayerId = "p-dev", Env = "dev" });
            prodStore.SetSession("prod-access", 3600, "prod-refresh", new BackendPlayer { PlayerId = "p-prod", Env = "production" });

            Assert.AreEqual("dev-refresh", devStore.GetRefreshToken());
            Assert.AreEqual("prod-refresh", prodStore.GetRefreshToken());

            devStore.ClearSession();
            Assert.IsNull(devStore.GetRefreshToken());
            Assert.AreEqual("prod-refresh", prodStore.GetRefreshToken());
        }

        [Test]
        public void ConcurrentRefresh_TriggersSingleRefreshRequest()
        {
            var storage = new InMemoryTokenStorage();
            var now = new DateTime(2026, 12, 28, 12, 0, 0, DateTimeKind.Utc);
            var store = new BackendSessionStore("dev", storage);
            store.SetSession("old-access", 30, "old-refresh", new BackendPlayer { PlayerId = "p1" }, now);

            var gate = new UniTaskCompletionSource<BackendResult<AuthSessionResponse>>();
            var refreshCalls = 0;

            var manager = new BackendSessionManager(
                store,
                (refreshToken, ct) =>
                {
                    refreshCalls++;
                    Assert.AreEqual("old-refresh", refreshToken);
                    return gate.Task;
                },
                utcNow: () => now);

            var t1 = manager.EnsureValidAccessTokenAsync(false, CancellationToken.None);
            var t2 = manager.EnsureValidAccessTokenAsync(false, CancellationToken.None);
            var t3 = manager.EnsureValidAccessTokenAsync(false, CancellationToken.None);

            Assert.AreEqual(1, refreshCalls);

            gate.TrySetResult(BackendResult<AuthSessionResponse>.Success(200, new AuthSessionResponse
            {
                AccessToken = "new-access",
                ExpiresIn = 3600,
                RefreshToken = "new-refresh",
                Player = new BackendPlayer { PlayerId = "p1" },
            }));

            Assert.IsTrue(t1.GetAwaiter().GetResult());
            Assert.IsTrue(t2.GetAwaiter().GetResult());
            Assert.IsTrue(t3.GetAwaiter().GetResult());
            Assert.AreEqual("new-access", manager.AccessToken);
            Assert.AreEqual("new-refresh", store.GetRefreshToken());
            Assert.AreEqual(1, refreshCalls);
        }

        [Test]
        public void RefreshReturning401_ClearsStoredSession()
        {
            var storage = new InMemoryTokenStorage();
            var store = new BackendSessionStore("dev", storage);
            store.SetSession("old-access", 0, "revoked-refresh", new BackendPlayer { PlayerId = "p1" });

            var manager = new BackendSessionManager(
                store,
                (refreshToken, ct) => UniTask.FromResult(BackendResult<AuthSessionResponse>.Failure(new BackendError(401, AuthErrorCodes.Unauthorized, "revoked"))));

            bool ok = manager.EnsureValidAccessTokenAsync(true, CancellationToken.None).GetAwaiter().GetResult();

            Assert.IsFalse(ok);
            Assert.IsNull(store.AccessToken);
            Assert.IsNull(store.GetRefreshToken());
            Assert.IsNull(store.Player);
        }

        [Test]
        public void ValidTokenOutsideExpiryBuffer_DoesNotRefresh()
        {
            var storage = new InMemoryTokenStorage();
            var now = new DateTime(2026, 12, 28, 12, 0, 0, DateTimeKind.Utc);
            var store = new BackendSessionStore("dev", storage);
            store.SetSession("valid-access", 120, "r1", new BackendPlayer { PlayerId = "p1" }, now);

            var refreshCalls = 0;
            var manager = new BackendSessionManager(
                store,
                (rt, ct) =>
                {
                    refreshCalls++;
                    return UniTask.FromResult(BackendResult<AuthSessionResponse>.Failure(new BackendError(500, "unexpected", "should not run")));
                },
                utcNow: () => now);

            Assert.IsTrue(manager.EnsureValidAccessTokenAsync(false, CancellationToken.None).GetAwaiter().GetResult());
            Assert.AreEqual(0, refreshCalls);
        }
    }
}

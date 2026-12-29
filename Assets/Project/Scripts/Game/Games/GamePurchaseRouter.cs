using System;
using System.Threading;
using Chang.Games.Contracts;
using Chang.Resources;
using Chang.Services.Backend;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Zenject;
using Debug = DMZ.DebugSystem.DMZLogger;

namespace Chang.Games
{
    public class GamePurchaseRouter
    {
        private const string DevGrantPath = "/v1/me/entitlements/dev-grant";

        private readonly BackendClient _backendClient;
        private readonly Func<UniTask<bool>> _isGuest;
        private readonly Func<string> _getEnvironment;

        [Inject]
        public GamePurchaseRouter(BackendClient backendClient, GameTokenProvider tokenProvider)
            : this(backendClient, tokenProvider.IsGuestAsync, () => AppEnvironment.Current)
        {
        }

        public GamePurchaseRouter(BackendClient backendClient, Func<UniTask<bool>> isGuest, Func<string> getEnvironment)
        {
            _backendClient = backendClient;
            _isGuest = isGuest;
            _getEnvironment = getEnvironment;
        }

        public async UniTask<string> PurchaseAsync(string productId, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(productId))
                return PurchaseResults.Failed;

            if (await _isGuest())
                return PurchaseResults.SigninNeeded;

            if (!string.Equals(_getEnvironment(), AppEnvironment.Dev, StringComparison.Ordinal))
                return PurchaseResults.NotAvailable;

            var result = await _backendClient.PostAsync<JObject>(DevGrantPath, new { productId }, ct);

            if (result.IsSuccess)
                return PurchaseResults.Success;

            if (result.StatusCode == 403 && string.Equals(result.Error?.Code, "signin_needed", StringComparison.Ordinal))
                return PurchaseResults.SigninNeeded;

            Debug.LogWarning($"[{nameof(GamePurchaseRouter)}] [{nameof(PurchaseAsync)}] Dev grant failed: {result.StatusCode} {result.Error?.Code}");
            return PurchaseResults.Failed;
        }
    }
}

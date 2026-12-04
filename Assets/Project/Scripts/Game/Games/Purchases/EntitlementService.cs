using System;
using System.Linq;
using Chang.Services;
using Cysharp.Threading.Tasks;
using KruChaang.Games;
using UnityEngine;
using Debug = DMZ.DebugSystem.DMZLogger;

namespace Chang.Games
{
    public class EntitlementService : IEntitlements
    {
        public const string DevSource = "dev";

        private readonly ProfileService _profileService;
        private readonly IPurchaseProvider _provider;
        private readonly IPlayerContext _player;

        public event Action<string> Changed;

        public EntitlementService(ProfileService profileService, IPurchaseProvider provider, IPlayerContext player)
        {
            _profileService = profileService;
            _provider = provider;
            _player = player;
        }

        public bool Has(string productId)
        {
            return _profileService.ProfileData.Entitlements.Any(record => record.ProductId == productId);
        }

        public ProductInfo GetProduct(string productId)
        {
            return new ProductInfo
            {
                Id = productId,
                CanPurchase = _provider.IsAvailable,
                NeedsSignIn = _player.IsGuest,
                PriceText = _provider.GetPriceText(productId)
            };
        }

        public void Purchase(string productId, Action<PurchaseResult> onDone)
        {
            if (_player.IsGuest)
            {
                onDone?.Invoke(PurchaseResult.NeedsSignIn);
                return;
            }

            if (!_provider.IsAvailable)
            {
                onDone?.Invoke(PurchaseResult.NotAvailable);
                return;
            }

            _provider.Purchase(productId, result =>
            {
                if (result == PurchaseResult.Success)
                {
                    Grant(productId, DevSource);
                }

                onDone?.Invoke(result);
            });
        }

        public void Grant(string productId, string source)
        {
            if (Has(productId))
            {
                return;
            }

            _profileService.ProfileData.Entitlements.Add(new EntitlementRecord
            {
                ProductId = productId,
                Source = source,
                GrantedAtUtc = DateTime.UtcNow
            });
            ChangedAndSave(productId);
        }

        public void Revoke(string productId)
        {
            if (_profileService.ProfileData.Entitlements.RemoveAll(record => record.ProductId == productId) > 0)
            {
                ChangedAndSave(productId);
            }
        }

        private void ChangedAndSave(string productId)
        {
            Changed?.Invoke(productId);
            SaveAsync().Forget();
        }

        private async UniTaskVoid SaveAsync()
        {
            try
            {
                await _profileService.SaveProfileDataAsync(Application.exitCancellationToken);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception e)
            {
                Debug.LogError($"[{nameof(EntitlementService)}] [{nameof(SaveAsync)}] failed to save the profile: {e}");
            }
        }
    }
}

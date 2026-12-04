using System;
using KruChaang.Games;

namespace Chang.Games
{
    public class DevPurchaseProvider : IPurchaseProvider
    {
        private readonly GamesHostConfig _config;

        public DevPurchaseProvider(GamesHostConfig config)
        {
            _config = config;
        }

        public bool IsAvailable => true;

        public string GetPriceText(string productId) => _config.GetProduct(productId)?.DevPriceText;

        public void Purchase(string productId, Action<PurchaseResult> onDone)
        {
            onDone?.Invoke(_config.GetProduct(productId) == null ? PurchaseResult.Failed : PurchaseResult.Success);
        }
    }
}

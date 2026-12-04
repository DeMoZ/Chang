using System;
using KruChaang.Games;

namespace Chang.Games
{
    public class UnavailablePurchaseProvider : IPurchaseProvider
    {
        public bool IsAvailable => false;

        public string GetPriceText(string productId) => null;

        public void Purchase(string productId, Action<PurchaseResult> onDone)
        {
            onDone?.Invoke(PurchaseResult.NotAvailable);
        }
    }
}

using System;
using KruChaang.Games;

namespace Chang.Games
{
    public interface IPurchaseProvider
    {
        bool IsAvailable { get; }
        string GetPriceText(string productId);
        void Purchase(string productId, Action<PurchaseResult> onDone);
    }
}

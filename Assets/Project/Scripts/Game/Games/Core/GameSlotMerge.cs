using System.Collections.Generic;
using KruChaang.Games;

namespace Chang.Games
{
    public static class GameSlotMerge
    {
        public static GameSaveSlot Pick(GameSaveSlot account, GameSaveSlot guest)
        {
            if (account == null || guest == null)
            {
                return account ?? guest;
            }

            return guest.MergeRank > account.MergeRank ? guest : account;
        }

        public static IDictionary<string, GameSaveSlot> MergeAll(
            IDictionary<string, GameSaveSlot> account,
            IDictionary<string, GameSaveSlot> guest)
        {
            if (guest == null)
            {
                return account;
            }

            account ??= new Dictionary<string, GameSaveSlot>();

            foreach (var (gameId, guestSlot) in guest)
            {
                account.TryGetValue(gameId, out GameSaveSlot accountSlot);
                account[gameId] = Pick(accountSlot, guestSlot);
            }

            return account;
        }
    }
}

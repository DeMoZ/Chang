using System.Collections.Generic;
using KruChaang.Games;
using NUnit.Framework;

namespace Chang.Games.Tests
{
    public class GameSlotMergeTests
    {
        private static GameSaveSlot Slot(long rank, string json = "")
        {
            return new GameSaveSlot { MergeRank = rank, Json = json };
        }

        [Test]
        public void Pick_HigherRankWins()
        {
            GameSaveSlot guest = Slot(5);
            Assert.AreSame(guest, GameSlotMerge.Pick(Slot(2), guest));

            GameSaveSlot account = Slot(9);
            Assert.AreSame(account, GameSlotMerge.Pick(account, Slot(3)));
        }

        [Test]
        public void Pick_TieGoesToAccount()
        {
            GameSaveSlot account = Slot(4, "account");
            Assert.AreSame(account, GameSlotMerge.Pick(account, Slot(4, "guest")));
        }

        [Test]
        public void Pick_NullGuestGivesAccount()
        {
            GameSaveSlot account = Slot(1);
            Assert.AreSame(account, GameSlotMerge.Pick(account, null));
        }

        [Test]
        public void Pick_NullAccountGivesGuest()
        {
            GameSaveSlot guest = Slot(1);
            Assert.AreSame(guest, GameSlotMerge.Pick(null, guest));
        }

        [Test]
        public void MergeAll_GuestOnlyGameIsAdded()
        {
            var account = new Dictionary<string, GameSaveSlot> { ["a"] = Slot(1) };
            GameSaveSlot guestSlot = Slot(1);
            var guest = new Dictionary<string, GameSaveSlot> { ["b"] = guestSlot };

            var result = GameSlotMerge.MergeAll(account, guest);

            Assert.AreEqual(2, result.Count);
            Assert.AreSame(guestSlot, result["b"]);
        }

        [Test]
        public void MergeAll_AccountOnlyGameStays()
        {
            GameSaveSlot accountSlot = Slot(1);
            var account = new Dictionary<string, GameSaveSlot> { ["a"] = accountSlot };
            var guest = new Dictionary<string, GameSaveSlot> { ["b"] = Slot(1) };

            var result = GameSlotMerge.MergeAll(account, guest);

            Assert.AreSame(accountSlot, result["a"]);
        }

        [Test]
        public void MergeAll_PicksPerGame()
        {
            GameSaveSlot accountHigh = Slot(8);
            GameSaveSlot guestHigh = Slot(9);
            var account = new Dictionary<string, GameSaveSlot> { ["a"] = accountHigh, ["b"] = Slot(1) };
            var guest = new Dictionary<string, GameSaveSlot> { ["a"] = Slot(2), ["b"] = guestHigh };

            var result = GameSlotMerge.MergeAll(account, guest);

            Assert.AreSame(accountHigh, result["a"]);
            Assert.AreSame(guestHigh, result["b"]);
        }

        [Test]
        public void MergeAll_NullsAreHandled()
        {
            var account = new Dictionary<string, GameSaveSlot> { ["a"] = Slot(1) };
            var guest = new Dictionary<string, GameSaveSlot> { ["b"] = Slot(1) };

            Assert.AreSame(account, GameSlotMerge.MergeAll(account, null));
            Assert.AreEqual(1, GameSlotMerge.MergeAll(null, guest).Count);
        }
    }
}

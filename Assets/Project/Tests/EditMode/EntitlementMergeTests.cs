using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Chang.Games.Tests
{
    public class EntitlementMergeTests
    {
        private static EntitlementRecord Record(string id, int day, string source = "dev")
        {
            return new EntitlementRecord { ProductId = id, Source = source, GrantedAtUtc = new DateTime(2026, 12, day, 0, 0, 0, DateTimeKind.Utc) };
        }

        [Test]
        public void Union_DisjointLists()
        {
            var result = EntitlementMerge.Union(new List<EntitlementRecord> { Record("a", 1) }, new List<EntitlementRecord> { Record("b", 2) });

            CollectionAssert.AreEquivalent(new[] { "a", "b" }, result.Select(r => r.ProductId));
        }

        [Test]
        public void Union_DuplicatesCollapseKeepingEarlierGrant()
        {
            var result = EntitlementMerge.Union(
                new List<EntitlementRecord> { Record("a", 5, "account") },
                new List<EntitlementRecord> { Record("a", 2, "guest") });

            Assert.AreEqual(1, result.Count);
            Assert.AreEqual("guest", result[0].Source);
            Assert.AreEqual(2, result[0].GrantedAtUtc.Day);
        }

        [Test]
        public void Union_DuplicateKeepsAccountWhenEarlier()
        {
            var result = EntitlementMerge.Union(
                new List<EntitlementRecord> { Record("a", 1, "account") },
                new List<EntitlementRecord> { Record("a", 4, "guest") });

            Assert.AreEqual(1, result.Count);
            Assert.AreEqual("account", result[0].Source);
        }

        [Test]
        public void Union_NullLists()
        {
            Assert.AreEqual(0, EntitlementMerge.Union(null, null).Count);
            Assert.AreEqual(1, EntitlementMerge.Union(new List<EntitlementRecord> { Record("a", 1) }, null).Count);
            Assert.AreEqual(1, EntitlementMerge.Union(null, new List<EntitlementRecord> { Record("a", 1) }).Count);
        }
    }
}

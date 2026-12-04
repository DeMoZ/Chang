using System.Collections.Generic;

namespace Chang.Games
{
    public static class EntitlementMerge
    {
        public static List<EntitlementRecord> Union(IEnumerable<EntitlementRecord> account, IEnumerable<EntitlementRecord> guest)
        {
            Dictionary<string, EntitlementRecord> byProduct = new();
            List<EntitlementRecord> result = new();

            foreach (var record in Join(account, guest))
            {
                if (record == null)
                {
                    continue;
                }

                if (!byProduct.TryGetValue(record.ProductId, out EntitlementRecord kept))
                {
                    byProduct[record.ProductId] = record;
                    result.Add(record);
                }
                else if (record.GrantedAtUtc < kept.GrantedAtUtc)
                {
                    result[result.IndexOf(kept)] = record;
                    byProduct[record.ProductId] = record;
                }
            }

            return result;
        }

        private static IEnumerable<EntitlementRecord> Join(IEnumerable<EntitlementRecord> account, IEnumerable<EntitlementRecord> guest)
        {
            if (account != null)
            {
                foreach (var record in account)
                {
                    yield return record;
                }
            }

            if (guest != null)
            {
                foreach (var record in guest)
                {
                    yield return record;
                }
            }
        }
    }
}

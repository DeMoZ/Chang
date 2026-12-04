using System;

namespace Chang.Games
{
    [Serializable]
    public class EntitlementRecord
    {
        public string ProductId { get; set; }
        public string Source { get; set; }
        public DateTime GrantedAtUtc { get; set; }
    }
}

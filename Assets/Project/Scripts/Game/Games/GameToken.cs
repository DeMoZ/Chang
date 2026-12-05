using System;
using System.Text;
using Newtonsoft.Json.Linq;

namespace Chang.Games
{
    public static class GameToken
    {
        public static readonly TimeSpan RefreshThreshold = TimeSpan.FromMinutes(5);

        public static DateTimeOffset? GetExpiry(string jwt)
        {
            if (string.IsNullOrEmpty(jwt))
                return null;

            string[] parts = jwt.Split('.');
            if (parts.Length != 3)
                return null;

            try
            {
                string payload = parts[1].Replace('-', '+').Replace('_', '/');
                payload = payload.PadRight(payload.Length + (4 - payload.Length % 4) % 4, '=');
                var claims = JObject.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(payload)));
                if (claims["exp"]?.Type != JTokenType.Integer)
                    return null;

                return DateTimeOffset.FromUnixTimeSeconds(claims["exp"].Value<long>());
            }
            catch (Exception e) when (e is FormatException or ArgumentException or Newtonsoft.Json.JsonException)
            {
                return null;
            }
        }

        public static bool ExpiresWithin(string jwt, DateTimeOffset now, TimeSpan threshold)
        {
            DateTimeOffset? expiry = GetExpiry(jwt);
            return expiry.HasValue && expiry.Value - now < threshold;
        }
    }
}

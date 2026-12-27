using System;
using System.Globalization;

namespace Chang.Services.DataProvider
{
    public static class UtcTimeUtil
    {
        public static DateTime TruncateToMillis(DateTime value)
        {
            DateTime utc = value.Kind == DateTimeKind.Utc
                ? value
                : value.Kind == DateTimeKind.Local
                    ? value.ToUniversalTime()
                    : DateTime.SpecifyKind(value, DateTimeKind.Utc);
            long ticks = utc.Ticks - (utc.Ticks % TimeSpan.TicksPerMillisecond);
            return new DateTime(ticks, DateTimeKind.Utc);
        }

        public static string FormatRfc3339Millis(DateTime value)
        {
            return TruncateToMillis(value).ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
        }

        public static DateTime ParseUtcMillis(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return DateTime.MinValue;
            }

            if (DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out DateTimeOffset dto))
            {
                return TruncateToMillis(dto.UtcDateTime);
            }

            return DateTime.MinValue;
        }
    }
}

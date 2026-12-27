using System;
using System.Globalization;
using System.Threading;
using Chang.Profile;
using Cysharp.Threading.Tasks;
using Zenject;

namespace Chang.Services
{
    public class DailyActivityService
    {
        public const string LocalDateFormat = "yyyy-MM-dd";

        private readonly ProfileService _profileService;

        [Inject]
        public DailyActivityService(ProfileService profileService)
        {
            _profileService = profileService;
        }

        public int DailyGoalTarget => ProjectConstants.DAILY_GOAL_LESSONS;

        public int GetCurrentStreak() => GetCurrentStreak(_profileService.ProfileData, DateTime.Now.Date);

        public int GetCurrentStreak(DateTime localDate) => GetCurrentStreak(_profileService.ProfileData, localDate.Date);

        public static int GetCurrentStreak(ProfileData profile, DateTime localDate)
        {
            if (profile == null || profile.StreakDays <= 0)
            {
                return 0;
            }

            if (!TryParseLocalDate(profile.LastLessonLocalDate, out DateTime lastDate))
            {
                return 0;
            }

            DateTime today = localDate.Date;
            return lastDate >= today.AddDays(-1) ? profile.StreakDays : 0;
        }

        public int GetTodayCompletedLessons() => GetTodayCompletedLessons(_profileService.ProfileData, DateTime.Now.Date);

        public int GetTodayCompletedLessons(DateTime localDate) => GetTodayCompletedLessons(_profileService.ProfileData, localDate.Date);

        public static int GetTodayCompletedLessons(ProfileData profile, DateTime localDate)
        {
            if (profile == null || !TryParseLocalDate(profile.LastLessonLocalDate, out DateTime lastDate))
            {
                return 0;
            }

            return lastDate >= localDate.Date ? Math.Max(0, profile.DailyGoalLessons) : 0;
        }

        public async UniTask RecordLessonCompletedAsync(CancellationToken ct)
        {
            RecordLessonCompleted(_profileService.ProfileData, DateTime.Now.Date);
            await _profileService.SaveProfileDataAsync(ct);
        }

        public static void RecordLessonCompleted(ProfileData profile, DateTime localDate)
        {
            if (profile == null)
            {
                return;
            }

            DateTime today = localDate.Date;
            string todayStr = today.ToString(LocalDateFormat, CultureInfo.InvariantCulture);

            if (!TryParseLocalDate(profile.LastLessonLocalDate, out DateTime lastDate) || lastDate < today.AddDays(-1))
            {
                profile.StreakDays = 1;
                profile.DailyGoalLessons = 1;
                profile.LastLessonLocalDate = todayStr;
                return;
            }

            if (lastDate == today)
            {
                profile.StreakDays = Math.Max(1, profile.StreakDays);
                profile.DailyGoalLessons = Math.Max(0, profile.DailyGoalLessons) + 1;
                return;
            }

            if (lastDate == today.AddDays(-1))
            {
                profile.StreakDays = Math.Max(1, profile.StreakDays) + 1;
                profile.DailyGoalLessons = 1;
                profile.LastLessonLocalDate = todayStr;
                return;
            }

            // Device clock rolled back or westward travel: preserve streak and LastLessonLocalDate without farming increments.
            profile.StreakDays = Math.Max(1, profile.StreakDays);
            profile.DailyGoalLessons = Math.Max(0, profile.DailyGoalLessons) + 1;
        }

        public static bool TryParseLocalDate(string value, out DateTime date) =>
            DateTime.TryParseExact(value, LocalDateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    }
}

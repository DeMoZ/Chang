using System;
using Chang.Profile;
using Chang.Services;
using Newtonsoft.Json;
using NUnit.Framework;

namespace Chang.Editor.Tests
{
    public class DailyActivityServiceTests
    {
        [Test]
        public void ProfileData_JsonRoundTrip_PreservesDailyActivityFields()
        {
            var original = new ProfileData
            {
                Name = "Test",
                StreakDays = 4,
                DailyGoalLessons = 2,
                LastLessonLocalDate = "2026-12-27"
            };

            string json = JsonConvert.SerializeObject(original);
            var restored = JsonConvert.DeserializeObject<ProfileData>(json);

            Assert.IsNotNull(restored);
            Assert.AreEqual(4, restored.StreakDays);
            Assert.AreEqual(2, restored.DailyGoalLessons);
            Assert.AreEqual("2026-12-27", restored.LastLessonLocalDate);
        }

        [Test]
        public void RecordLessonCompleted_FirstLesson_StartsStreakAndGoal()
        {
            var profile = new ProfileData();
            var day = new DateTime(2026, 12, 27);

            DailyActivityService.RecordLessonCompleted(profile, day);

            Assert.AreEqual(1, profile.StreakDays);
            Assert.AreEqual(1, profile.DailyGoalLessons);
            Assert.AreEqual("2026-12-27", profile.LastLessonLocalDate);
        }

        [Test]
        public void RecordLessonCompleted_SameDay_IncrementsGoalAndKeepsStreak()
        {
            var profile = new ProfileData();
            var day = new DateTime(2026, 12, 27);

            DailyActivityService.RecordLessonCompleted(profile, day);
            DailyActivityService.RecordLessonCompleted(profile, day);
            DailyActivityService.RecordLessonCompleted(profile, day);
            DailyActivityService.RecordLessonCompleted(profile, day);

            Assert.AreEqual(1, profile.StreakDays);
            Assert.AreEqual(4, profile.DailyGoalLessons);
            Assert.AreEqual("2026-12-27", profile.LastLessonLocalDate);
            Assert.AreEqual(4, DailyActivityService.GetTodayCompletedLessons(profile, day));
        }

        [Test]
        public void RecordLessonCompleted_NextDay_IncrementsStreakAndResetsGoal()
        {
            var profile = new ProfileData
            {
                StreakDays = 3,
                DailyGoalLessons = 3,
                LastLessonLocalDate = "2026-12-26"
            };

            DailyActivityService.RecordLessonCompleted(profile, new DateTime(2026, 12, 27));

            Assert.AreEqual(4, profile.StreakDays);
            Assert.AreEqual(1, profile.DailyGoalLessons);
            Assert.AreEqual("2026-12-27", profile.LastLessonLocalDate);
        }

        [Test]
        public void RecordLessonCompleted_AfterGap_ResetsStreakAndGoal()
        {
            var profile = new ProfileData
            {
                StreakDays = 5,
                DailyGoalLessons = 2,
                LastLessonLocalDate = "2026-12-24"
            };

            DailyActivityService.RecordLessonCompleted(profile, new DateTime(2026, 12, 27));

            Assert.AreEqual(1, profile.StreakDays);
            Assert.AreEqual(1, profile.DailyGoalLessons);
            Assert.AreEqual("2026-12-27", profile.LastLessonLocalDate);
        }

        [Test]
        public void RecordLessonCompleted_ClockRollback_PreservesStreakAndLastDate()
        {
            var profile = new ProfileData
            {
                StreakDays = 3,
                DailyGoalLessons = 1,
                LastLessonLocalDate = "2026-12-28"
            };
            var earlierDay = new DateTime(2026, 12, 27);

            Assert.AreEqual(3, DailyActivityService.GetCurrentStreak(profile, earlierDay));

            DailyActivityService.RecordLessonCompleted(profile, earlierDay);

            Assert.AreEqual(3, profile.StreakDays);
            Assert.AreEqual(2, profile.DailyGoalLessons);
            Assert.AreEqual("2026-12-28", profile.LastLessonLocalDate);
            Assert.AreEqual(2, DailyActivityService.GetTodayCompletedLessons(profile, earlierDay));
        }

        [Test]
        public void GetCurrentStreak_AndTodayCompleted_ReflectDateBoundaries()
        {
            var profile = new ProfileData
            {
                StreakDays = 4,
                DailyGoalLessons = 2,
                LastLessonLocalDate = "2026-12-26"
            };

            Assert.AreEqual(4, DailyActivityService.GetCurrentStreak(profile, new DateTime(2026, 12, 26)));
            Assert.AreEqual(2, DailyActivityService.GetTodayCompletedLessons(profile, new DateTime(2026, 12, 26)));

            Assert.AreEqual(4, DailyActivityService.GetCurrentStreak(profile, new DateTime(2026, 12, 27)));
            Assert.AreEqual(0, DailyActivityService.GetTodayCompletedLessons(profile, new DateTime(2026, 12, 27)));

            Assert.AreEqual(0, DailyActivityService.GetCurrentStreak(profile, new DateTime(2026, 12, 28)));
            Assert.AreEqual(0, DailyActivityService.GetTodayCompletedLessons(profile, new DateTime(2026, 12, 28)));

            Assert.AreEqual(0, DailyActivityService.GetCurrentStreak(new ProfileData(), new DateTime(2026, 12, 27)));
        }

        [Test]
        public void MergeProfile_EmptyAccount_AdoptsGuestActivity()
        {
            var account = new ProfileData();
            var guest = new ProfileData
            {
                StreakDays = 2,
                DailyGoalLessons = 1,
                LastLessonLocalDate = "2026-12-27"
            };

            PlayerDataMerge.MergeProfile(account, guest);

            Assert.AreEqual(2, account.StreakDays);
            Assert.AreEqual(1, account.DailyGoalLessons);
            Assert.AreEqual("2026-12-27", account.LastLessonLocalDate);
        }

        [Test]
        public void MergeProfile_SameDay_SumsGoalAndKeepsMaxStreak()
        {
            var account = new ProfileData
            {
                StreakDays = 2,
                DailyGoalLessons = 1,
                LastLessonLocalDate = "2026-12-27"
            };
            var guest = new ProfileData
            {
                StreakDays = 5,
                DailyGoalLessons = 2,
                LastLessonLocalDate = "2026-12-27"
            };

            PlayerDataMerge.MergeProfile(account, guest);

            Assert.AreEqual(5, account.StreakDays);
            Assert.AreEqual(3, account.DailyGoalLessons);
            Assert.AreEqual("2026-12-27", account.LastLessonLocalDate);
        }

        [Test]
        public void MergeProfile_ConsecutiveDays_PreservesContinuousStreak()
        {
            var account = new ProfileData
            {
                StreakDays = 4,
                DailyGoalLessons = 2,
                LastLessonLocalDate = "2026-12-26"
            };
            var guest = new ProfileData
            {
                StreakDays = 1,
                DailyGoalLessons = 1,
                LastLessonLocalDate = "2026-12-27"
            };

            PlayerDataMerge.MergeProfile(account, guest);

            Assert.AreEqual(5, account.StreakDays);
            Assert.AreEqual(1, account.DailyGoalLessons);
            Assert.AreEqual("2026-12-27", account.LastLessonLocalDate);
        }

        [Test]
        public void MergeProfile_Gap_KeepsNewerActivity()
        {
            var account = new ProfileData
            {
                StreakDays = 5,
                DailyGoalLessons = 3,
                LastLessonLocalDate = "2026-12-20"
            };
            var guest = new ProfileData
            {
                StreakDays = 1,
                DailyGoalLessons = 2,
                LastLessonLocalDate = "2026-12-27"
            };

            PlayerDataMerge.MergeProfile(account, guest);

            Assert.AreEqual(1, account.StreakDays);
            Assert.AreEqual(2, account.DailyGoalLessons);
            Assert.AreEqual("2026-12-27", account.LastLessonLocalDate);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;

namespace Chang.Profile
{
    /// <summary>
    /// Merges the data of a guest into an account. The account data is the base, the guest data is added on top,
    /// a larger progress is never replaced by a smaller one.
    /// </summary>
    public static class PlayerDataMerge
    {
        /// <returns>the merged data that has to be saved to the account: the profile and the languages the guest has progress in</returns>
        public static StoredPlayerData Merge(StoredPlayerData account, StoredPlayerData guest)
        {
            account ??= new StoredPlayerData();
            StoredPlayerData result = new() { Profile = MergeProfile(account.Profile, guest.Profile) };

            foreach (var (language, guestProgress) in guest.Vocabulary)
            {
                account.Vocabulary.TryGetValue(language, out var accountProgress);
                result.Vocabulary[language] = MergeProgress(accountProgress, guestProgress);
            }

            foreach (var (language, guestProgress) in guest.Sentences)
            {
                account.Sentences.TryGetValue(language, out var accountProgress);
                result.Sentences[language] = MergeProgress(accountProgress, guestProgress);
            }

            return result;
        }

        /// <summary>The account values stay, the empty ones are taken from the guest</summary>
        public static ProfileData MergeProfile(ProfileData account, ProfileData guest)
        {
            if (account == null || guest == null)
            {
                return account ?? guest;
            }

            if (string.IsNullOrWhiteSpace(account.Name))
            {
                account.Name = guest.Name;
            }

            if (account.Gender == GenderType.No)
            {
                account.Gender = guest.Gender;
            }

            if (account.Mascot == null || IsDefault(account.Mascot))
            {
                account.Mascot = guest.Mascot ?? account.Mascot;
            }

            return account;
        }

        public static ProgressData<T> MergeProgress<T>(ProgressData<T> account, ProgressData<T> guest) where T : IQuestLog
        {
            if (account == null || guest == null)
            {
                return account ?? guest;
            }

            foreach (var (key, guestLog) in guest.Log)
            {
                if (account.Log.TryGetValue(key, out T accountLog) && accountLog != null)
                {
                    MergeQuestLog(accountLog, guestLog);
                }
                else
                {
                    if (guestLog != null)
                    {
                        guestLog.UtcTime = UtcMillis(guestLog.UtcTime);
                    }

                    account.Log[key] = guestLog;
                }
            }

            foreach (T log in account.Log.Values)
            {
                if (log != null)
                {
                    log.UtcTime = UtcMillis(log.UtcTime);
                }
            }

            account.SetTime(Max(UtcMillis(account.UtcTime), UtcMillis(guest.UtcTime)));
            return account;
        }

        /// <summary>
        /// The account log stays. The guest mark, success sequence and time are taken only when the guest answered later
        /// and its mark is not lower. The answers of both are merged by time and cut to <see cref="ProjectConstants.LOG_LIMIT"/>.
        /// </summary>
        public static void MergeQuestLog<T>(T account, T guest) where T : IQuestLog
        {
            DateTime accountMs = UtcMillis(account.UtcTime);
            DateTime guestMs = UtcMillis(guest.UtcTime);
            if (guestMs > accountMs && guest.Mark >= account.Mark)
            {
                account.Mark = guest.Mark;
                account.SuccessSequence = guest.SuccessSequence;
                account.UtcTime = guestMs;
            }
            else
            {
                account.UtcTime = accountMs;
            }

            IEnumerable<LogUnit> units = (account.Log ?? Enumerable.Empty<LogUnit>())
                .Concat(guest.Log ?? Enumerable.Empty<LogUnit>())
                .Where(unit => unit != null)
                .Select(unit => new LogUnit(UtcMillis(unit.UtcTime), unit.IsCorrect, unit.NeedIncrementMark))
                .GroupBy(unit => (unit.UtcTime, unit.IsCorrect))
                .Select(group => group.First())
                .OrderBy(unit => unit.UtcTime)
                .ToList()
                .TakeLast(ProjectConstants.LOG_LIMIT);

            account.Log = new Queue<LogUnit>(units);
        }

        public static DateTime UtcMillis(DateTime dt)
        {
            DateTime utc = dt.Kind == DateTimeKind.Unspecified
                ? DateTime.SpecifyKind(dt, DateTimeKind.Utc)
                : dt.ToUniversalTime();
            return new DateTime(utc.Ticks - (utc.Ticks % TimeSpan.TicksPerMillisecond), DateTimeKind.Utc);
        }

        public static void WriterMergeQuestLog<T>(T target, T incoming) where T : IQuestLog
        {
            DateTime targetMs = UtcMillis(target.UtcTime);
            DateTime incomingMs = UtcMillis(incoming.UtcTime);
            if (incomingMs > targetMs)
            {
                target.Mark = incoming.Mark;
                target.SuccessSequence = incoming.SuccessSequence;
                target.UtcTime = incomingMs;
            }
            else
            {
                target.UtcTime = targetMs;
            }

            IEnumerable<LogUnit> units = (target.Log ?? Enumerable.Empty<LogUnit>())
                .Concat(incoming.Log ?? Enumerable.Empty<LogUnit>())
                .Where(unit => unit != null)
                .Select(unit => new LogUnit(UtcMillis(unit.UtcTime), unit.IsCorrect, unit.NeedIncrementMark))
                .GroupBy(unit => (unit.UtcTime, unit.IsCorrect))
                .Select(group => group.First())
                .OrderBy(unit => unit.UtcTime)
                .ToList()
                .TakeLast(ProjectConstants.LOG_LIMIT);

            target.Log = new Queue<LogUnit>(units);
        }

        public static ProgressData<T> WriterMergeProgress<T>(
            ProgressData<T> backend,
            ProgressData<T> local,
            IReadOnlyCollection<string> pendingKeys,
            Func<T, T> clone,
            out List<T> localToPush) where T : class, IQuestLog
        {
            localToPush = new List<T>();
            var pendingSet = pendingKeys != null && pendingKeys.Count > 0
                ? new HashSet<string>(pendingKeys, StringComparer.Ordinal)
                : null;
            var mergedDict = new Dictionary<string, T>(StringComparer.Ordinal);
            DateTime maxTime = DateTime.MinValue;

            if (backend?.Log != null)
            {
                maxTime = Max(maxTime, UtcMillis(backend.UtcTime));
                foreach (var (key, log) in backend.Log)
                {
                    if (log == null || string.IsNullOrEmpty(key))
                    {
                        continue;
                    }

                    T copy = clone(log);
                    mergedDict[key] = copy;
                    maxTime = Max(maxTime, UtcMillis(copy.UtcTime));
                }
            }

            if (local?.Log != null)
            {
                maxTime = Max(maxTime, UtcMillis(local.UtcTime));
                foreach (var (key, localLog) in local.Log)
                {
                    if (localLog == null || string.IsNullOrEmpty(key))
                    {
                        continue;
                    }

                    if (!mergedDict.TryGetValue(key, out T backendLog))
                    {
                        T copy = clone(localLog);
                        mergedDict[key] = copy;
                        localToPush.Add(copy);
                        maxTime = Max(maxTime, UtcMillis(copy.UtcTime));
                        continue;
                    }

                    DateTime backendMs = UtcMillis(backendLog.UtcTime);
                    var backendAnswers = new HashSet<(DateTime, bool)>(
                        (backendLog.Log ?? Enumerable.Empty<LogUnit>())
                        .Where(unit => unit != null)
                        .Select(unit => (UtcMillis(unit.UtcTime), unit.IsCorrect)));

                    bool localHasNewerTime = UtcMillis(localLog.UtcTime) > backendMs;
                    bool isPending = pendingSet != null && pendingSet.Contains(key);

                    WriterMergeQuestLog(backendLog, localLog);
                    maxTime = Max(maxTime, UtcMillis(backendLog.UtcTime));

                    bool mergedAddedAnswer = (backendLog.Log ?? Enumerable.Empty<LogUnit>())
                        .Where(unit => unit != null)
                        .Any(unit => !backendAnswers.Contains((UtcMillis(unit.UtcTime), unit.IsCorrect)));

                    if (localHasNewerTime || mergedAddedAnswer || isPending)
                    {
                        localToPush.Add(backendLog);
                    }
                }
            }

            if (maxTime == DateTime.MinValue)
            {
                maxTime = DateTime.UtcNow;
            }

            var merged = new ProgressData<T>(maxTime, mergedDict)
            {
                ScrollPosition = local?.ScrollPosition ?? backend?.ScrollPosition ?? 1f,
            };
            return merged;
        }

        public static VocabularyQuestLog CloneVocabularyLog(VocabularyQuestLog source)
        {
            var copy = new VocabularyQuestLog(
                source.FileName,
                source.Mark,
                source.SuccessSequence,
                new Queue<LogUnit>((source.Log ?? Enumerable.Empty<LogUnit>()).Where(u => u != null)));
            copy.SetTime(source.UtcTime);
            return copy;
        }

        public static SentenceQuestLog CloneSentenceLog(SentenceQuestLog source)
        {
            var copy = new SentenceQuestLog(
                source.FileName,
                source.Mark,
                source.SuccessSequence,
                new Queue<LogUnit>((source.Log ?? Enumerable.Empty<LogUnit>()).Where(u => u != null)));
            copy.SetTime(source.UtcTime);
            return copy;
        }

        private static bool IsDefault(MascotLook look)
        {
            MascotLook defaults = new();
            return MascotLook.Parts.All(part => look[part] == defaults[part]);
        }

        private static DateTime Max(DateTime a, DateTime b) => a > b ? a : b;
    }
}

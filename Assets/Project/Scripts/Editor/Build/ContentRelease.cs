using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Chang.Resources;
using UnityEditor;
using UnityEditor.AddressableAssets.Build;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using UnityEngine.Networking;

namespace Chang.Editor.Build
{
    /// <summary>
    /// Chang/Content: CCD content release flow for the active build target (bucket name = BuildTarget name).
    /// - Build & Release: Addressables Build & Release to the dev environment (the CCD Automatic profile),
    ///   then puts the "live" badge on the release it created;
    /// - Promote: copies the dev "live" release into production and puts the production "live" badge on it.
    /// Bucket ids and badges come from <see cref="AppEnvironment"/>.
    /// Uses the Editor's Unity account (Services must be linked to the project). See Docs/build-and-deploy.md.
    /// </summary>
    public static class ContentRelease
    {
        public const string VersionFileName = "version.json";
        private const string Root = "Chang/Content/";
        private const string ServicesUrl = "https://services.unity.com";

        public static string SerializeVersionFile(string version)
        {
            return JsonUtility.ToJson(new VersionFile { version = version });
        }

        public static string ComputeMd5Hex(byte[] bytes)
        {
            using var md5 = MD5.Create();
            byte[] hash = md5.ComputeHash(bytes ?? Array.Empty<byte>());
            var builder = new StringBuilder(hash.Length * 2);
            foreach (byte b in hash)
            {
                builder.Append(b.ToString("x2"));
            }

            return builder.ToString();
        }

        public static (byte[] bytes, long size, string md5) BuildVersionPayload(string version)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(SerializeVersionFile(version));
            return (bytes, bytes.LongLength, ComputeMd5Hex(bytes));
        }

        public static string StripQuery(string url)
        {
            if (string.IsNullOrEmpty(url))
            {
                return url;
            }

            return Uri.TryCreate(url, UriKind.Absolute, out Uri uri) ? uri.GetLeftPart(UriPartial.Path) : url;
        }

        public static string BuildReleaseEntriesJson(string[] entryIds, string[] versionIds, string[] paths,
            string versionEntryId, string versionEntryVersionId)
        {
            var entries = new System.Collections.Generic.List<ReleaseEntryRef>();
            int count = entryIds?.Length ?? 0;
            for (int i = 0; i < count; i++)
            {
                if (string.Equals(paths?[i], VersionFileName, StringComparison.Ordinal))
                {
                    continue;
                }

                entries.Add(new ReleaseEntryRef
                {
                    entryid = entryIds[i],
                    versionid = versionIds[i],
                });
            }

            entries.Add(new ReleaseEntryRef
            {
                entryid = versionEntryId,
                versionid = versionEntryVersionId,
            });

            return JsonUtility.ToJson(new ReleaseCreateBody { entries = entries.ToArray() });
        }

        [MenuItem(Root + "Build & Release to dev")]
        private static async void BuildAndRelease()
        {
            string platform = EditorUserBuildSettings.activeBuildTarget.ToString();
            string log = $"{nameof(ContentRelease)}: Build & Release {platform}";
            Debug.Log($"{log} content to dev");

            try
            {
                if (!AppEnvironment.TryGetCcd(AppEnvironment.Dev, platform, out string bucket, out string devBadge))
                {
                    Debug.LogError($"{log}: no {platform} bucket in {nameof(AppEnvironment)}");
                    return;
                }

                string projectId = CloudProjectSettings.projectId;
                string token = await GetServiceToken();
                EnvironmentList environments = await Send<EnvironmentList>("GET",
                    $"/api/unity/v1/projects/{projectId}/environments", null, token);
                string environmentId = GetEnvironmentId(environments, AppEnvironment.Dev);
                string ccd = $"/api/ccd/management/v1/projects/{projectId}/environments";

                long before = (await GetLatestBadge(ccd, environmentId, bucket, token))?.releasenum ?? 0;

                AddressableAssetBuildResult result;
                try
                {
                    result = await AddressableAssetSettings.BuildAndReleasePlayerContent();
                }
                finally
                {
                    EditorUtility.ClearProgressBar();
                }

                if (!string.IsNullOrEmpty(result.Error))
                {
                    Debug.LogError($"{log} failed: {result.Error}");
                    return;
                }

                token = await GetServiceToken();
                Badge latest = await GetLatestBadge(ccd, environmentId, bucket, token);
                if (latest == null || latest.releasenum <= before)
                {
                    Debug.LogError($"{log} failed: no new dev release (latest #{latest?.releasenum ?? 0}, before #{before})");
                    return;
                }

                string version = PlayerSettings.bundleVersion;
                EntryResponse versionEntry = await PublishVersionFile(ccd, environmentId, bucket, version, token);
                ReleaseEntry[] latestEntries = await GetReleaseEntries(ccd, environmentId, bucket, latest.releaseid, token);
                string releaseBody = BuildReleaseEntriesJson(
                    latestEntries.Select(e => e.entryid).ToArray(),
                    latestEntries.Select(e => e.versionid).ToArray(),
                    latestEntries.Select(e => e.path).ToArray(),
                    versionEntry.entryid,
                    versionEntry.current_versionid);

                Release release = await Send<Release>("POST",
                    $"{ccd}/{environmentId}/buckets/{bucket}/releases", releaseBody, token);
                if (release == null || string.IsNullOrEmpty(release.releaseid))
                {
                    Debug.LogError($"{log} failed: release creation after {VersionFileName} upload returned no release id");
                    return;
                }

                await AssignBadge(ccd, environmentId, bucket, devBadge, release.releaseid, token);
                Debug.Log($"{log} done, release {release.releaseid} (#{release.releasenum}), badge {devBadge}, {VersionFileName} {version}");
            }
            catch (Exception e)
            {
                Debug.LogError($"{log} failed: {e.Message}");
            }
        }

        [MenuItem(Root + "Promote dev to production (live)")]
        private static void PromoteToProduction() => Promote(AppEnvironment.Dev, AppEnvironment.Production);

        private static async void Promote(string from, string to)
        {
            string platform = EditorUserBuildSettings.activeBuildTarget.ToString();
            string log = $"{nameof(ContentRelease)}: promote {platform} {from} → {to}";

            try
            {
                if (!AppEnvironment.TryGetCcd(from, platform, out string fromBucket, out string fromBadge)
                    || !AppEnvironment.TryGetCcd(to, platform, out string toBucket, out string toBadge))
                {
                    Debug.LogError($"{log}: no {platform} bucket in {nameof(AppEnvironment)}");
                    return;
                }

                string projectId = CloudProjectSettings.projectId;
                string token = await GetServiceToken();
                EnvironmentList environments = await Send<EnvironmentList>("GET",
                    $"/api/unity/v1/projects/{projectId}/environments", null, token);
                string fromEnvironmentId = GetEnvironmentId(environments, from);
                string toEnvironmentId = GetEnvironmentId(environments, to);

                string ccd = $"/api/ccd/management/v1/projects/{projectId}/environments";
                Badge badge = await Send<Badge>("GET",
                    $"{ccd}/{fromEnvironmentId}/buckets/{fromBucket}/badges/{fromBadge}", null, token);

                var promoteBody = new PromoteBody
                {
                    from_release = badge.releaseid,
                    to_bucket = toBucket,
                    to_environment = toEnvironmentId,
                };
                Release release = await Send<Release>("POST",
                    $"{ccd}/{fromEnvironmentId}/buckets/{fromBucket}/promote", JsonUtility.ToJson(promoteBody), token);

                await AssignBadge(ccd, toEnvironmentId, toBucket, toBadge, release.releaseid, token);

                Debug.Log($"{log}: done, release {fromBadge} {badge.releaseid} (#{badge.releasenum}) → " +
                          $"{release.releaseid} (#{release.releasenum}), badge {toBadge}");
            }
            catch (Exception e)
            {
                Debug.LogError($"{log} failed: {e.Message}");
            }
        }

        private static async Task<EntryResponse> PublishVersionFile(string ccd, string environmentId, string bucketId,
            string version, string token)
        {
            var (bytes, size, md5) = BuildVersionPayload(version);
            var body = new EntryUpsertBody
            {
                content_hash = md5,
                content_size = size,
                content_type = "application/json",
                signed_url = true,
            };

            string encodedPath = Uri.EscapeDataString(VersionFileName);
            EntryResponse entry = await Send<EntryResponse>("POST",
                $"{ccd}/{environmentId}/buckets/{bucketId}/entry_by_path?path={encodedPath}&updateIfExists=true",
                JsonUtility.ToJson(body), token);

            if (entry == null || string.IsNullOrEmpty(entry.entryid) || string.IsNullOrEmpty(entry.current_versionid))
            {
                throw new Exception($"CCD entry upsert for {VersionFileName} returned no entryid or current_versionid");
            }

            if (!string.IsNullOrEmpty(entry.signed_url))
            {
                await UploadRaw("PUT", entry.signed_url, bytes, "application/json");
            }
            else if (!(entry.complete
                       && entry.content_size == size
                       && string.Equals(entry.content_hash, md5, StringComparison.OrdinalIgnoreCase)))
            {
                throw new Exception($"CCD entry upsert for {VersionFileName} returned no signed_url and content is not up to date");
            }

            return entry;
        }

        private static async Task<ReleaseEntry[]> GetReleaseEntries(string ccd, string environmentId, string bucketId,
            string releaseId, string token)
        {
            const int perPage = 100;
            var all = new System.Collections.Generic.List<ReleaseEntry>();

            for (int page = 1; ; page++)
            {
                string raw = await SendRaw("GET",
                    $"{ccd}/{environmentId}/buckets/{bucketId}/releases/{releaseId}/entries?page={page}&per_page={perPage}",
                    null, token);
                ReleaseEntryList parsed = JsonUtility.FromJson<ReleaseEntryList>($"{{\"items\":{raw}}}");
                ReleaseEntry[] batch = parsed?.items;
                if (batch == null || batch.Length == 0)
                {
                    break;
                }

                all.AddRange(batch);
                if (batch.Length < perPage)
                {
                    break;
                }
            }

            return all.ToArray();
        }

        private static async Task UploadRaw(string method, string url, byte[] data, string contentType)
        {
            using var request = new UnityWebRequest(url, method);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.uploadHandler = new UploadHandlerRaw(data);
            request.SetRequestHeader("Content-Type", contentType);

            var completion = new TaskCompletionSource<bool>();
            request.SendWebRequest().completed += _ => completion.SetResult(true);
            await completion.Task;

            if (request.result != UnityWebRequest.Result.Success)
            {
                throw new Exception($"{method} {StripQuery(url)}: {request.responseCode} {request.error} {request.downloadHandler.text}");
            }
        }

        private static async Task<Badge> GetLatestBadge(string ccd, string environmentId, string bucketId, string token)
        {
            try
            {
                return await Send<Badge>("GET", $"{ccd}/{environmentId}/buckets/{bucketId}/badges/latest", null, token);
            }
            catch (Exception e) when (e.Message.Contains(": 404 "))
            {
                return null;
            }
        }

        private static Task AssignBadge(string ccd, string environmentId, string bucketId, string badgeName,
            string releaseId, string token)
        {
            var badgeBody = new BadgeAssign { name = badgeName, releaseid = releaseId };
            return Send<Badge>("PUT", $"{ccd}/{environmentId}/buckets/{bucketId}/badges",
                JsonUtility.ToJson(badgeBody), token);
        }

        private static string GetEnvironmentId(EnvironmentList environments, string name)
        {
            return environments.results?.FirstOrDefault(e => e.name == name)?.id
                   ?? throw new Exception($"Unity Cloud environment '{name}' not found");
        }

        /// <summary>
        /// Exchanges the Editor's Unity account token for a Unity Services token (the same as the CCD Management package does).
        /// </summary>
        private static async Task<string> GetServiceToken()
        {
            string accessToken = CloudProjectSettings.accessToken;
            if (string.IsNullOrEmpty(accessToken) || string.IsNullOrEmpty(CloudProjectSettings.projectId))
            {
                throw new Exception("sign in to Unity in the Editor and link the project to Unity Cloud");
            }

            var body = new Token { token = accessToken };
            Token result = await Send<Token>("POST", "/api/auth/v1/genesis-token-exchange/unity/",
                JsonUtility.ToJson(body), null);
            return result.token;
        }

        private static async Task<T> Send<T>(string method, string path, string json, string token)
        {
            string text = await SendRaw(method, path, json, token);
            return JsonUtility.FromJson<T>(text);
        }

        private static async Task<string> SendRaw(string method, string path, string json, string token)
        {
            using var request = new UnityWebRequest(ServicesUrl + path, method);
            request.downloadHandler = new DownloadHandlerBuffer();

            if (json != null)
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                request.SetRequestHeader("Content-Type", "application/json");
            }

            if (token != null)
            {
                request.SetRequestHeader("Authorization", "Bearer " + token);
            }

            var completion = new TaskCompletionSource<bool>();
            request.SendWebRequest().completed += _ => completion.SetResult(true);
            await completion.Task;

            if (request.result != UnityWebRequest.Result.Success)
            {
                throw new Exception($"{method} {path}: {request.responseCode} {request.error} {request.downloadHandler.text}");
            }

            return request.downloadHandler.text;
        }

        [Serializable]
        private class Token
        {
            public string token;
        }

        [Serializable]
        private class EnvironmentList
        {
            public EnvironmentInfo[] results;
        }

        [Serializable]
        private class EnvironmentInfo
        {
            public string id;
            public string name;
        }

        [Serializable]
        private class Badge
        {
            public string name;
            public string releaseid;
            public long releasenum;
        }

        [Serializable]
        private class BadgeAssign
        {
            public string name;
            public string releaseid;
        }

        [Serializable]
        private class Release
        {
            public string releaseid;
            public long releasenum;
        }

        [Serializable]
        private class PromoteBody
        {
            public string from_release;
            public string to_bucket;
            public string to_environment;
        }

        [Serializable]
        private class VersionFile
        {
            public string version;
        }

        [Serializable]
        private class EntryUpsertBody
        {
            public string content_hash;
            public long content_size;
            public string content_type;
            public bool signed_url;
        }

        [Serializable]
        private class EntryResponse
        {
            public string entryid;
            public string current_versionid;
            public string signed_url;
            public bool complete;
            public string content_hash;
            public long content_size;
        }

        [Serializable]
        private class ReleaseEntry
        {
            public string entryid;
            public string versionid;
            public string path;
        }

        [Serializable]
        private class ReleaseEntryList
        {
            public ReleaseEntry[] items;
        }

        [Serializable]
        private class ReleaseEntryRef
        {
            public string entryid;
            public string versionid;
        }

        [Serializable]
        private class ReleaseCreateBody
        {
            public ReleaseEntryRef[] entries;
        }
    }
}

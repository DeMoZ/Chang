using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Chang.Editor.Content;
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
        private const string Root = "Chang/Content/";
        private const string ServicesUrl = "https://services.unity.com";

        private static bool _isPromoting;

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

                await AssignBadge(ccd, environmentId, bucket, devBadge, latest.releaseid, token);
                Debug.Log($"{log} done, release {latest.releaseid} (#{latest.releasenum}), badge {devBadge}");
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

            if (_isPromoting)
            {
                Debug.LogWarning($"{log}: promote is already running");
                return;
            }

            _isPromoting = true;
            try
            {
                if (!AppEnvironment.TryGetCcd(from, platform, out string fromBucket, out string fromBadge)
                    || !AppEnvironment.TryGetCcd(to, platform, out string toBucket, out string toBadge))
                {
                    Debug.LogError($"{log}: no {platform} bucket in {nameof(AppEnvironment)}");
                    return;
                }

                string tokenPath = GamesContentPublish.DefaultTokenPath;
                if (!GamesContentPublish.TryLoadToken(tokenPath, out _, out string tokenError))
                {
                    Debug.LogError($"{log}: R2 games content promote aborted before CCD promote: {tokenError}");
                    return;
                }

                string rclonePath = GamesContentPublish.FindRclone();
                if (string.IsNullOrEmpty(rclonePath))
                {
                    Debug.LogError($"{log}: R2 games content promote aborted before CCD promote: rclone not found");
                    return;
                }

                var stageLogs = new List<string>();
                GamesContentPublish.Result staged = await Task.Run(() => GamesContentPublish.StagePromoteVersion(
                    from,
                    to,
                    tokenPath,
                    rcloneLocator: () => rclonePath,
                    log: message =>
                    {
                        lock (stageLogs)
                        {
                            stageLogs.Add(message);
                        }
                    }));

                FlushLogs(stageLogs);
                if (!staged.Success)
                {
                    Debug.LogError($"{log} failed while staging R2 games content (neither CCD nor R2 manifest changed): {staged.Error}");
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

                var manifestLogs = new List<string>();
                GamesContentPublish.Result manifestResult = await Task.Run(() => GamesContentPublish.PublishPromotedManifest(
                    to,
                    staged.ContentVersion,
                    tokenPath,
                    rcloneLocator: () => rclonePath,
                    log: message =>
                    {
                        lock (manifestLogs)
                        {
                            manifestLogs.Add(message);
                        }
                    }));

                FlushLogs(manifestLogs);
                if (!manifestResult.Success)
                {
                    Debug.LogError($"{log}: CCD badge {toBadge} MOVED to {release.releaseid} (#{release.releasenum}), " +
                                   $"and R2 {to}/{staged.ContentVersion} is staged, but updating R2 {to}/manifest.json FAILED: {manifestResult.Error}");
                    return;
                }

                Debug.Log($"{log}: done, release {fromBadge} {badge.releaseid} (#{badge.releasenum}) → " +
                          $"{release.releaseid} (#{release.releasenum}), badge {toBadge}, R2 content {manifestResult.ContentVersion} ({manifestResult.PublishedAt})");
            }
            catch (Exception e)
            {
                Debug.LogError($"{log} failed: {e.Message}");
            }
            finally
            {
                _isPromoting = false;
            }
        }

        private static void FlushLogs(List<string> logs)
        {
            lock (logs)
            {
                foreach (string line in logs)
                {
                    Debug.Log(line);
                }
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

            return JsonUtility.FromJson<T>(request.downloadHandler.text);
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
    }
}

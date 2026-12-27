using System;
using System.Threading;
using Chang.Resources;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using Zenject;
using Debug = DMZ.DebugSystem.DMZLogger;

namespace Chang.Services
{
    public readonly struct BuildVersionCheckResult
    {
        public static readonly BuildVersionCheckResult NoMismatch = new(false, null, null);

        public bool IsMismatch { get; }
        public string ExpectedVersion { get; }
        public string StoreUrl { get; }

        public BuildVersionCheckResult(bool isMismatch, string expectedVersion, string storeUrl)
        {
            IsMismatch = isMismatch;
            ExpectedVersion = expectedVersion;
            StoreUrl = storeUrl;
        }
    }

    public class BuildVersionCheckService
    {
        public const string VersionFileName = "version.json";
        private const int RequestTimeoutSeconds = 10;

        private readonly StoreLinksConfig _storeLinksConfig;

        [Inject]
        public BuildVersionCheckService(StoreLinksConfig storeLinksConfig)
        {
            _storeLinksConfig = storeLinksConfig;
        }

        public static bool ShouldCheckPlatform(RuntimePlatform platform, bool isEditor)
        {
            return !isEditor && (platform == RuntimePlatform.Android || platform == RuntimePlatform.IPhonePlayer);
        }

        public static string ParseVersion(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return null;
            }

            try
            {
                VersionFile payload = JsonUtility.FromJson<VersionFile>(json);
                string version = payload?.version?.Trim();
                return string.IsNullOrEmpty(version) ? null : version;
            }
            catch (Exception)
            {
                return null;
            }
        }

        public static bool IsMismatch(string currentVersion, string expectedVersion)
        {
            if (string.IsNullOrWhiteSpace(expectedVersion))
            {
                return false;
            }

            return !string.Equals(currentVersion?.Trim(), expectedVersion.Trim(), StringComparison.Ordinal);
        }

        public async UniTask<BuildVersionCheckResult> CheckAsync(CancellationToken ct)
        {
            if (!ShouldCheckPlatform(Application.platform, Application.isEditor))
            {
                return BuildVersionCheckResult.NoMismatch;
            }

            if (!AppEnvironment.TryGetCcdEntryUrl(VersionFileName, out string url))
            {
                Debug.LogWarning($"[{nameof(BuildVersionCheckService)}] No CCD URL for {AppEnvironment.Current}/{Application.platform}, skipping check");
                return BuildVersionCheckResult.NoMismatch;
            }

            using var request = UnityWebRequest.Get(url);
            request.timeout = RequestTimeoutSeconds;
            request.SetRequestHeader("Cache-Control", "no-cache");

            try
            {
                await request.SendWebRequest().ToUniTask(cancellationToken: ct);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[{nameof(BuildVersionCheckService)}] Failed to fetch {VersionFileName}: {e.Message}");
                return BuildVersionCheckResult.NoMismatch;
            }

            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning($"[{nameof(BuildVersionCheckService)}] HTTP {request.responseCode} fetching {VersionFileName}: {request.error}");
                return BuildVersionCheckResult.NoMismatch;
            }

            string expectedVersion = ParseVersion(request.downloadHandler?.text);
            if (string.IsNullOrEmpty(expectedVersion))
            {
                Debug.LogWarning($"[{nameof(BuildVersionCheckService)}] Invalid {VersionFileName} payload");
                return BuildVersionCheckResult.NoMismatch;
            }

            if (!IsMismatch(Application.version, expectedVersion))
            {
                return BuildVersionCheckResult.NoMismatch;
            }

            string storeUrl = _storeLinksConfig?.ResolveStoreUrl(Application.platform, Application.identifier);
            Debug.LogWarning($"[{nameof(BuildVersionCheckService)}] Version mismatch: client {Application.version}, expected {expectedVersion}");
            return new BuildVersionCheckResult(true, expectedVersion, storeUrl);
        }

        [Serializable]
        private class VersionFile
        {
            public string version;
        }
    }
}

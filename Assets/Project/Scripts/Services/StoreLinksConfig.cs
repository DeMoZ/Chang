using UnityEngine;
using Debug = DMZ.DebugSystem.DMZLogger;

namespace Chang.Services
{
    [CreateAssetMenu(fileName = nameof(StoreLinksConfig), menuName = "Chang/Store Links Config")]
    public class StoreLinksConfig : ScriptableObject
    {
        public const string ResourcePath = nameof(StoreLinksConfig);
        private const string PlayStoreUrlFormat = "https://play.google.com/store/apps/details?id={0}";

        [Tooltip("Optional override for the Google Play store URL. Leave empty to use the default URL built from Application.identifier.")]
        [SerializeField] private string _androidStoreUrl;

        [Tooltip("App Store URL for iOS. Leave empty until the iOS store listing is live.")]
        [SerializeField] private string _iosStoreUrl;

        public string ResolveStoreUrl(RuntimePlatform platform, string bundleId)
        {
            return ResolveStoreUrl(platform, bundleId, _androidStoreUrl, _iosStoreUrl);
        }

        public static string ResolveStoreUrl(RuntimePlatform platform, string bundleId, string androidOverride, string iosOverride)
        {
            switch (platform)
            {
                case RuntimePlatform.Android:
                {
                    string trimmedOverride = androidOverride?.Trim();
                    if (!string.IsNullOrEmpty(trimmedOverride))
                    {
                        return trimmedOverride;
                    }

                    string trimmedBundleId = bundleId?.Trim();
                    return string.IsNullOrEmpty(trimmedBundleId)
                        ? null
                        : string.Format(PlayStoreUrlFormat, trimmedBundleId);
                }
                case RuntimePlatform.IPhonePlayer:
                {
                    string trimmedOverride = iosOverride?.Trim();
                    return string.IsNullOrEmpty(trimmedOverride) ? null : trimmedOverride;
                }
                default:
                    return null;
            }
        }

        public static StoreLinksConfig Load()
        {
            var config = UnityEngine.Resources.Load<StoreLinksConfig>(ResourcePath);
            if (config == null)
            {
                Debug.LogWarning($"[{nameof(StoreLinksConfig)}] Resources/{ResourcePath} not found, using default store links");
            }

            return config;
        }
    }
}

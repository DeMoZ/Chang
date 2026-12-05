using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Build;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEngine;

namespace Chang.Editor.Build
{
    public static class DevGamesContent
    {
        private const string GroupName = "DevGames";

        public static bool Build(bool development)
        {
            AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;
            BundledAssetGroupSchema schema = settings.FindGroup(GroupName).GetSchema<BundledAssetGroupSchema>();

            try
            {
                schema.IncludeInBuild = development;
                AddressableAssetSettings.BuildPlayerContent(out AddressablesPlayerBuildResult result);

                if (!string.IsNullOrEmpty(result.Error))
                {
                    Debug.LogError($"{nameof(DevGamesContent)}: content build failed: {result.Error}");
                    return false;
                }

                return true;
            }
            finally
            {
                schema.IncludeInBuild = false;
            }
        }
    }
}

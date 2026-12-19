using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Chang.Editor.Build
{
    public class DynamicFontAssetCleaner : IPreprocessBuildWithReport
    {
        public int callbackOrder => 1;

        public void OnPreprocessBuild(BuildReport report)
        {
            ClearAll();
        }

        [InitializeOnLoadMethod]
        private static void Subscribe()
        {
            EditorApplication.quitting -= ClearAll;
            EditorApplication.quitting += ClearAll;
        }

        private static void ClearAll()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:TMP_FontAsset", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);

                if (font == null || !IsDynamic(font) || HasBrokenAtlas(font))
                    continue;

                using var so = new SerializedObject(font);

                if (!so.FindProperty("m_ClearDynamicDataOnBuild").boolValue || IsFullyCleared(font, so))
                    continue;

                font.ClearFontAssetData(true);
                EditorUtility.SetDirty(font);
                AssetDatabase.SaveAssetIfDirty(font);
                Debug.Log($"{nameof(DynamicFontAssetCleaner)}: cleared {path}");
            }
        }

        private static bool IsDynamic(TMP_FontAsset font)
        {
            return font.atlasPopulationMode == AtlasPopulationMode.Dynamic
                   || font.atlasPopulationMode == AtlasPopulationMode.DynamicOS;
        }

        private static bool HasBrokenAtlas(TMP_FontAsset font)
        {
            return font.atlasTextures == null || font.atlasTextures.Length == 0 || font.atlasTextures[0] == null;
        }

        private static bool IsFullyCleared(TMP_FontAsset font, SerializedObject so)
        {
            TMP_FontFeatureTable features = font.fontFeatureTable;

            return font.glyphTable.Count == 0
                   && so.FindProperty("m_UsedGlyphRects").arraySize == 0
                   && font.characterTable.Count == 0
                   && (features == null
                       || (IsEmpty(features.glyphPairAdjustmentRecords)
                           && IsEmpty(features.MarkToBaseAdjustmentRecords)
                           && IsEmpty(features.MarkToMarkAdjustmentRecords)
                           && IsEmpty(features.ligatureRecords)))
                   && font.atlasTextures.Length == 1
                   && font.atlasTexture != null
                   && font.atlasTexture.width <= 1
                   && font.atlasTexture.height <= 1;
        }

        private static bool IsEmpty<T>(List<T> list)
        {
            return list == null || list.Count == 0;
        }
    }
}

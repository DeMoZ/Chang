using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace Chang.Tests.EditMode
{
    public class DynamicFontAssetTests
    {
        private const string ProjectFonts = "Assets/Project/Fonts/Resources/Fonts & Materials/";
        private const string FallbackFont = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF - Fallback.asset";
        private const string RemovedFontGuid = "7c6d68dc90ecf404" + "8be9801052a5b9e7";
        private const string RemovedTtfGuid = "59ed943ef9c83c54" + "8bb1b22b808483d3";

        private static readonly string[] KnownFonts =
        {
            ProjectFonts + "Charmonman-Bold SDF.asset",
            ProjectFonts + "NotoSansJP-Fallback SDF.asset",
            ProjectFonts + "NotoSansKR-Fallback SDF.asset",
            ProjectFonts + "NotoSansLao-Fallback SDF.asset",
            ProjectFonts + "NotoSansSC-Fallback SDF.asset",
            ProjectFonts + "NotoSansTC-Fallback SDF.asset",
            ProjectFonts + "NotoSansThaiLooped-Bold SDF.asset",
            ProjectFonts + "NotoSansThaiLooped-Medium SDF.asset",
            ProjectFonts + "NotoSansThaiLooped-Regular SDF.asset",
            ProjectFonts + "NotoSansThaiLooped-SemiBold SDF.asset",
            ProjectFonts + "Prompt-Bold SDF.asset",
            ProjectFonts + "Prompt-Medium SDF.asset",
            ProjectFonts + "Prompt-Regular SDF.asset",
            ProjectFonts + "Prompt-SemiBold SDF.asset",
            FallbackFont
        };

        private static readonly string[] ClearedMarkers =
        {
            "m_GlyphTable: []",
            "m_CharacterTable: []",
            "m_UsedGlyphRects: []",
            "m_LigatureSubstitutionRecords: []",
            "m_GlyphPairAdjustmentRecords: []",
            "m_MarkToBaseAdjustmentRecords: []",
            "m_MarkToMarkAdjustmentRecords: []",
            "\n  m_Width: 1\n  m_Height: 1\n"
        };

        private static IEnumerable<string> DynamicFontPaths()
        {
            return AssetDatabase.FindAssets("t:TMP_FontAsset", new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(path =>
                {
                    string text = File.ReadAllText(path).Replace("\r\n", "\n");
                    return (text.Contains("m_AtlasPopulationMode: 1") || text.Contains("m_AtlasPopulationMode: 2"))
                           && text.Contains("m_ClearDynamicDataOnBuild: 1");
                });
        }

        [TestCaseSource(nameof(DynamicFontPaths))]
        public void DynamicFont_IsCommittedFullyCleared(string path)
        {
            string text = File.ReadAllText(path).Replace("\r\n", "\n");

            foreach (string marker in ClearedMarkers)
                Assert.IsTrue(text.Contains(marker), $"{path}: missing {marker.Trim()}");

            Assert.AreEqual(1, CountOf(text, "--- !u!28 "), $"{path}: not exactly one Texture2D");
        }

        [Test]
        public void KnownDynamicFonts_AreChecked()
        {
            string[] checkedPaths = DynamicFontPaths().ToArray();

            foreach (string path in KnownFonts)
                CollectionAssert.Contains(checkedPaths, path);
        }

        [Test]
        public void PromptLightThai_IsRemovedAndUnreferenced()
        {
            Assert.IsFalse(Directory.Exists("Assets/Project/Fonts/Prompt/Thai"));
            Assert.IsFalse(File.Exists("Assets/Project/Fonts/Prompt/Thai.meta"));

            string[] extensions = { ".prefab", ".unity", ".asset", ".mat" };
            string[] offenders = Directory.EnumerateFiles("Assets", "*", SearchOption.AllDirectories)
                .Where(file => extensions.Any(ext => file.EndsWith(ext, StringComparison.OrdinalIgnoreCase)))
                .Where(file =>
                {
                    string text = File.ReadAllText(file).Replace("\r\n", "\n");
                    return text.Contains(RemovedFontGuid) || text.Contains(RemovedTtfGuid);
                })
                .ToArray();

            Assert.IsEmpty(offenders, string.Join("\n", offenders));
        }

        private static int CountOf(string text, string value)
        {
            int count = 0;
            for (int i = text.IndexOf(value, StringComparison.Ordinal); i >= 0; i = text.IndexOf(value, i + value.Length, StringComparison.Ordinal))
                count++;
            return count;
        }
    }
}

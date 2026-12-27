using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore;

namespace Chang.Tests.EditMode
{
    public class TmpFontFeaturesTests
    {
        private const string TmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";
        private const string ExpectedHex = "6e72656b6b72616d6b6d6b6d";

        private static readonly OTL_FeatureTag[] ExpectedFeatures =
        {
            OTL_FeatureTag.kern,
            OTL_FeatureTag.mark,
            OTL_FeatureTag.mkmk
        };

        private static readonly string[] ExcludedPrefixes =
        {
            "Assets/DMZ.Legacy.LoginScreen/",
            "Assets/Project/Scripts/Utilities/ChangExternal/"
        };

        private static readonly HashSet<string> TmpScriptGuids = new HashSet<string>
        {
            "f4688fdb7df04437aeb418b961361dc5",
            "9541d86e2fd84c1d9990edf0852d74ab"
        };

        private static readonly Regex ModificationRegex = new Regex(@"propertyPath:\s*m_ActiveFontFeatures", RegexOptions.Compiled);
        private static readonly Regex ScriptGuidRegex = new Regex(@"^\s*m_Script:\s*\{fileID:\s*11500000,\s*guid:\s*([0-9a-f]{32}),\s*type:\s*3\}\s*$", RegexOptions.Compiled);
        private static readonly Regex ActiveFeaturesRegex = new Regex(@"^\s*m_ActiveFontFeatures:\s*([^\s]*)\s*$", RegexOptions.Compiled);

        [Test]
        public void TmpSettings_HasRequiredDefaultFontFeatures()
        {
            CollectionAssert.AreEqual(ExpectedFeatures, TMP_Settings.fontFeatures);

            string text = File.ReadAllText(TmpSettingsPath).Replace("\r\n", "\n");
            StringAssert.Contains($"\n  m_ActiveFontFeatures: {ExpectedHex}\n", text);
            StringAssert.Contains("\n  m_GetFontFeaturesAtRuntime: 1\n", text);
        }

        [Test]
        public void PrefabTmpTexts_HaveRequiredFontFeatures()
        {
            string[] prefabPaths = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => !IsExcluded(path))
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToArray();

            var errors = new List<string>();
            foreach (string path in prefabPaths)
            {
                CheckYaml(path, errors);

                var root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (root == null)
                {
                    errors.Add($"{path}: failed to load prefab");
                    continue;
                }

                foreach (TMP_Text tmp in root.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (!MatchesExpected(tmp.fontFeatures))
                    {
                        string actual = tmp.fontFeatures == null ? "null" : string.Join(", ", tmp.fontFeatures);
                        errors.Add($"{path} ({tmp.name}): expected [kern, mark, mkmk], got [{actual}]");
                    }
                }
            }

            Assert.IsEmpty(errors, string.Join("\n", errors));
        }

        [Test]
        public void SceneTmpTexts_HaveRequiredFontFeatures()
        {
            string[] scenePaths = Directory.EnumerateFiles("Assets/Project", "*.unity", SearchOption.AllDirectories)
                .Select(path => path.Replace('\\', '/'))
                .Where(path => !IsExcluded(path))
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToArray();

            var errors = new List<string>();
            foreach (string path in scenePaths)
            {
                CheckYaml(path, errors);
            }

            Assert.IsEmpty(errors, string.Join("\n", errors));
        }

        [Test]
        public void PenpotUiBuilder_EnsureFontFeatures_SetsRequiredFeatures()
        {
            Type builderType = Type.GetType("Chang.Editor.DesignSystem.PenpotUiBuilder, Assembly-CSharp-Editor");
            Assert.IsNotNull(builderType, "Could not find Chang.Editor.DesignSystem.PenpotUiBuilder in Assembly-CSharp-Editor");

            MethodInfo ensureMethod = builderType.GetMethod("EnsureFontFeatures", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.IsNotNull(ensureMethod, "Could not find PenpotUiBuilder.EnsureFontFeatures");

            GameObject inactiveParent = null;
            GameObject activeGo = null;
            try
            {
                inactiveParent = new GameObject("InactiveParent");
                inactiveParent.SetActive(false);
                var inactiveChild = new GameObject("InactiveTmp");
                inactiveChild.transform.SetParent(inactiveParent.transform, false);
                var inactiveTmp = inactiveChild.AddComponent<TextMeshProUGUI>();
                CollectionAssert.AreEqual(new[] { (OTL_FeatureTag)0 }, inactiveTmp.fontFeatures);

                ensureMethod.Invoke(null, new object[] { inactiveTmp });
                CollectionAssert.AreEqual(ExpectedFeatures, inactiveTmp.fontFeatures);

                activeGo = new GameObject("ExistingTmp");
                var existingTmp = activeGo.AddComponent<TextMeshProUGUI>();
                existingTmp.fontFeatures = new List<OTL_FeatureTag> { OTL_FeatureTag.kern };

                ensureMethod.Invoke(null, new object[] { existingTmp });
                CollectionAssert.AreEqual(ExpectedFeatures, existingTmp.fontFeatures);
                Assert.AreNotSame(inactiveTmp.fontFeatures, existingTmp.fontFeatures);

                List<OTL_FeatureTag> existingList = existingTmp.fontFeatures;
                ensureMethod.Invoke(null, new object[] { existingTmp });
                Assert.AreSame(existingList, existingTmp.fontFeatures);
            }
            finally
            {
                if (inactiveParent != null) UnityEngine.Object.DestroyImmediate(inactiveParent);
                if (activeGo != null) UnityEngine.Object.DestroyImmediate(activeGo);
            }
        }

        private static bool IsExcluded(string assetPath)
        {
            return ExcludedPrefixes.Any(prefix => assetPath.StartsWith(prefix, StringComparison.Ordinal));
        }

        private static bool MatchesExpected(List<OTL_FeatureTag> features)
        {
            if (features == null || features.Count != ExpectedFeatures.Length)
            {
                return false;
            }

            for (int i = 0; i < ExpectedFeatures.Length; i++)
            {
                if (features[i] != ExpectedFeatures[i])
                {
                    return false;
                }
            }

            return true;
        }

        private static void CheckYaml(string path, List<string> errors)
        {
            string text = File.ReadAllText(path).Replace("\r\n", "\n");
            if (ModificationRegex.IsMatch(text))
            {
                errors.Add($"{path}: contains m_ActiveFontFeatures in prefab modifications");
            }

            string[] lines = text.Split('\n');
            int i = 0;
            while (i < lines.Length)
            {
                string line = lines[i];
                if (line.StartsWith("--- !u!114 ", StringComparison.Ordinal) && !line.Contains(" stripped", StringComparison.Ordinal))
                {
                    int end = i + 1;
                    while (end < lines.Length && !lines[end].StartsWith("--- !u!", StringComparison.Ordinal))
                    {
                        end++;
                    }

                    bool isTmp = false;
                    string activeValue = null;
                    for (int j = i; j < end; j++)
                    {
                        Match sm = ScriptGuidRegex.Match(lines[j]);
                        if (sm.Success && TmpScriptGuids.Contains(sm.Groups[1].Value))
                        {
                            isTmp = true;
                        }

                        Match am = ActiveFeaturesRegex.Match(lines[j]);
                        if (am.Success)
                        {
                            activeValue = am.Groups[1].Value;
                        }
                    }

                    if (isTmp && activeValue != ExpectedHex)
                    {
                        errors.Add($"{path}: TMP block at line {i + 1} has m_ActiveFontFeatures '{activeValue ?? "missing"}'");
                    }

                    i = end;
                }
                else
                {
                    i++;
                }
            }
        }
    }
}

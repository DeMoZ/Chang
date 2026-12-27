using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;

namespace Chang.Tests.EditMode
{
    public class LanguageFontCoverageTests
    {
        private const string LanguagesConfigPath = "Assets/Project/Resources/LanguagesConfig.asset";
        private const string ProjectEnumsPath = "Assets/Project/Scripts/ProjectEnums.cs";
        private const string LocalizationDir = "Assets/Resources/Localization";
        private const string TmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";
        private const string PromptRegularPath = "Assets/Project/Fonts/Resources/Fonts & Materials/Prompt-Regular SDF.asset";
        private const string PromptSemiBoldPath = "Assets/Project/Fonts/Resources/Fonts & Materials/Prompt-SemiBold SDF.asset";

        [Test]
        public void EnabledLanguageNames_AreCoveredByTmpFontChain()
        {
            Dictionary<int, string> enumMap = ParseLanguagesEnum(ProjectEnumsPath);
            List<KeyValuePair<string, string>> enabled = ParseEnabledLanguages(LanguagesConfigPath, enumMap);
            HashSet<int> coveredRegular = BuildChainCoverage(PromptRegularPath);
            HashSet<int> coveredSemiBold = BuildChainCoverage(PromptSemiBoldPath);
            List<string> failures = new List<string>();

            foreach (KeyValuePair<string, string> entry in enabled)
            {
                CheckTextCoverage(entry.Value, coveredRegular, $"Prompt-Regular SDF / {entry.Key}", failures);
                CheckTextCoverage(entry.Value, coveredSemiBold, $"Prompt-SemiBold SDF / {entry.Key}", failures);
            }

            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        [Test]
        public void EnabledLocalizationCsvs_AreCoveredByTmpFontChain()
        {
            Dictionary<int, string> enumMap = ParseLanguagesEnum(ProjectEnumsPath);
            HashSet<string> enabledNames = new HashSet<string>(
                ParseEnabledLanguages(LanguagesConfigPath, enumMap).Select(e => e.Key),
                StringComparer.Ordinal);
            HashSet<int> covered = BuildChainCoverage(PromptRegularPath);
            List<string> failures = new List<string>();

            foreach (string csvPath in Directory.GetFiles(LocalizationDir, "*.csv").OrderBy(p => p, StringComparer.Ordinal))
            {
                List<List<string>> rows = ParseCsv(File.ReadAllText(csvPath, Encoding.UTF8));
                if (rows.Count == 0)
                    continue;

                List<string> header = rows[0];
                List<KeyValuePair<int, string>> columns = new List<KeyValuePair<int, string>>();
                for (int i = 0; i < header.Count; i++)
                {
                    string name = header[i].Trim();
                    if (enabledNames.Contains(name))
                        columns.Add(new KeyValuePair<int, string>(i, name));
                }

                Dictionary<string, HashSet<int>> missingByLang = new Dictionary<string, HashSet<int>>(StringComparer.Ordinal);
                for (int r = 1; r < rows.Count; r++)
                {
                    List<string> row = rows[r];
                    foreach (KeyValuePair<int, string> col in columns)
                    {
                        if (col.Key >= row.Count)
                            continue;
                        foreach (int cp in EnumerateCodePoints(row[col.Key]))
                        {
                            if (IsIgnored(cp) || covered.Contains(cp))
                                continue;
                            if (!missingByLang.TryGetValue(col.Value, out HashSet<int> set))
                            {
                                set = new HashSet<int>();
                                missingByLang[col.Value] = set;
                            }
                            set.Add(cp);
                        }
                    }
                }

                string fileName = Path.GetFileName(csvPath);
                foreach (KeyValuePair<string, HashSet<int>> kv in missingByLang)
                    failures.Add($"{fileName} [{kv.Key}]: {FormatMissing(kv.Value)}");
            }

            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        [Test]
        public void GlobalFallbackFonts_DoNotOverlapCyrillic()
        {
            List<string> globalFallbacks = ParseGuidListField(TmpSettingsPath, "m_fallbackFontAssets");
            List<string> failures = new List<string>();

            foreach (string guid in globalFallbacks)
            {
                string fontPath = AssetDatabase.GUIDToAssetPath(guid);
                Assert.IsFalse(string.IsNullOrEmpty(fontPath), $"Unresolved fallback font GUID: {guid}");
                HashSet<int> coverage = ReadSingleFontCoverage(fontPath);
                List<int> cyrillic = coverage.Where(cp => cp >= 0x0400 && cp <= 0x04FF).OrderBy(cp => cp).ToList();
                if (cyrillic.Count > 0)
                    failures.Add($"{fontPath}: {FormatMissing(cyrillic)}");
            }

            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        private static HashSet<int> BuildChainCoverage(string primaryFontPath)
        {
            HashSet<int> covered = new HashSet<int>();
            HashSet<string> visited = new HashSet<string>(StringComparer.Ordinal);
            Queue<string> queue = new Queue<string>();

            EnqueueIfNew(primaryFontPath, visited, queue);

            foreach (string guid in ParseGuidListField(TmpSettingsPath, "m_fallbackFontAssets"))
                EnqueueGuidIfNew(guid, visited, queue);

            string defaultGuid = ParseSingleGuidField(TmpSettingsPath, "m_defaultFontAsset");
            if (!string.IsNullOrEmpty(defaultGuid))
                EnqueueGuidIfNew(defaultGuid, visited, queue);

            while (queue.Count > 0)
            {
                string path = queue.Dequeue();
                if (!File.Exists(path))
                    continue;
                covered.UnionWith(ReadSingleFontCoverage(path));
                foreach (string guid in ParseGuidListField(path, "m_FallbackFontAssetTable"))
                    EnqueueGuidIfNew(guid, visited, queue);
            }

            return covered;
        }

        private static void EnqueueGuidIfNew(string guid, HashSet<string> visited, Queue<string> queue)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!string.IsNullOrEmpty(path))
                EnqueueIfNew(path, visited, queue);
        }

        private static void EnqueueIfNew(string path, HashSet<string> visited, Queue<string> queue)
        {
            if (visited.Add(path))
                queue.Enqueue(path);
        }

        private static HashSet<int> ReadSingleFontCoverage(string fontAssetPath)
        {
            HashSet<int> coverage = new HashSet<int>();
            string text = File.ReadAllText(fontAssetPath, Encoding.UTF8).Replace("\r\n", "\n");

            MatchCollection staticChars = Regex.Matches(text, @"m_Unicode:\s*(\d+)");
            foreach (Match m in staticChars)
            {
                if (int.TryParse(m.Groups[1].Value, out int cp))
                    coverage.Add(cp);
            }

            string sourceGuid = ParseSingleGuidFromText(text, "m_SourceFontFile");
            if (!string.IsNullOrEmpty(sourceGuid))
            {
                string ttfPath = AssetDatabase.GUIDToAssetPath(sourceGuid);
                if (!string.IsNullOrEmpty(ttfPath) && File.Exists(ttfPath))
                    coverage.UnionWith(ReadTtfCmap(ttfPath));
            }

            return coverage;
        }

        private static HashSet<int> ReadTtfCmap(string path)
        {
            byte[] data = File.ReadAllBytes(path);
            int numTables = ReadUInt16BE(data, 4);
            int cmapOffset = -1;

            for (int i = 0; i < numTables; i++)
            {
                int entry = 12 + i * 16;
                if (data[entry] == 'c' && data[entry + 1] == 'm' && data[entry + 2] == 'a' && data[entry + 3] == 'p')
                {
                    cmapOffset = (int)ReadUInt32BE(data, entry + 8);
                    break;
                }
            }

            HashSet<int> codePoints = new HashSet<int>();
            if (cmapOffset < 0)
                return codePoints;

            int numSubtables = ReadUInt16BE(data, cmapOffset + 2);
            for (int i = 0; i < numSubtables; i++)
            {
                int rec = cmapOffset + 4 + i * 8;
                int platformId = ReadUInt16BE(data, rec);
                int encodingId = ReadUInt16BE(data, rec + 2);
                int subOffset = (int)ReadUInt32BE(data, rec + 4);
                bool supported = (platformId == 3 && (encodingId == 1 || encodingId == 10)) || platformId == 0;
                if (!supported)
                    continue;

                int table = cmapOffset + subOffset;
                int format = ReadUInt16BE(data, table);
                if (format == 4)
                {
                    int segCount = ReadUInt16BE(data, table + 6) / 2;
                    int endCodes = table + 14;
                    int startCodes = endCodes + segCount * 2 + 2;
                    int idDeltas = startCodes + segCount * 2;
                    int idRanges = idDeltas + segCount * 2;
                    for (int s = 0; s < segCount; s++)
                    {
                        int endCode = ReadUInt16BE(data, endCodes + s * 2);
                        int startCode = ReadUInt16BE(data, startCodes + s * 2);
                        if (startCode == 0xFFFF && endCode == 0xFFFF)
                            continue;
                        short idDelta = ReadInt16BE(data, idDeltas + s * 2);
                        int rangePos = idRanges + s * 2;
                        int rangeOffset = ReadUInt16BE(data, rangePos);
                        if (rangeOffset == 0)
                        {
                            for (int cp = startCode; cp <= endCode; cp++)
                            {
                                if (((cp + idDelta) & 0xFFFF) != 0)
                                    codePoints.Add(cp);
                            }
                        }
                        else
                        {
                            for (int cp = startCode; cp <= endCode; cp++)
                            {
                                int glyphPos = rangePos + rangeOffset + (cp - startCode) * 2;
                                if (glyphPos + 2 <= data.Length)
                                {
                                    int gid = ReadUInt16BE(data, glyphPos);
                                    if (gid != 0 && ((gid + idDelta) & 0xFFFF) != 0)
                                        codePoints.Add(cp);
                                }
                            }
                        }
                    }
                }
                else if (format == 12)
                {
                    uint numGroups = ReadUInt32BE(data, table + 12);
                    int groupOff = table + 16;
                    for (uint g = 0; g < numGroups; g++)
                    {
                        int pos = groupOff + (int)g * 12;
                        uint startCp = ReadUInt32BE(data, pos);
                        uint endCp = ReadUInt32BE(data, pos + 4);
                        for (uint cp = startCp; cp <= endCp; cp++)
                            codePoints.Add((int)cp);
                    }
                }
            }

            return codePoints;
        }

        private static int ReadUInt16BE(byte[] data, int offset)
        {
            return (data[offset] << 8) | data[offset + 1];
        }

        private static short ReadInt16BE(byte[] data, int offset)
        {
            return (short)((data[offset] << 8) | data[offset + 1]);
        }

        private static uint ReadUInt32BE(byte[] data, int offset)
        {
            return ((uint)data[offset] << 24)
                   | ((uint)data[offset + 1] << 16)
                   | ((uint)data[offset + 2] << 8)
                   | data[offset + 3];
        }

        private static Dictionary<int, string> ParseLanguagesEnum(string path)
        {
            string text = File.ReadAllText(path, Encoding.UTF8);
            Match block = Regex.Match(text, @"public\s+enum\s+Languages\s*\{([^}]*)\}");
            Assert.IsTrue(block.Success, $"Languages enum not found in {path}");

            Dictionary<int, string> result = new Dictionary<int, string>();
            int value = 0;
            foreach (string rawLine in block.Groups[1].Value.Split('\n'))
            {
                string line = Regex.Replace(rawLine, @"//.*", "").Trim().TrimEnd(',');
                if (string.IsNullOrEmpty(line))
                    continue;
                string name;
                int eq = line.IndexOf('=');
                if (eq >= 0)
                {
                    name = line.Substring(0, eq).Trim();
                    value = int.Parse(line.Substring(eq + 1).Trim(), CultureInfo.InvariantCulture);
                }
                else
                {
                    name = line;
                }
                result[value] = name;
                value++;
            }

            return result;
        }

        private static List<KeyValuePair<string, string>> ParseEnabledLanguages(string path, Dictionary<int, string> enumMap)
        {
            string[] lines = File.ReadAllText(path, Encoding.UTF8).Replace("\r\n", "\n").Split('\n');
            List<KeyValuePair<string, string>> result = new List<KeyValuePair<string, string>>();
            bool inLanguages = false;
            int currentLang = -1;
            int currentEnabled = 0;
            string currentDisplay = string.Empty;

            void Flush()
            {
                if (currentLang >= 0 && currentEnabled == 1)
                {
                    Assert.IsTrue(enumMap.TryGetValue(currentLang, out string langName), $"Unknown enum value {currentLang}");
                    result.Add(new KeyValuePair<string, string>(langName, currentDisplay));
                }
            }

            foreach (string line in lines)
            {
                if (Regex.IsMatch(line, @"^  languages:\s*$"))
                {
                    inLanguages = true;
                    continue;
                }
                if (!inLanguages)
                    continue;
                if (line.Length > 0 && !line.StartsWith("  ", StringComparison.Ordinal))
                    break;
                Match langMatch = Regex.Match(line, @"^  - Language:\s*(\d+)");
                if (langMatch.Success)
                {
                    Flush();
                    currentLang = int.Parse(langMatch.Groups[1].Value, CultureInfo.InvariantCulture);
                    currentEnabled = 0;
                    currentDisplay = string.Empty;
                    continue;
                }
                if (currentLang < 0)
                    continue;
                Match enabledMatch = Regex.Match(line, @"^    Enabled:\s*(\d+)");
                if (enabledMatch.Success)
                {
                    currentEnabled = int.Parse(enabledMatch.Groups[1].Value, CultureInfo.InvariantCulture);
                    continue;
                }
                Match displayMatch = Regex.Match(line, @"^    DisplayName:\s*(.*)$");
                if (displayMatch.Success)
                {
                    currentDisplay = DecodeYamlString(displayMatch.Groups[1].Value);
                    continue;
                }
                if (Regex.IsMatch(line, @"^  [A-Za-z_][A-Za-z0-9_]*:"))
                    break;
            }

            Flush();
            return result;
        }

        private static string DecodeYamlString(string raw)
        {
            raw = raw.Trim();
            if (raw.Length >= 2 && raw[0] == '"' && raw[raw.Length - 1] == '"')
            {
                string inner = raw.Substring(1, raw.Length - 2);
                StringBuilder sb = new StringBuilder(inner.Length);
                for (int i = 0; i < inner.Length; i++)
                {
                    if (inner[i] == '\\' && i + 1 < inner.Length)
                    {
                        char next = inner[i + 1];
                        if (next == 'x' && i + 3 < inner.Length)
                        {
                            sb.Append((char)int.Parse(inner.Substring(i + 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            i += 3;
                        }
                        else if (next == 'u' && i + 5 < inner.Length)
                        {
                            sb.Append((char)int.Parse(inner.Substring(i + 2, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            i += 5;
                        }
                        else if (next == 'U' && i + 9 < inner.Length)
                        {
                            int cp = int.Parse(inner.Substring(i + 2, 8), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                            sb.Append(char.ConvertFromUtf32(cp));
                            i += 9;
                        }
                        else if (next == 'n')
                        {
                            sb.Append('\n');
                            i++;
                        }
                        else if (next == 'r')
                        {
                            sb.Append('\r');
                            i++;
                        }
                        else if (next == 't')
                        {
                            sb.Append('\t');
                            i++;
                        }
                        else
                        {
                            sb.Append(next);
                            i++;
                        }
                    }
                    else
                    {
                        sb.Append(inner[i]);
                    }
                }
                return sb.ToString();
            }

            if (raw.Length >= 2 && raw[0] == '\'' && raw[raw.Length - 1] == '\'')
                return raw.Substring(1, raw.Length - 2).Replace("''", "'");

            return raw;
        }

        private static List<string> ParseGuidListField(string path, string fieldName)
        {
            string text = File.ReadAllText(path, Encoding.UTF8).Replace("\r\n", "\n");
            List<string> guids = new List<string>();
            Match header = Regex.Match(text, $@"^  {Regex.Escape(fieldName)}:[ \t]*(.*)$", RegexOptions.Multiline);
            if (!header.Success)
                return guids;

            if (header.Groups[1].Value.Trim() == "[]")
                return guids;

            int start = header.Index + header.Length;
            string[] lines = text.Substring(start).Split('\n');
            foreach (string line in lines)
            {
                if (line.Length == 0)
                    continue;
                if (!line.StartsWith("  - ", StringComparison.Ordinal))
                    break;
                Match gm = Regex.Match(line, @"guid:\s*([0-9a-fA-F]{32})");
                if (gm.Success)
                    guids.Add(gm.Groups[1].Value);
            }

            return guids;
        }

        private static string ParseSingleGuidField(string path, string fieldName)
        {
            string text = File.ReadAllText(path, Encoding.UTF8).Replace("\r\n", "\n");
            return ParseSingleGuidFromText(text, fieldName);
        }

        private static string ParseSingleGuidFromText(string text, string fieldName)
        {
            Match m = Regex.Match(text, $@"^  {Regex.Escape(fieldName)}:[ \t]*\{{[^}}]*guid:\s*([0-9a-fA-F]{{32}})", RegexOptions.Multiline);
            return m.Success ? m.Groups[1].Value : null;
        }

        private static List<List<string>> ParseCsv(string text)
        {
            if (text.Length > 0 && text[0] == '\uFEFF')
                text = text.Substring(1);

            List<List<string>> rows = new List<List<string>>();
            List<string> row = new List<string>();
            StringBuilder field = new StringBuilder();
            bool inQuotes = false;

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (inQuotes)
                {
                    if (c == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"')
                        {
                            field.Append('"');
                            i++;
                        }
                        else
                        {
                            inQuotes = false;
                        }
                    }
                    else
                    {
                        field.Append(c);
                    }
                }
                else if (c == '"')
                {
                    inQuotes = true;
                }
                else if (c == ',')
                {
                    row.Add(field.ToString());
                    field.Clear();
                }
                else if (c == '\r' || c == '\n')
                {
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                        i++;
                    row.Add(field.ToString());
                    field.Clear();
                    if (row.Count > 1 || row[0].Length > 0)
                        rows.Add(row);
                    row = new List<string>();
                }
                else
                {
                    field.Append(c);
                }
            }

            if (field.Length > 0 || row.Count > 0)
            {
                row.Add(field.ToString());
                if (row.Count > 1 || row[0].Length > 0)
                    rows.Add(row);
            }

            return rows;
        }

        private static IEnumerable<int> EnumerateCodePoints(string text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                {
                    yield return char.ConvertToUtf32(text[i], text[i + 1]);
                    i++;
                }
                else
                {
                    yield return text[i];
                }
            }
        }

        private static bool IsIgnored(int cp)
        {
            if (cp < 0x20 || cp == 0xFEFF || cp == 0x200B || cp == 0x200C || cp == 0x200D)
                return true;
            return cp <= 0xFFFF && char.IsWhiteSpace((char)cp);
        }

        private static void CheckTextCoverage(string text, HashSet<int> covered, string label, List<string> failures)
        {
            HashSet<int> missing = new HashSet<int>();
            foreach (int cp in EnumerateCodePoints(text))
            {
                if (!IsIgnored(cp) && !covered.Contains(cp))
                    missing.Add(cp);
            }
            if (missing.Count > 0)
                failures.Add($"{label}: {FormatMissing(missing)}");
        }

        private static string FormatMissing(IEnumerable<int> codePoints)
        {
            List<int> items = codePoints.OrderBy(cp => cp).ToList();
            IEnumerable<string> preview = items.Take(20).Select(cp => $"U+{cp:X4}({char.ConvertFromUtf32(cp)})");
            string result = string.Join(" ", preview);
            if (items.Count > 20)
                result += $" ... (+{items.Count - 20} more)";
            return result;
        }
    }
}

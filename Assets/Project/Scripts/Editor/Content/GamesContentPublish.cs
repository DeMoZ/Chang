using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Chang.Resources;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using Debug = DMZ.DebugSystem.DMZLogger;

namespace Chang.Editor.Content
{
    public static class GamesContentPublish
    {
        public const string TokenFileName = "r2_content_token.json";
        public const string ManifestFileName = "manifest.json";
        public const string RemoteName = "changr2";
        public const string ImmutableCacheControl = "public, max-age=31536000, immutable";
        public const string NoCacheControl = "no-cache";
        private const string BaseFileName = "base.json";
        private const string RemotePrefix = "RCLONE_CONFIG_CHANGR2_";

        private static readonly TimeSpan DefaultProcessTimeout = TimeSpan.FromMinutes(10);
        private static readonly Regex ContentVersionRegex = new("\\A[0-9a-f]{12}\\z", RegexOptions.Compiled | RegexOptions.CultureInvariant);
        private static readonly Regex AccountIdRegex = new("\\A[a-zA-Z0-9-]+\\z", RegexOptions.Compiled | RegexOptions.CultureInvariant);
        private static readonly Regex BucketRegex = new("\\A[a-z0-9][a-z0-9-]{1,61}[a-z0-9]\\z", RegexOptions.Compiled | RegexOptions.CultureInvariant);
        private static readonly Regex EnvironmentRegex = new("\\A[a-z0-9-]+\\z", RegexOptions.Compiled | RegexOptions.CultureInvariant);
        private static readonly string[] RequiredTokenFields = { "accountId", "bucket", "accessKeyId", "secretAccessKey" };

        private static bool _isPublishing;

        public static string DefaultTokenPath => Path.Combine(Application.dataPath, UtilitiesConstants.RelativePath, TokenFileName);

        public class R2Token
        {
            public string AccountId;
            public string Bucket;
            public string AccessKeyId;
            public string SecretAccessKey;
        }

        public class RcloneCommand
        {
            public string FileName;
            public string[] Arguments;
            public Dictionary<string, string> Environment;
        }

        public class RcloneResult
        {
            public int ExitCode;
            public string Output;
            public bool IsTimeout;

            public bool IsSuccess => ExitCode == 0 && !IsTimeout;
        }

        public class Result
        {
            public bool Success;
            public string Error;
            public string ContentVersion;
            public string Bucket;
            public string Environment;
            public string PublishedAt;
        }

        [MenuItem("Chang/Content/Publish games content to dev")]
        private static async void PublishToDevMenu()
        {
            if (_isPublishing)
            {
                Debug.LogWarning($"[{nameof(GamesContentPublish)}] [{nameof(PublishToDevMenu)}] Publish is already running");
                return;
            }

            _isPublishing = true;
            try
            {
                string tokenPath = DefaultTokenPath;
                if (!TryLoadToken(tokenPath, out _, out string tokenError))
                {
                    Debug.LogError($"[{nameof(GamesContentPublish)}] [{nameof(PublishToDevMenu)}] {tokenError}");
                    return;
                }

                string rclonePath = FindRclone();
                if (string.IsNullOrEmpty(rclonePath))
                {
                    Debug.LogError($"[{nameof(GamesContentPublish)}] [{nameof(PublishToDevMenu)}] {MissingRcloneError()}");
                    return;
                }

                GamesContentExport.Result exported;
                try
                {
                    exported = GamesContentExport.Export(GamesContentExport.OutputFolder);
                }
                catch (Exception e)
                {
                    Debug.LogError($"[{nameof(GamesContentPublish)}] [{nameof(PublishToDevMenu)}] Export failed: {e.Message}");
                    return;
                }

                Debug.Log($"[{nameof(GamesContentPublish)}] [{nameof(PublishToDevMenu)}] Publishing {exported.ContentVersion} to {AppEnvironment.Dev}...");

                var logs = new List<string>();
                Result result;
                try
                {
                    result = await Task.Run(() => Publish(
                        exported.Directory,
                        tokenPath,
                        AppEnvironment.Dev,
                        rcloneLocator: () => rclonePath,
                        log: message =>
                        {
                            lock (logs)
                            {
                                logs.Add(message);
                            }
                        }));
                }
                catch (Exception e)
                {
                    Debug.LogError($"[{nameof(GamesContentPublish)}] [{nameof(PublishToDevMenu)}] Publish failed: {e.GetType().Name}");
                    return;
                }

                lock (logs)
                {
                    foreach (string line in logs)
                    {
                        Debug.Log(line);
                    }
                }

                if (result.Success)
                {
                    Debug.Log($"[{nameof(GamesContentPublish)}] [{nameof(PublishToDevMenu)}] Published {result.ContentVersion} to {result.Environment} (bucket {result.Bucket}, publishedAt {result.PublishedAt})");
                }
                else
                {
                    Debug.LogError($"[{nameof(GamesContentPublish)}] [{nameof(PublishToDevMenu)}] Publish failed: {result.Error}");
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"[{nameof(GamesContentPublish)}] [{nameof(PublishToDevMenu)}] Publish failed: {e.GetType().Name}");
            }
            finally
            {
                _isPublishing = false;
            }
        }

        public static bool TryLoadToken(string tokenPath, out R2Token token, out string error)
        {
            token = null;
            error = null;

            if (string.IsNullOrWhiteSpace(tokenPath) || !File.Exists(tokenPath))
            {
                error = $"R2 token file not found: {tokenPath}";
                return false;
            }

            string text;
            try
            {
                text = File.ReadAllText(tokenPath, Encoding.UTF8);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                error = $"Failed to read R2 token file: {tokenPath}";
                return false;
            }

            JToken parsed;
            try
            {
                parsed = JToken.Parse(text);
            }
            catch (JsonException)
            {
                error = $"Invalid JSON in R2 token file: {tokenPath}";
                return false;
            }

            if (parsed is not JObject obj)
            {
                error = $"Invalid JSON object in R2 token file: {tokenPath}";
                return false;
            }

            var missing = new List<string>();
            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string field in RequiredTokenFields)
            {
                if (obj.TryGetValue(field, StringComparison.Ordinal, out JToken value)
                    && value.Type == JTokenType.String)
                {
                    string stringValue = value.Value<string>();
                    if (!string.IsNullOrWhiteSpace(stringValue))
                    {
                        values[field] = stringValue;
                        continue;
                    }
                }

                missing.Add(field);
            }

            if (missing.Count > 0)
            {
                error = $"Missing or empty fields in R2 token file: {string.Join(", ", missing)}";
                return false;
            }

            if (!AccountIdRegex.IsMatch(values["accountId"]))
            {
                error = "Invalid accountId in R2 token file";
                return false;
            }

            if (!BucketRegex.IsMatch(values["bucket"]))
            {
                error = "Invalid bucket in R2 token file";
                return false;
            }

            token = new R2Token
            {
                AccountId = values["accountId"],
                Bucket = values["bucket"],
                AccessKeyId = values["accessKeyId"],
                SecretAccessKey = values["secretAccessKey"],
            };
            return true;
        }

        public static string FindRclone(string pathVariable = null, string[] extraFolders = null, Func<string, bool> fileExists = null)
        {
            string binary = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "rclone.exe" : "rclone";
            pathVariable ??= Environment.GetEnvironmentVariable("PATH");
            fileExists ??= File.Exists;
            extraFolders ??= RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
                ? Array.Empty<string>()
                : new[] { "/opt/homebrew/bin", "/usr/local/bin", "/usr/bin" };

            if (!string.IsNullOrWhiteSpace(pathVariable))
            {
                foreach (string entry in pathVariable.Split(Path.PathSeparator))
                {
                    string folder = entry.Trim().Trim('"');
                    if (string.IsNullOrEmpty(folder))
                    {
                        continue;
                    }

                    string candidate;
                    try
                    {
                        candidate = Path.Combine(folder, binary);
                    }
                    catch (ArgumentException)
                    {
                        continue;
                    }

                    if (fileExists(candidate))
                    {
                        return candidate;
                    }
                }
            }

            foreach (string folder in extraFolders)
            {
                if (string.IsNullOrWhiteSpace(folder))
                {
                    continue;
                }

                string candidate;
                try
                {
                    candidate = Path.Combine(folder.Trim(), binary);
                }
                catch (ArgumentException)
                {
                    continue;
                }

                if (fileExists(candidate))
                {
                    return candidate;
                }
            }

            return null;
        }

        public static string BuildManifestJson(string contentVersion, DateTimeOffset publishedAtUtc)
        {
            string publishedAt = publishedAtUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
            return new JObject
            {
                ["contentVersion"] = contentVersion,
                ["publishedAt"] = publishedAt,
            }.ToString(Formatting.None);
        }

        public static Dictionary<string, string> BuildRcloneEnvironment(R2Token token)
        {
            return new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["RCLONE_CONFIG"] = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "NUL" : "/dev/null",
                [RemotePrefix + "TYPE"] = "s3",
                [RemotePrefix + "PROVIDER"] = "Cloudflare",
                [RemotePrefix + "ENV_AUTH"] = "false",
                [RemotePrefix + "ACCESS_KEY_ID"] = token.AccessKeyId,
                [RemotePrefix + "SECRET_ACCESS_KEY"] = token.SecretAccessKey,
                [RemotePrefix + "ENDPOINT"] = $"https://{token.AccountId}.r2.cloudflarestorage.com",
                [RemotePrefix + "REGION"] = "auto",
                [RemotePrefix + "NO_CHECK_BUCKET"] = "true",
            };
        }

        public static RcloneCommand BuildVersionUploadCommand(string rclonePath, string versionDirectory, string contentVersion, string environment, R2Token token)
        {
            string source = NormalizeDirectoryPath(versionDirectory);
            return new RcloneCommand
            {
                FileName = rclonePath,
                Arguments = new[]
                {
                    "copy",
                    source,
                    $"{RemoteName}:{token.Bucket}/{environment}/{contentVersion}",
                    "--ignore-existing",
                    "--header-upload",
                    $"Cache-Control: {ImmutableCacheControl}",
                },
                Environment = BuildRcloneEnvironment(token),
            };
        }

        public static RcloneCommand BuildManifestUploadCommand(string rclonePath, string manifestFilePath, string environment, R2Token token)
        {
            return new RcloneCommand
            {
                FileName = rclonePath,
                Arguments = new[]
                {
                    "copyto",
                    Path.GetFullPath(manifestFilePath),
                    $"{RemoteName}:{token.Bucket}/{environment}/{ManifestFileName}",
                    "--ignore-times",
                    "--header-upload",
                    $"Cache-Control: {NoCacheControl}",
                },
                Environment = BuildRcloneEnvironment(token),
            };
        }

        public static string SanitizeOutput(string text, R2Token token)
        {
            if (string.IsNullOrEmpty(text) || token == null)
            {
                return text ?? string.Empty;
            }

            string result = text;
            var secrets = new List<string>();
            AddSecretVariants(secrets, token.AccessKeyId);
            AddSecretVariants(secrets, token.SecretAccessKey);

            foreach (string secret in secrets.Distinct(StringComparer.Ordinal).OrderByDescending(s => s.Length))
            {
                result = result.Replace(secret, "[REDACTED]");
            }

            if (!string.IsNullOrEmpty(token.AccountId))
            {
                result = Regex.Replace(result, Regex.Escape(token.AccountId), "[REDACTED]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            }

            return result;
        }

        public static Result Publish(
            string versionDirectory,
            string tokenPath,
            string environment = AppEnvironment.Dev,
            Func<RcloneCommand, RcloneResult> runner = null,
            Func<string> rcloneLocator = null,
            Func<DateTimeOffset> utcNow = null,
            Action<string> log = null)
        {
            if (string.IsNullOrWhiteSpace(environment) || !EnvironmentRegex.IsMatch(environment))
            {
                return Failure("Invalid target environment");
            }

            if (!TryLoadToken(tokenPath, out R2Token token, out string tokenError))
            {
                return Failure(tokenError);
            }

            string rclonePath = (rcloneLocator ?? (() => FindRclone()))();
            if (string.IsNullOrWhiteSpace(rclonePath))
            {
                return Failure(MissingRcloneError());
            }

            if (string.IsNullOrWhiteSpace(versionDirectory) || !Directory.Exists(versionDirectory))
            {
                return Failure($"Export directory not found: {versionDirectory}");
            }

            string normalizedDirectory = NormalizeDirectoryPath(versionDirectory);
            string basePath = Path.Combine(normalizedDirectory, BaseFileName);
            if (!File.Exists(basePath))
            {
                return Failure($"Export base file not found: {basePath}");
            }

            string baseText;
            try
            {
                baseText = File.ReadAllText(basePath, Encoding.UTF8);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return Failure($"Failed to read export base file: {basePath}");
            }

            string contentVersion;
            try
            {
                if (JToken.Parse(baseText) is not JObject baseObj
                    || !baseObj.TryGetValue("contentVersion", StringComparison.Ordinal, out JToken versionToken)
                    || versionToken.Type != JTokenType.String)
                {
                    return Failure($"Missing contentVersion in {basePath}");
                }

                contentVersion = versionToken.Value<string>();
            }
            catch (JsonException)
            {
                return Failure($"Invalid JSON in {basePath}");
            }

            if (string.IsNullOrWhiteSpace(contentVersion) || !ContentVersionRegex.IsMatch(contentVersion))
            {
                return Failure($"Invalid contentVersion in {basePath}");
            }

            string directoryName = Path.GetFileName(normalizedDirectory);
            if (!string.Equals(directoryName, contentVersion, StringComparison.Ordinal))
            {
                return Failure($"Export directory name '{directoryName}' does not match contentVersion '{contentVersion}'");
            }

            runner ??= RunRclone;

            RcloneCommand versionCommand = BuildVersionUploadCommand(rclonePath, normalizedDirectory, contentVersion, environment, token);
            log?.Invoke($"[{nameof(GamesContentPublish)}] [{nameof(Publish)}] Uploading {contentVersion} to {environment}/{contentVersion} (bucket {token.Bucket})");
            RcloneResult versionResult = runner(versionCommand);
            if (!versionResult.IsSuccess)
            {
                string sanitized = SanitizeOutput(versionResult.Output, token);
                string reason = versionResult.IsTimeout
                    ? "Version upload timed out"
                    : $"Version upload failed (exit code {versionResult.ExitCode})";
                return Failure(string.IsNullOrEmpty(sanitized) ? reason : $"{reason}: {sanitized}");
            }

            DateTimeOffset now = (utcNow ?? (() => DateTimeOffset.UtcNow))().ToUniversalTime();
            string publishedAt = now.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
            string manifestJson = BuildManifestJson(contentVersion, now);
            string tempManifestPath = Path.Combine(Path.GetTempPath(), $"chang-games-manifest-{Guid.NewGuid():N}.json");

            try
            {
                File.WriteAllText(tempManifestPath, manifestJson, new UTF8Encoding(false));
                RcloneCommand manifestCommand = BuildManifestUploadCommand(rclonePath, tempManifestPath, environment, token);
                log?.Invoke($"[{nameof(GamesContentPublish)}] [{nameof(Publish)}] Uploading {environment}/{ManifestFileName} (version {contentVersion})");
                RcloneResult manifestResult = runner(manifestCommand);
                if (!manifestResult.IsSuccess)
                {
                    string sanitized = SanitizeOutput(manifestResult.Output, token);
                    string reason = manifestResult.IsTimeout
                        ? "Manifest upload timed out"
                        : $"Manifest upload failed (exit code {manifestResult.ExitCode})";
                    return Failure(string.IsNullOrEmpty(sanitized) ? reason : $"{reason}: {sanitized}");
                }
            }
            finally
            {
                try
                {
                    if (File.Exists(tempManifestPath))
                    {
                        File.Delete(tempManifestPath);
                    }
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }

            return new Result
            {
                Success = true,
                ContentVersion = contentVersion,
                Bucket = token.Bucket,
                Environment = environment,
                PublishedAt = publishedAt,
            };
        }

        private static RcloneResult RunRclone(RcloneCommand command)
        {
            var output = new StringBuilder();
            using var process = new Process();
            process.StartInfo = new ProcessStartInfo
            {
                FileName = command.FileName,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };

            foreach (string argument in command.Arguments)
            {
                process.StartInfo.ArgumentList.Add(argument);
            }

            foreach (KeyValuePair<string, string> pair in command.Environment)
            {
                process.StartInfo.Environment[pair.Key] = pair.Value;
            }

            process.OutputDataReceived += (_, e) => AppendLine(output, e.Data);
            process.ErrorDataReceived += (_, e) => AppendLine(output, e.Data);

            try
            {
                process.Start();
            }
            catch (Exception e)
            {
                return new RcloneResult
                {
                    ExitCode = -1,
                    Output = e.Message,
                };
            }

            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            process.StandardInput.Close();

            bool exited = process.WaitForExit((int)DefaultProcessTimeout.TotalMilliseconds);
            if (!exited)
            {
                try
                {
                    process.Kill();
                    process.WaitForExit(5000);
                }
                catch
                {
                }

                lock (output)
                {
                    return new RcloneResult
                    {
                        ExitCode = -1,
                        IsTimeout = true,
                        Output = output.ToString().Trim(),
                    };
                }
            }

            process.WaitForExit();
            lock (output)
            {
                return new RcloneResult
                {
                    ExitCode = process.ExitCode,
                    Output = output.ToString().Trim(),
                };
            }
        }

        private static void AppendLine(StringBuilder output, string line)
        {
            if (line == null)
            {
                return;
            }

            lock (output)
            {
                output.AppendLine(line);
            }
        }

        private static string NormalizeDirectoryPath(string path)
        {
            string fullPath = Path.GetFullPath(path);
            string root = Path.GetPathRoot(fullPath);
            if (string.Equals(fullPath, root, StringComparison.Ordinal))
            {
                return fullPath;
            }

            return fullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }

        private static void AddSecretVariants(List<string> secrets, string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return;
            }

            secrets.Add(value);
            string escaped = Uri.EscapeDataString(value);
            if (!string.Equals(escaped, value, StringComparison.Ordinal))
            {
                secrets.Add(escaped);
            }
        }

        private static string MissingRcloneError()
        {
            return RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
                ? "rclone not found in PATH"
                : "rclone not found in PATH or standard folders (/opt/homebrew/bin, /usr/local/bin, /usr/bin)";
        }

        private static Result Failure(string error)
        {
            return new Result
            {
                Success = false,
                Error = error,
            };
        }
    }
}

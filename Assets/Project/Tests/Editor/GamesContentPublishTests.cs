using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Chang.Editor.Content;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

public class GamesContentPublishTests
{
    private const string FakeVersion = "0d2ffd44d72c";
    private const string FakeAccountId = "FakeAccountId000011112222AA";
    private const string FakeBucket = "kruchaang-content";
    private const string FakeAccessKeyId = "FAKE_ACCESS_KEY_ID_1234567890";
    private const string FakeSecretAccessKey = "FAKE_SECRET+ACCESS/KEY_ABCDEFGHIJKLMNOPQRSTUVWXYZ";

    private string _folder;

    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"games-publish-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_folder);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, true);
        }
    }

    [Test]
    public void LoadToken_ValidJson_ReadsAllFields()
    {
        string tokenPath = WriteToken(FakeAccountId, FakeBucket, FakeAccessKeyId, FakeSecretAccessKey);

        bool ok = GamesContentPublish.TryLoadToken(tokenPath, out GamesContentPublish.R2Token token, out string error);

        Assert.IsTrue(ok, error);
        Assert.IsNull(error);
        Assert.AreEqual(FakeAccountId, token.AccountId);
        Assert.AreEqual(FakeBucket, token.Bucket);
        Assert.AreEqual(FakeAccessKeyId, token.AccessKeyId);
        Assert.AreEqual(FakeSecretAccessKey, token.SecretAccessKey);
    }

    [Test]
    public void LoadToken_MissingFile_FailsCleanly()
    {
        string tokenPath = Path.Combine(_folder, "missing.json");

        bool ok = GamesContentPublish.TryLoadToken(tokenPath, out GamesContentPublish.R2Token token, out string error);

        Assert.IsFalse(ok);
        Assert.IsNull(token);
        Assert.That(error, Does.Contain("not found"));
    }

    [Test]
    public void LoadToken_InvalidJson_FailsWithoutLeakingSecretsOrLengths()
    {
        string tokenPath = Path.Combine(_folder, "broken.json");
        File.WriteAllText(tokenPath, $"{{\"accessKeyId\":\"{FakeAccessKeyId}\",\"secretAccessKey\":\"{FakeSecretAccessKey}\"");

        bool ok = GamesContentPublish.TryLoadToken(tokenPath, out GamesContentPublish.R2Token token, out string error);

        Assert.IsFalse(ok);
        Assert.IsNull(token);
        Assert.That(error, Does.Contain("Invalid JSON"));
        AssertNoSecretsOrLengths(error.Replace(tokenPath, string.Empty));
    }

    [Test]
    public void LoadToken_NonObjectJson_FailsCleanly()
    {
        string tokenPath = Path.Combine(_folder, "array.json");
        File.WriteAllText(tokenPath, "[]");

        bool ok = GamesContentPublish.TryLoadToken(tokenPath, out GamesContentPublish.R2Token token, out string error);

        Assert.IsFalse(ok);
        Assert.IsNull(token);
        Assert.That(error, Does.Contain("Invalid JSON object"));
    }

    [Test]
    public void LoadToken_MissingOrEmptyOrNonStringFields_ListsFieldNamesWithoutLeakingValues()
    {
        string tokenPath = Path.Combine(_folder, "incomplete.json");
        File.WriteAllText(tokenPath, $"{{\"accountId\":\"{FakeAccountId}\",\"bucket\":123,\"accessKeyId\":\"   \"}}");

        bool ok = GamesContentPublish.TryLoadToken(tokenPath, out GamesContentPublish.R2Token token, out string error);

        Assert.IsFalse(ok);
        Assert.IsNull(token);
        Assert.That(error, Does.Contain("bucket"));
        Assert.That(error, Does.Contain("accessKeyId"));
        Assert.That(error, Does.Contain("secretAccessKey"));
        Assert.That(error, Does.Not.Contain("accountId"));
        Assert.That(error, Does.Not.Contain(FakeAccountId));
        Assert.That(error, Does.Not.Contain("123"));
        AssertNoSecretsOrLengths(error.Replace(tokenPath, string.Empty));
    }

    [TestCase("<copy from cloudflare>", FakeBucket, "accountId")]
    [TestCase(FakeAccountId, "INVALID_BUCKET", "bucket")]
    [TestCase(FakeAccountId + "\n", FakeBucket, "accountId")]
    [TestCase(FakeAccountId, FakeBucket + "\n", "bucket")]
    public void LoadToken_InvalidAccountIdOrBucket_FailsWithoutLeakingSecrets(string accountId, string bucket, string expectedField)
    {
        string tokenPath = WriteToken(accountId, bucket, FakeAccessKeyId, FakeSecretAccessKey);

        bool ok = GamesContentPublish.TryLoadToken(tokenPath, out GamesContentPublish.R2Token token, out string error);

        Assert.IsFalse(ok);
        Assert.IsNull(token);
        Assert.That(error, Does.Contain(expectedField));
        Assert.That(error, Does.Not.Contain(accountId));
        Assert.That(error, Does.Not.Contain(bucket));
        AssertNoSecretsOrLengths(error);
    }

    [Test]
    public void BuildManifestJson_FormatsContentVersionAndUtcIsoTimestamp()
    {
        var localTime = new DateTimeOffset(2026, 12, 19, 14, 5, 11, TimeSpan.FromHours(7));

        string json = GamesContentPublish.BuildManifestJson(FakeVersion, localTime);
        JObject obj = ParseRawObject(json);

        CollectionAssert.AreEquivalent(new[] { "contentVersion", "publishedAt" }, obj.Properties().Select(p => p.Name));
        Assert.AreEqual(FakeVersion, (string)obj["contentVersion"]);
        Assert.AreEqual("2026-12-19T07:05:11Z", (string)obj["publishedAt"]);
    }

    [Test]
    public void FindRclone_ChecksPathThenFallbackFoldersAndReturnsNullWhenMissing()
    {
        string binary = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "rclone.exe" : "rclone";
        string pathDir = Path.Combine(_folder, "path-bin");
        string fallbackDir = Path.Combine(_folder, "fallback-bin");
        string pathCandidate = Path.Combine(pathDir, binary);
        string fallbackCandidate = Path.Combine(fallbackDir, binary);
        string pathVar = string.Join(Path.PathSeparator.ToString(), new[] { Path.Combine(_folder, "empty-bin"), pathDir });

        string fromPath = GamesContentPublish.FindRclone(pathVar, new[] { fallbackDir }, p => p == pathCandidate || p == fallbackCandidate);
        string fromFallback = GamesContentPublish.FindRclone(pathVar, new[] { fallbackDir }, p => p == fallbackCandidate);
        string missing = GamesContentPublish.FindRclone(pathVar, new[] { fallbackDir }, _ => false);

        Assert.AreEqual(pathCandidate, fromPath);
        Assert.AreEqual(fallbackCandidate, fromFallback);
        Assert.IsNull(missing);
    }

    [Test]
    public void Publish_UploadsVersionThenManifestWithExpectedArgsEnvAndNoSecretsInArgsOrLogs()
    {
        string versionDir = CreateExportDir(FakeVersion);
        string tokenPath = WriteToken(FakeAccountId, FakeBucket, FakeAccessKeyId, FakeSecretAccessKey);
        var commands = new List<GamesContentPublish.RcloneCommand>();
        var logs = new List<string>();
        string capturedManifestJson = null;
        string capturedManifestPath = null;
        var now = new DateTimeOffset(2026, 12, 19, 7, 5, 11, TimeSpan.Zero);

        GamesContentPublish.Result result = GamesContentPublish.Publish(
            versionDir,
            tokenPath,
            "dev",
            runner: command =>
            {
                commands.Add(command);
                if (commands.Count == 2)
                {
                    capturedManifestPath = command.Arguments[1];
                    capturedManifestJson = File.ReadAllText(capturedManifestPath);
                }

                return new GamesContentPublish.RcloneResult { ExitCode = 0, Output = string.Empty };
            },
            rcloneLocator: () => "/fake/bin/rclone",
            utcNow: () => now,
            log: message => logs.Add(message));

        Assert.IsTrue(result.Success, result.Error);
        Assert.AreEqual(FakeVersion, result.ContentVersion);
        Assert.AreEqual(FakeBucket, result.Bucket);
        Assert.AreEqual("dev", result.Environment);
        Assert.AreEqual("2026-12-19T07:05:11Z", result.PublishedAt);
        Assert.AreEqual(2, commands.Count);

        GamesContentPublish.RcloneCommand versionCmd = commands[0];
        Assert.AreEqual("/fake/bin/rclone", versionCmd.FileName);
        CollectionAssert.AreEqual(
            new[]
            {
                "copy",
                Path.GetFullPath(versionDir),
                $"changr2:{FakeBucket}/dev/{FakeVersion}",
                "--ignore-existing",
                "--header-upload",
                "Cache-Control: public, max-age=31536000, immutable",
            },
            versionCmd.Arguments);

        GamesContentPublish.RcloneCommand manifestCmd = commands[1];
        Assert.AreEqual("/fake/bin/rclone", manifestCmd.FileName);
        Assert.AreEqual("copyto", manifestCmd.Arguments[0]);
        Assert.AreEqual($"changr2:{FakeBucket}/dev/manifest.json", manifestCmd.Arguments[2]);
        Assert.AreEqual("--ignore-times", manifestCmd.Arguments[3]);
        Assert.AreEqual("--header-upload", manifestCmd.Arguments[4]);
        Assert.AreEqual("Cache-Control: no-cache", manifestCmd.Arguments[5]);
        Assert.That(manifestCmd.Arguments, Does.Not.Contain("--ignore-existing"));
        Assert.IsFalse(File.Exists(capturedManifestPath));
        Assert.IsFalse(File.Exists(Path.Combine(versionDir, GamesContentPublish.ManifestFileName)));

        JObject manifest = ParseRawObject(capturedManifestJson);
        Assert.AreEqual(FakeVersion, (string)manifest["contentVersion"]);
        Assert.AreEqual("2026-12-19T07:05:11Z", (string)manifest["publishedAt"]);

        string expectedConfig = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "NUL" : "/dev/null";
        string escapedSecret = Uri.EscapeDataString(FakeSecretAccessKey);
        foreach (GamesContentPublish.RcloneCommand command in commands)
        {
            Assert.AreEqual(expectedConfig, command.Environment["RCLONE_CONFIG"]);
            Assert.AreEqual("s3", command.Environment["RCLONE_CONFIG_CHANGR2_TYPE"]);
            Assert.AreEqual("Cloudflare", command.Environment["RCLONE_CONFIG_CHANGR2_PROVIDER"]);
            Assert.AreEqual("false", command.Environment["RCLONE_CONFIG_CHANGR2_ENV_AUTH"]);
            Assert.AreEqual(FakeAccessKeyId, command.Environment["RCLONE_CONFIG_CHANGR2_ACCESS_KEY_ID"]);
            Assert.AreEqual(FakeSecretAccessKey, command.Environment["RCLONE_CONFIG_CHANGR2_SECRET_ACCESS_KEY"]);
            Assert.AreEqual($"https://{FakeAccountId}.r2.cloudflarestorage.com", command.Environment["RCLONE_CONFIG_CHANGR2_ENDPOINT"]);
            Assert.AreEqual("auto", command.Environment["RCLONE_CONFIG_CHANGR2_REGION"]);
            Assert.AreEqual("true", command.Environment["RCLONE_CONFIG_CHANGR2_NO_CHECK_BUCKET"]);

            string joinedArgs = string.Join(" ", command.Arguments);
            Assert.That(joinedArgs, Does.Not.Contain(FakeAccessKeyId));
            Assert.That(joinedArgs, Does.Not.Contain(FakeSecretAccessKey));
            Assert.That(joinedArgs, Does.Not.Contain(escapedSecret));
            Assert.That(joinedArgs, Does.Not.Contain(FakeAccountId).IgnoreCase);
        }

        Assert.That(logs, Is.Not.Empty);
        foreach (string line in logs)
        {
            AssertNoSecretsOrLengths(line);
        }
    }

    [Test]
    public void Publish_MissingRclone_FailsBeforeRunningCommands()
    {
        string versionDir = CreateExportDir(FakeVersion);
        string tokenPath = WriteToken(FakeAccountId, FakeBucket, FakeAccessKeyId, FakeSecretAccessKey);
        var logs = new List<string>();
        bool runnerCalled = false;

        GamesContentPublish.Result result = GamesContentPublish.Publish(
            versionDir,
            tokenPath,
            "dev",
            runner: _ =>
            {
                runnerCalled = true;
                return new GamesContentPublish.RcloneResult { ExitCode = 0 };
            },
            rcloneLocator: () => null,
            log: message => logs.Add(message));

        Assert.IsFalse(result.Success);
        Assert.IsFalse(runnerCalled);
        Assert.That(result.Error, Does.Contain("rclone"));
        AssertNoSecretsOrLengths(result.Error);
        Assert.That(logs, Is.Empty);
    }

    [Test]
    public void Publish_InvalidToken_FailsBeforeRcloneLookup()
    {
        string versionDir = CreateExportDir(FakeVersion);
        string tokenPath = Path.Combine(_folder, "missing-token.json");
        bool locatorCalled = false;
        bool runnerCalled = false;

        GamesContentPublish.Result result = GamesContentPublish.Publish(
            versionDir,
            tokenPath,
            "dev",
            runner: _ =>
            {
                runnerCalled = true;
                return new GamesContentPublish.RcloneResult { ExitCode = 0 };
            },
            rcloneLocator: () =>
            {
                locatorCalled = true;
                return "/fake/bin/rclone";
            });

        Assert.IsFalse(result.Success);
        Assert.IsFalse(locatorCalled);
        Assert.IsFalse(runnerCalled);
        Assert.That(result.Error, Does.Contain("not found"));
        AssertNoSecretsOrLengths(result.Error.Replace(tokenPath, string.Empty));
    }

    [Test]
    public void Publish_InvalidExportDirectoryOrBaseJsonOrVersionMismatch_FailsCleanly()
    {
        string tokenPath = WriteToken(FakeAccountId, FakeBucket, FakeAccessKeyId, FakeSecretAccessKey);
        bool runnerCalled = false;
        Func<GamesContentPublish.RcloneCommand, GamesContentPublish.RcloneResult> runner = _ =>
        {
            runnerCalled = true;
            return new GamesContentPublish.RcloneResult { ExitCode = 0 };
        };

        GamesContentPublish.Result missingDir = GamesContentPublish.Publish(
            Path.Combine(_folder, "does-not-exist"),
            tokenPath,
            "dev",
            runner: runner,
            rcloneLocator: () => "/fake/bin/rclone");

        string noBaseDir = Path.Combine(_folder, "no-base");
        Directory.CreateDirectory(noBaseDir);
        GamesContentPublish.Result missingBase = GamesContentPublish.Publish(
            noBaseDir,
            tokenPath,
            "dev",
            runner: runner,
            rcloneLocator: () => "/fake/bin/rclone");

        string badVersionDir = CreateExportDir("bad-version", "NOTHEX");
        GamesContentPublish.Result badVersion = GamesContentPublish.Publish(
            badVersionDir,
            tokenPath,
            "dev",
            runner: runner,
            rcloneLocator: () => "/fake/bin/rclone");

        string mismatchDir = CreateExportDir("aaaaaaaaaaaa", FakeVersion);
        GamesContentPublish.Result mismatch = GamesContentPublish.Publish(
            mismatchDir,
            tokenPath,
            "dev",
            runner: runner,
            rcloneLocator: () => "/fake/bin/rclone");

        Assert.IsFalse(runnerCalled);
        Assert.IsFalse(missingDir.Success);
        Assert.IsFalse(missingBase.Success);
        Assert.IsFalse(badVersion.Success);
        Assert.IsFalse(mismatch.Success);
        Assert.That(mismatch.Error, Does.Contain("does not match"));
    }

    [Test]
    public void Publish_VersionUploadFails_SkipsManifestAndRedactsSecrets()
    {
        string versionDir = CreateExportDir(FakeVersion);
        string tokenPath = WriteToken(FakeAccountId, FakeBucket, FakeAccessKeyId, FakeSecretAccessKey);
        var logs = new List<string>();
        int calls = 0;

        GamesContentPublish.Result result = GamesContentPublish.Publish(
            versionDir,
            tokenPath,
            "dev",
            runner: _ =>
            {
                calls++;
                return new GamesContentPublish.RcloneResult
                {
                    ExitCode = 1,
                    Output = $"PUT https://{FakeAccountId.ToLowerInvariant()}.r2.cloudflarestorage.com/ failed key={FakeAccessKeyId} secret={FakeSecretAccessKey} escaped={Uri.EscapeDataString(FakeSecretAccessKey)}",
                };
            },
            rcloneLocator: () => "/fake/bin/rclone",
            log: message => logs.Add(message));

        Assert.IsFalse(result.Success);
        Assert.AreEqual(1, calls);
        Assert.That(result.Error, Does.Contain("[REDACTED]"));
        AssertNoSecretsOrLengths(result.Error);
        foreach (string line in logs)
        {
            AssertNoSecretsOrLengths(line);
        }
    }

    [Test]
    public void Publish_ManifestUploadFails_DeletesTempFileAndRedactsSecrets()
    {
        string versionDir = CreateExportDir(FakeVersion);
        string tokenPath = WriteToken(FakeAccountId, FakeBucket, FakeAccessKeyId, FakeSecretAccessKey);
        string capturedManifestPath = null;
        int calls = 0;

        GamesContentPublish.Result result = GamesContentPublish.Publish(
            versionDir,
            tokenPath,
            "dev",
            runner: command =>
            {
                calls++;
                if (calls == 1)
                {
                    return new GamesContentPublish.RcloneResult { ExitCode = 0 };
                }

                capturedManifestPath = command.Arguments[1];
                return new GamesContentPublish.RcloneResult
                {
                    ExitCode = 2,
                    Output = $"PUT https://{FakeAccountId.ToLowerInvariant()}.r2.cloudflarestorage.com/ denied secret={FakeSecretAccessKey} escaped={Uri.EscapeDataString(FakeSecretAccessKey)}",
                };
            },
            rcloneLocator: () => "/fake/bin/rclone");

        Assert.IsFalse(result.Success);
        Assert.AreEqual(2, calls);
        Assert.IsNotNull(capturedManifestPath);
        Assert.IsFalse(File.Exists(capturedManifestPath));
        Assert.That(result.Error, Does.Contain("[REDACTED]"));
        AssertNoSecretsOrLengths(result.Error);
    }

    [Test]
    public void Publish_VersionUploadTimeout_SkipsManifestAndRedactsSecrets()
    {
        string versionDir = CreateExportDir(FakeVersion);
        string tokenPath = WriteToken(FakeAccountId, FakeBucket, FakeAccessKeyId, FakeSecretAccessKey);
        int calls = 0;

        GamesContentPublish.Result result = GamesContentPublish.Publish(
            versionDir,
            tokenPath,
            "dev",
            runner: _ =>
            {
                calls++;
                return new GamesContentPublish.RcloneResult
                {
                    ExitCode = -1,
                    IsTimeout = true,
                    Output = $"timeout talking to https://{FakeAccountId.ToLowerInvariant()}.r2.cloudflarestorage.com/ key={FakeAccessKeyId} secret={FakeSecretAccessKey}",
                };
            },
            rcloneLocator: () => "/fake/bin/rclone");

        Assert.IsFalse(result.Success);
        Assert.AreEqual(1, calls);
        Assert.That(result.Error, Does.Contain("timed out"));
        Assert.That(result.Error, Does.Contain("[REDACTED]"));
        AssertNoSecretsOrLengths(result.Error);
    }

    [Test]
    public void Publish_ManifestUploadTimeout_DeletesTempFileAndRedactsSecrets()
    {
        string versionDir = CreateExportDir(FakeVersion);
        string tokenPath = WriteToken(FakeAccountId, FakeBucket, FakeAccessKeyId, FakeSecretAccessKey);
        string capturedManifestPath = null;
        int calls = 0;

        GamesContentPublish.Result result = GamesContentPublish.Publish(
            versionDir,
            tokenPath,
            "dev",
            runner: command =>
            {
                calls++;
                if (calls == 1)
                {
                    return new GamesContentPublish.RcloneResult { ExitCode = 0 };
                }

                capturedManifestPath = command.Arguments[1];
                return new GamesContentPublish.RcloneResult
                {
                    ExitCode = -1,
                    IsTimeout = true,
                    Output = $"timeout secret={FakeSecretAccessKey} account={FakeAccountId.ToLowerInvariant()}",
                };
            },
            rcloneLocator: () => "/fake/bin/rclone");

        Assert.IsFalse(result.Success);
        Assert.AreEqual(2, calls);
        Assert.IsNotNull(capturedManifestPath);
        Assert.IsFalse(File.Exists(capturedManifestPath));
        Assert.That(result.Error, Does.Contain("timed out"));
        Assert.That(result.Error, Does.Contain("[REDACTED]"));
        AssertNoSecretsOrLengths(result.Error);
    }

    [TestCase("")]
    [TestCase("../prod")]
    [TestCase("dev\n")]
    public void Publish_InvalidEnvironment_FailsCleanly(string environment)
    {
        string versionDir = CreateExportDir(FakeVersion);
        string tokenPath = WriteToken(FakeAccountId, FakeBucket, FakeAccessKeyId, FakeSecretAccessKey);
        bool runnerCalled = false;

        GamesContentPublish.Result result = GamesContentPublish.Publish(
            versionDir,
            tokenPath,
            environment,
            runner: _ =>
            {
                runnerCalled = true;
                return new GamesContentPublish.RcloneResult { ExitCode = 0 };
            },
            rcloneLocator: () => "/fake/bin/rclone");

        Assert.IsFalse(result.Success);
        Assert.IsFalse(runnerCalled);
        Assert.That(result.Error, Does.Contain("environment"));
    }

    [Test]
    public void Publish_VersionDirectoryWithTrailingSeparator_NormalizesSourcePath()
    {
        string versionDir = CreateExportDir(FakeVersion);
        string withSeparator = versionDir + Path.DirectorySeparatorChar;
        string tokenPath = WriteToken(FakeAccountId, FakeBucket, FakeAccessKeyId, FakeSecretAccessKey);
        string capturedSource = null;

        GamesContentPublish.Result result = GamesContentPublish.Publish(
            withSeparator,
            tokenPath,
            "dev",
            runner: command =>
            {
                capturedSource ??= command.Arguments[1];
                return new GamesContentPublish.RcloneResult { ExitCode = 0 };
            },
            rcloneLocator: () => "/fake/bin/rclone");

        Assert.IsTrue(result.Success, result.Error);
        Assert.AreEqual(Path.GetFullPath(versionDir), capturedSource);
    }

    [TestCase("{broken", "Invalid JSON")]
    [TestCase("[]", "Missing contentVersion")]
    [TestCase("{}", "Missing contentVersion")]
    [TestCase("{\"contentVersion\":\"" + FakeVersion + "\\n\"}", "Invalid contentVersion")]
    public void Publish_MalformedOrMissingContentVersionBaseJson_FailsCleanly(string baseJson, string expectedError)
    {
        string dir = Path.Combine(_folder, FakeVersion);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "base.json"), baseJson);
        string tokenPath = WriteToken(FakeAccountId, FakeBucket, FakeAccessKeyId, FakeSecretAccessKey);
        bool runnerCalled = false;

        GamesContentPublish.Result result = GamesContentPublish.Publish(
            dir,
            tokenPath,
            "dev",
            runner: _ =>
            {
                runnerCalled = true;
                return new GamesContentPublish.RcloneResult { ExitCode = 0 };
            },
            rcloneLocator: () => "/fake/bin/rclone");

        Assert.IsFalse(result.Success);
        Assert.IsFalse(runnerCalled);
        Assert.That(result.Error, Does.Contain(expectedError));
    }

    [Test]
    public void Promote_DownloadsCopiesVersionAndUploadsManifestWithoutSecretsInArgs()
    {
        string tokenPath = WriteToken(FakeAccountId, FakeBucket, FakeAccessKeyId, FakeSecretAccessKey);
        var commands = new List<GamesContentPublish.RcloneCommand>();
        string capturedUploadJson = null;
        string capturedDownloadPath = null;
        string capturedUploadPath = null;
        var now = new DateTimeOffset(2026, 12, 29, 12, 0, 0, TimeSpan.Zero);

        GamesContentPublish.Result result = GamesContentPublish.Promote(
            "dev",
            "production",
            tokenPath,
            runner: command =>
            {
                commands.Add(command);
                if (commands.Count == 1)
                {
                    capturedDownloadPath = command.Arguments[2];
                    File.WriteAllText(capturedDownloadPath, $"{{\"contentVersion\":\"{FakeVersion}\",\"publishedAt\":\"2026-12-26T00:00:00Z\"}}");
                }
                else if (commands.Count == 3)
                {
                    capturedUploadPath = command.Arguments[1];
                    capturedUploadJson = File.ReadAllText(capturedUploadPath);
                }

                return new GamesContentPublish.RcloneResult { ExitCode = 0 };
            },
            rcloneLocator: () => "/fake/bin/rclone",
            utcNow: () => now);

        Assert.IsTrue(result.Success, result.Error);
        Assert.AreEqual(FakeVersion, result.ContentVersion);
        Assert.AreEqual("production", result.Environment);
        Assert.AreEqual("2026-12-29T12:00:00Z", result.PublishedAt);
        Assert.AreEqual(3, commands.Count);

        CollectionAssert.AreEqual(
            new[] { "copyto", $"changr2:{FakeBucket}/dev/manifest.json", capturedDownloadPath },
            commands[0].Arguments);
        CollectionAssert.AreEqual(
            new[]
            {
                "copy",
                $"changr2:{FakeBucket}/dev/{FakeVersion}",
                $"changr2:{FakeBucket}/production/{FakeVersion}",
                "--ignore-existing",
                "--header-upload",
                $"Cache-Control: {GamesContentPublish.ImmutableCacheControl}",
            },
            commands[1].Arguments);
        CollectionAssert.AreEqual(
            new[]
            {
                "copyto",
                capturedUploadPath,
                $"changr2:{FakeBucket}/production/manifest.json",
                "--ignore-times",
                "--header-upload",
                $"Cache-Control: {GamesContentPublish.NoCacheControl}",
            },
            commands[2].Arguments);

        foreach (GamesContentPublish.RcloneCommand cmd in commands)
        {
            foreach (string arg in cmd.Arguments)
            {
                if (arg == capturedDownloadPath || arg == capturedUploadPath)
                {
                    Assert.That(arg, Does.Not.Contain(FakeAccessKeyId));
                    Assert.That(arg, Does.Not.Contain(FakeSecretAccessKey));
                    Assert.That(arg, Does.Not.Contain(FakeAccountId).IgnoreCase);
                }
                else
                {
                    AssertNoSecretsOrLengths(arg);
                }
            }

            Assert.AreEqual(FakeAccessKeyId, cmd.Environment["RCLONE_CONFIG_CHANGR2_ACCESS_KEY_ID"]);
            Assert.AreEqual(FakeSecretAccessKey, cmd.Environment["RCLONE_CONFIG_CHANGR2_SECRET_ACCESS_KEY"]);
        }

        JObject uploaded = ParseRawObject(capturedUploadJson);
        Assert.AreEqual(FakeVersion, uploaded["contentVersion"].Value<string>());
        Assert.AreEqual("2026-12-29T12:00:00Z", uploaded["publishedAt"].Value<string>());
        Assert.IsFalse(File.Exists(capturedDownloadPath));
        Assert.IsFalse(File.Exists(capturedUploadPath));
    }

    [TestCase("", "production")]
    [TestCase("dev", "")]
    [TestCase("dev", "dev")]
    [TestCase("../dev", "production")]
    [TestCase("dev", "prod\n")]
    public void Promote_InvalidEnvironments_FailsCleanly(string from, string to)
    {
        string tokenPath = WriteToken(FakeAccountId, FakeBucket, FakeAccessKeyId, FakeSecretAccessKey);
        bool runnerCalled = false;

        GamesContentPublish.Result result = GamesContentPublish.Promote(
            from,
            to,
            tokenPath,
            runner: _ =>
            {
                runnerCalled = true;
                return new GamesContentPublish.RcloneResult { ExitCode = 0 };
            },
            rcloneLocator: () => "/fake/bin/rclone");

        Assert.IsFalse(result.Success);
        Assert.IsFalse(runnerCalled);
        Assert.That(result.Error, Does.Contain("environments"));
    }

    [Test]
    public void Promote_MissingTokenOrRclone_FailsCleanly()
    {
        string missingToken = Path.Combine(_folder, "missing.json");
        GamesContentPublish.Result tokenResult = GamesContentPublish.Promote("dev", "production", missingToken, rcloneLocator: () => "/fake/bin/rclone");
        Assert.IsFalse(tokenResult.Success);
        Assert.That(tokenResult.Error, Does.Contain("not found"));

        string tokenPath = WriteToken(FakeAccountId, FakeBucket, FakeAccessKeyId, FakeSecretAccessKey);
        GamesContentPublish.Result rcloneResult = GamesContentPublish.Promote("dev", "production", tokenPath, rcloneLocator: () => null);
        Assert.IsFalse(rcloneResult.Success);
        Assert.That(rcloneResult.Error, Does.Contain("rclone"));
    }

    [TestCase("download", "download failed")]
    [TestCase("copy", "promote copy failed")]
    [TestCase("upload", "upload failed")]
    public void Promote_RcloneStepFailure_RedactsSecretsAndStopsBeforeLaterSteps(string failAt, string expectedError)
    {
        string tokenPath = WriteToken(FakeAccountId, FakeBucket, FakeAccessKeyId, FakeSecretAccessKey);
        int calls = 0;

        GamesContentPublish.Result result = GamesContentPublish.Promote(
            "dev",
            "production",
            tokenPath,
            runner: command =>
            {
                calls++;
                bool shouldFail = (failAt == "download" && calls == 1)
                    || (failAt == "copy" && calls == 2)
                    || (failAt == "upload" && calls == 3);
                if (shouldFail)
                {
                    return new GamesContentPublish.RcloneResult
                    {
                        ExitCode = 3,
                        Output = $"key={FakeAccessKeyId} secret={FakeSecretAccessKey} account={FakeAccountId}",
                    };
                }

                if (calls == 1)
                {
                    File.WriteAllText(command.Arguments[2], $"{{\"contentVersion\":\"{FakeVersion}\"}}");
                }

                return new GamesContentPublish.RcloneResult { ExitCode = 0 };
            },
            rcloneLocator: () => "/fake/bin/rclone");

        Assert.IsFalse(result.Success);
        Assert.AreEqual(failAt == "download" ? 1 : failAt == "copy" ? 2 : 3, calls);
        Assert.That(result.Error, Does.Contain(expectedError));
        Assert.That(result.Error, Does.Contain("[REDACTED]"));
        AssertNoSecretsOrLengths(result.Error);
    }

    [TestCase("{broken", "Invalid JSON")]
    [TestCase("{}", "Missing contentVersion")]
    [TestCase("{\"contentVersion\":\"INVALID\"}", "Invalid contentVersion")]
    public void Promote_InvalidManifestContent_FailsWithoutCopying(string manifestJson, string expectedError)
    {
        string tokenPath = WriteToken(FakeAccountId, FakeBucket, FakeAccessKeyId, FakeSecretAccessKey);
        int calls = 0;

        GamesContentPublish.Result result = GamesContentPublish.Promote(
            "dev",
            "production",
            tokenPath,
            runner: command =>
            {
                calls++;
                File.WriteAllText(command.Arguments[2], manifestJson);
                return new GamesContentPublish.RcloneResult { ExitCode = 0 };
            },
            rcloneLocator: () => "/fake/bin/rclone");

        Assert.IsFalse(result.Success);
        Assert.AreEqual(1, calls);
        Assert.That(result.Error, Does.Contain(expectedError));
    }

    private string CreateExportDir(string directoryName, string baseVersion = null)
    {
        string dir = Path.Combine(_folder, directoryName);
        Directory.CreateDirectory(dir);
        string version = baseVersion ?? directoryName;
        File.WriteAllText(Path.Combine(dir, "base.json"), $"{{\"contentVersion\":\"{version}\"}}");
        File.WriteAllBytes(Path.Combine(dir, "sample.mp3"), new byte[] { 1, 2, 3 });
        return dir;
    }

    private string WriteToken(string accountId, string bucket, string accessKeyId, string secretAccessKey)
    {
        string path = Path.Combine(_folder, "r2_content_token.json");
        var obj = new JObject
        {
            ["accountId"] = accountId,
            ["bucket"] = bucket,
            ["accessKeyId"] = accessKeyId,
            ["secretAccessKey"] = secretAccessKey,
        };
        File.WriteAllText(path, obj.ToString());
        return path;
    }

    private static JObject ParseRawObject(string json)
    {
        using var stringReader = new StringReader(json);
        using var jsonReader = new JsonTextReader(stringReader) { DateParseHandling = DateParseHandling.None };
        return JObject.Load(jsonReader);
    }

    private static void AssertNoSecretsOrLengths(string text)
    {
        Assert.That(text, Does.Not.Contain(FakeAccessKeyId));
        Assert.That(text, Does.Not.Contain(FakeSecretAccessKey));
        Assert.That(text, Does.Not.Contain(Uri.EscapeDataString(FakeAccessKeyId)));
        Assert.That(text, Does.Not.Contain(Uri.EscapeDataString(FakeSecretAccessKey)));
        Assert.That(text, Does.Not.Contain(FakeAccountId).IgnoreCase);
        Assert.That(text, Does.Not.Contain(FakeAccessKeyId.Length.ToString()));
        Assert.That(text, Does.Not.Contain(FakeSecretAccessKey.Length.ToString()));
        Assert.That(text, Does.Not.Contain(FakeAccountId.Length.ToString()));
    }
}

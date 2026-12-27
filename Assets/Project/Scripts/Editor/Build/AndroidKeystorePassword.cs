using System;
using System.Diagnostics;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Chang.Editor.Build
{
    public static class AndroidKeystorePassword
    {
        private const string Service = "chang-android-keystore";
        private const int TimeoutMilliseconds = 30000;

        private const string Hint = "Keychain item '" + Service + "' is needed to sign the Android build: see " +
                                    "Docs/build-and-deploy.md -> Android signing. The alternative is to type the passwords " +
                                    "in Project Settings -> Player -> Android -> Publishing Settings.";

        public static bool TryFill()
        {
            string keystorePass = PlayerSettings.Android.keystorePass;
            string keyaliasPass = PlayerSettings.Android.keyaliasPass;

            if (!PlayerSettings.Android.useCustomKeystore)
            {
                return true;
            }

            if (!ShouldReadKeychain(true, keystorePass, keyaliasPass))
            {
                Debug.Log($"{nameof(AndroidKeystorePassword)}: the keystore passwords typed in the Editor are used");
                return true;
            }

            if (Application.platform != RuntimePlatform.OSXEditor)
            {
                Debug.LogError($"{nameof(AndroidKeystorePassword)}: the Keychain is available on macOS only. {Hint}");
                return false;
            }

            if (!TryRead(out string stdout, out int exitCode))
            {
                Debug.LogError($"{nameof(AndroidKeystorePassword)}: cannot read the password from the Keychain " +
                               $"(exit code {exitCode}). {Hint}");
                return false;
            }

            string password = ParseSecurityOutput(stdout);
            if (password == null)
            {
                Debug.LogError($"{nameof(AndroidKeystorePassword)}: the Keychain item is empty. {Hint}");
                return false;
            }

            if (string.IsNullOrEmpty(keystorePass))
            {
                PlayerSettings.Android.keystorePass = password;
            }

            if (string.IsNullOrEmpty(keyaliasPass))
            {
                PlayerSettings.Android.keyaliasPass = password;
            }

            Debug.Log($"{nameof(AndroidKeystorePassword)}: keystore password read from the Keychain ({Service})");
            return true;
        }

        internal static string ParseSecurityOutput(string stdout)
        {
            if (string.IsNullOrEmpty(stdout))
            {
                return null;
            }

            string password = stdout;
            if (password.EndsWith("\r\n", StringComparison.Ordinal))
            {
                password = password.Substring(0, password.Length - 2);
            }
            else if (password.EndsWith("\n", StringComparison.Ordinal))
            {
                password = password.Substring(0, password.Length - 1);
            }

            return password.Length == 0 ? null : password;
        }

        internal static bool ShouldReadKeychain(bool useCustomKeystore, string keystorePass, string keyaliasPass)
        {
            return useCustomKeystore && (string.IsNullOrEmpty(keystorePass) || string.IsNullOrEmpty(keyaliasPass));
        }

        private static bool TryRead(out string stdout, out int exitCode)
        {
            stdout = null;
            exitCode = -1;

            var startInfo = new ProcessStartInfo("/usr/bin/security", $"find-generic-password -s {Service} -w")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };

            try
            {
                using Process process = Process.Start(startInfo);
                if (process == null)
                {
                    return false;
                }

                var output = process.StandardOutput.ReadToEndAsync();
                process.StandardError.ReadToEndAsync();

                if (!process.WaitForExit(TimeoutMilliseconds))
                {
                    exitCode = -2;
                    process.Kill();
                    process.WaitForExit(5000);
                    return false;
                }

                process.WaitForExit();
                exitCode = process.ExitCode;
                stdout = output.Result;
                return exitCode == 0;
            }
            catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
            {
                return false;
            }
        }
    }
}

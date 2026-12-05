using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Chang.Games.Surfaces
{
    public static class GamePlatform
    {
        public const string WebGL = "webgl";
        public const string Telegram = "telegram";
        public const string Android = "android";
        public const string Ios = "ios";

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern string ChangGameFrame_GetStartHash();

        [DllImport("__Internal")]
        private static extern string ChangGameFrame_GetPageUrl();

        [DllImport("__Internal")]
        private static extern float ChangGameFrame_GetDevicePixelRatio();

        [DllImport("__Internal")]
        private static extern int ChangGameFrame_IsTelegramStored();
#else
        private static string ChangGameFrame_GetStartHash() => "";
        private static string ChangGameFrame_GetPageUrl() => "";
        private static float ChangGameFrame_GetDevicePixelRatio() => 1f;
        private static int ChangGameFrame_IsTelegramStored() => 0;
#endif

        public static string Detect()
        {
            switch (Application.platform)
            {
                case RuntimePlatform.WebGLPlayer:
                    return IsTelegramHash(ChangGameFrame_GetStartHash()) || ChangGameFrame_IsTelegramStored() == 1 ? Telegram : WebGL;
                case RuntimePlatform.Android:
                    return Android;
                case RuntimePlatform.IPhonePlayer:
                    return Ios;
                default:
#if UNITY_EDITOR
                    switch (UnityEditor.EditorUserBuildSettings.activeBuildTarget)
                    {
                        case UnityEditor.BuildTarget.Android:
                            return Android;
                        case UnityEditor.BuildTarget.iOS:
                            return Ios;
                    }
#endif
                    return WebGL;
            }
        }

        public static string GetPageUrl() => ChangGameFrame_GetPageUrl();

        public static float GetDevicePixelRatio() => ChangGameFrame_GetDevicePixelRatio();

        public static bool IsTelegramHash(string hash)
        {
            if (string.IsNullOrEmpty(hash))
                return false;

            foreach (var part in hash.TrimStart('#').Split('&'))
            {
                if (part.StartsWith("tgWebAppPlatform=", StringComparison.Ordinal) ||
                    part.StartsWith("tgWebAppData=", StringComparison.Ordinal))
                    return true;
            }

            return false;
        }
    }
}

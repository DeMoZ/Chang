using Chang.Games.Contracts;
using Chang.Games.Surfaces;
using UnityEngine;

namespace Chang.Games
{
    public static class GameLaunchPayload
    {
        public static LaunchPayload Build(string token, string env, string apiUrl, string contentUrl, string uiLang,
            string learnLang, string platform, SafeAreaPayload safeArea, bool muted, bool isGuest)
        {
            return new LaunchPayload
            {
                Token = token,
                Env = env,
                ApiUrl = apiUrl,
                ContentUrl = contentUrl,
                UiLang = uiLang,
                LearnLang = learnLang,
                Platform = platform,
                SafeArea = safeArea,
                Muted = muted,
                IsGuest = isGuest,
            };
        }

        public static SafeAreaPayload ToSafeArea(Rect safeArea, int screenWidth, int screenHeight, float pixelsPerCssPixel)
        {
            float scale = pixelsPerCssPixel > 0f ? pixelsPerCssPixel : 1f;
            return new SafeAreaPayload
            {
                Top = Mathf.Max(0f, screenHeight - safeArea.yMax) / scale,
                Right = Mathf.Max(0f, screenWidth - safeArea.xMax) / scale,
                Bottom = Mathf.Max(0f, safeArea.yMin) / scale,
                Left = Mathf.Max(0f, safeArea.xMin) / scale,
            };
        }

        public static SafeAreaPayload CurrentSafeArea()
        {
            float scale = 1f;
            switch (Application.platform)
            {
                case RuntimePlatform.Android:
                    scale = Screen.dpi > 0f ? Screen.dpi / 160f : 1f;
                    break;
                case RuntimePlatform.WebGLPlayer:
                    scale = GamePlatform.GetDevicePixelRatio();
                    break;
            }

            return ToSafeArea(Screen.safeArea, Screen.width, Screen.height, scale);
        }
    }
}

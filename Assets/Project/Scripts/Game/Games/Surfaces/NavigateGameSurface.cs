using System;
using System.Runtime.InteropServices;
using Chang.Games.Contracts;

namespace Chang.Games.Surfaces
{
    public class NavigateGameSurface : IGameSurface
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void ChangGameFrame_Navigate(string url);
#else
        private static void ChangGameFrame_Navigate(string url) { }
#endif

        public string Token { get; set; }
        public string Env { get; set; }
        public string ReturnUrl { get; set; }
        public Action BeforeNavigate { get; set; }

        public event Action<string> MessageReceived;
        public event Action BackPressed;
        public event Action Closed;
        public event Action Crashed;

        public void Open(string url)
        {
            if (GameUrls.GetOrigin(url) == null)
            {
                Crashed?.Invoke();
                return;
            }

            BeforeNavigate?.Invoke();
            ChangGameFrame_Navigate(GameUrls.BuildNavigateUrl(url, Token, Env, ReturnUrl));
        }

        public void Send(string message) { }

        public void Close() { }
    }
}

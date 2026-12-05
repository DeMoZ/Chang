using System;
using System.Runtime.InteropServices;
using Chang.Games.Contracts;
using UnityEngine;

namespace Chang.Games.Surfaces
{
    public class IframeGameSurface : IGameSurface
    {
        private const string ObjectName = "ChangGameFrame";

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern int ChangGameFrame_Open(string url, string origin, string objectName, string method);

        [DllImport("__Internal")]
        private static extern void ChangGameFrame_Send(string message);

        [DllImport("__Internal")]
        private static extern void ChangGameFrame_Close();
#else
        private static int ChangGameFrame_Open(string url, string origin, string objectName, string method) => 0;
        private static void ChangGameFrame_Send(string message) { }
        private static void ChangGameFrame_Close() { }
#endif

        private GameFrameReceiver _receiver;

        public event Action<string> MessageReceived;
        public event Action BackPressed;
        public event Action Closed;
        public event Action Crashed;
        public event Action<bool> VisibilityChanged;

        public void Open(string url)
        {
            Close();

            var origin = GameUrls.GetOrigin(url);
            if (origin == null)
            {
                Crashed?.Invoke();
                return;
            }

            var host = new GameObject(ObjectName);
            UnityEngine.Object.DontDestroyOnLoad(host);
            _receiver = host.AddComponent<GameFrameReceiver>();
            _receiver.MessageReceived += OnMessage;
            _receiver.VisibilityChanged += OnVisibility;

            if (ChangGameFrame_Open(GameUrls.WithHostMarker(url), origin, ObjectName, nameof(GameFrameReceiver.OnFrameMessage)) == 0)
            {
                DestroyReceiver();
                Crashed?.Invoke();
            }
        }

        public void Send(string message) => ChangGameFrame_Send(message);

        public void Close()
        {
            if (_receiver == null)
                return;

            ChangGameFrame_Close();
            DestroyReceiver();
            Closed?.Invoke();
        }

        private void OnMessage(string message) => MessageReceived?.Invoke(message);

        private void OnVisibility(bool isVisible) => VisibilityChanged?.Invoke(isVisible);

        private void DestroyReceiver()
        {
            _receiver.MessageReceived -= OnMessage;
            _receiver.VisibilityChanged -= OnVisibility;
            UnityEngine.Object.Destroy(_receiver.gameObject);
            _receiver = null;
        }
    }
}

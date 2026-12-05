using System;
using System.Threading;
using Chang.Games.Contracts;
using Cysharp.Threading.Tasks;
using UnityEngine;
using Debug = DMZ.DebugSystem.DMZLogger;

namespace Chang.Games.Surfaces
{
    public class AndroidWebViewGameSurface : IGameSurface
    {
        private const string ObjectName = "ChangGameWebView";
        private const string BridgeClass = "com.roman.kolychev.chang.gamewebview.GameWebViewBridge";
        private const float BackExitTimeoutSeconds = 2f;
        private const string ExtraAllowedOrigins = "https://kruchaang.cloudflareaccess.com";

        private GameWebViewReceiver _receiver;
        private CancellationTokenSource _backCts;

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
            _receiver = host.AddComponent<GameWebViewReceiver>();
            _receiver.MessageReceived += OnMessage;
            _receiver.BackPressed += OnBack;
            _receiver.Crashed += OnCrash;

            if (!CallBridge("open", GameUrls.WithHostMarker(url), origin, ObjectName, ExtraAllowedOrigins))
            {
                DestroyReceiver();
                Crashed?.Invoke();
            }
        }

        public void Send(string message) => CallBridge("send", message);

        public void Close()
        {
            if (_receiver == null)
                return;

            CancelBackTimer();
            CallBridge("close");
            DestroyReceiver();
            Closed?.Invoke();
        }

        private void OnMessage(string message) => MessageReceived?.Invoke(message);

        private void OnBack()
        {
            if (_backCts != null)
            {
                CancelBackTimer();
                BackPressed?.Invoke();
                return;
            }

            _backCts = new CancellationTokenSource();
            Send(GameBridge.Serialize(GameMessageTypes.Back));
            WaitForExitAnswerAsync(_backCts.Token).Forget();
        }

        private async UniTaskVoid WaitForExitAnswerAsync(CancellationToken ct)
        {
            bool isCanceled = await UniTask.Delay(TimeSpan.FromSeconds(BackExitTimeoutSeconds), DelayType.Realtime, cancellationToken: ct)
                .SuppressCancellationThrow();
            if (isCanceled)
                return;

            _backCts.Dispose();
            _backCts = null;
            BackPressed?.Invoke();
        }

        private void OnCrash() => Crashed?.Invoke();

        private void CancelBackTimer()
        {
            if (_backCts == null)
                return;

            _backCts.Cancel();
            _backCts.Dispose();
            _backCts = null;
        }

        private void DestroyReceiver()
        {
            _receiver.MessageReceived -= OnMessage;
            _receiver.BackPressed -= OnBack;
            _receiver.Crashed -= OnCrash;
            UnityEngine.Object.Destroy(_receiver.gameObject);
            _receiver = null;
        }

        private static bool CallBridge(string method, params object[] args)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                using var bridge = new AndroidJavaClass(BridgeClass);
                var callArgs = new object[args.Length + 1];
                callArgs[0] = activity;
                Array.Copy(args, 0, callArgs, 1, args.Length);
                bridge.CallStatic(method, callArgs);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[{nameof(AndroidWebViewGameSurface)}] [{nameof(CallBridge)}] {method} failed: {e.GetType().Name}");
                return false;
            }
#else
            return false;
#endif
        }
    }
}

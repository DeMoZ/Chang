using System;
using UnityEngine;

namespace Chang.Games.Surfaces
{
    public class GameWebViewReceiver : MonoBehaviour
    {
        public event Action<string> MessageReceived;
        public event Action BackPressed;
        public event Action Crashed;

        public void OnWebViewMessage(string message) => MessageReceived?.Invoke(message);

        public void OnWebViewBack(string unused) => BackPressed?.Invoke();

        public void OnWebViewCrash(string unused) => Crashed?.Invoke();
    }
}

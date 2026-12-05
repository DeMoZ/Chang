using System;
using UnityEngine;

namespace Chang.Games.Surfaces
{
    public class GameFrameReceiver : MonoBehaviour
    {
        public event Action<string> MessageReceived;

        public event Action<bool> VisibilityChanged;

        public void OnFrameMessage(string message) => MessageReceived?.Invoke(message);

        public void OnVisibilityChanged(string visible) => VisibilityChanged?.Invoke(visible == "1");
    }
}

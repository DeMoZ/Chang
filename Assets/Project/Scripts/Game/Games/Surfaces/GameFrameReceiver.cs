using System;
using UnityEngine;

namespace Chang.Games.Surfaces
{
    public class GameFrameReceiver : MonoBehaviour
    {
        public event Action<string> MessageReceived;

        public void OnFrameMessage(string message) => MessageReceived?.Invoke(message);
    }
}

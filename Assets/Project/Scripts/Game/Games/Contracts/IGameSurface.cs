using System;

namespace Chang.Games.Contracts
{
    public interface IGameSurface
    {
        event Action<string> MessageReceived;
        event Action BackPressed;
        event Action Closed;
        event Action Crashed;
        event Action<bool> VisibilityChanged;

        void Open(string url);
        void Send(string message);
        void Close();
    }
}

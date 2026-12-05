using System;
using System.Runtime.InteropServices;

namespace Chang.Games.Surfaces
{
    public class GameReturnRequest
    {
        public string GameId { get; private set; }

        public bool IsGame => !string.IsNullOrEmpty(GameId);

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern string ChangGameFrame_TakeReturnRequest();
#else
        private static string ChangGameFrame_TakeReturnRequest() => "";
#endif

        public static GameReturnRequest Take() => Parse(ChangGameFrame_TakeReturnRequest());

        public static GameReturnRequest Parse(string fragment)
        {
            if (string.IsNullOrEmpty(fragment))
                return null;

            var value = fragment.TrimStart('#');
            if (value == "games")
                return new GameReturnRequest();

            const string gamePrefix = "game=";
            if (value.StartsWith(gamePrefix, StringComparison.Ordinal) && value.Length > gamePrefix.Length)
                return new GameReturnRequest { GameId = Uri.UnescapeDataString(value.Substring(gamePrefix.Length)) };

            return null;
        }
    }
}

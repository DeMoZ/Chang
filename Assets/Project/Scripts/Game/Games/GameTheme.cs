using KruChaang.Games;
using TMPro;
using UnityEngine;

namespace Chang.Games
{
    public class GameTheme : IGameTheme
    {
        private readonly GamesHostConfig _config;

        public GameTheme(GamesHostConfig config)
        {
            _config = config;
        }

        public TMP_FontAsset Font => _config.Font;
        public TMP_FontAsset BoldFont => _config.BoldFont;
        public Color Accent => _config.Accent;
        public Color Surface => _config.Surface;
        public Color Text => _config.Text;
        public Color Positive => _config.Positive;
        public Color Negative => _config.Negative;
    }
}

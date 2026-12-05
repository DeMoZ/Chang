using UnityEngine;

namespace Chang.Games
{
    public class HostPause
    {
        public const int PausedFrameRate = 5;

        private float _timeScale;
        private bool _audioPause;
        private int _frameRate;

        public bool IsPaused { get; private set; }

        public void Pause()
        {
            if (IsPaused)
                return;

            _timeScale = Time.timeScale;
            _audioPause = AudioListener.pause;
            _frameRate = Application.targetFrameRate;

            Time.timeScale = 0f;
            AudioListener.pause = true;
            Application.targetFrameRate = PausedFrameRate;
            IsPaused = true;
        }

        public void Resume()
        {
            if (!IsPaused)
                return;

            Time.timeScale = _timeScale;
            AudioListener.pause = _audioPause;
            Application.targetFrameRate = _frameRate;
            IsPaused = false;
        }
    }
}

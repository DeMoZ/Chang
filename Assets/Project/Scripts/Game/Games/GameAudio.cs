using KruChaang.Games;
using UnityEngine;

namespace Chang.Games
{
    public class GameAudio : IGameAudio
    {
        private readonly AudioSource _audioSource;

        public GameAudio(AudioSource audioSource)
        {
            _audioSource = audioSource;
        }

        public bool Muted => AudioListener.pause || AudioListener.volume <= 0f;

        public void PlayOneShot(AudioClip clip, float volume)
        {
            if (Muted || clip == null)
            {
                return;
            }

            _audioSource.PlayOneShot(clip, volume);
        }
    }
}

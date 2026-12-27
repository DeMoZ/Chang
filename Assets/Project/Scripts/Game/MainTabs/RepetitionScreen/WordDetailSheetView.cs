using System;
using System.Collections.Generic;
using Chang.Services;
using Chang.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Chang
{
    public class WordDetailSheetView : MonoBehaviour
    {
        [SerializeField] private TMP_Text thaiText;
        [SerializeField] private TMP_Text phoneticsText;
        [SerializeField] private TMP_Text translationText;

        [SerializeField] private TMP_Text masteryText;
        [SerializeField] private Graphic[] meterSegments;
        [SerializeField] private Color meterOnColor;
        [SerializeField] private Color meterOffColor;

        [SerializeField] private GameObject historyRoot;
        [SerializeField] private TMP_Text historyText;
        [SerializeField] private Graphic[] historyDots;
        [SerializeField] private Color historyCorrectColor;
        [SerializeField] private Color historyWrongColor;

        [SerializeField] private PlayStopButton playBtn;
        [SerializeField] private PlayStopButton playSlowBtn;

        [SerializeField] private Button scrimCloseBtn;
        [SerializeField] private Button grabberCloseBtn;

        private Action _onClose;
        private Action _onPlayNormal;
        private Action _onPlaySlow;
        private PlayStopButton _playingBtn;

        public void SetCallbacks(Action onClose, Action onPlayNormal, Action onPlaySlow)
        {
            _onClose = onClose;
            _onPlayNormal = onPlayNormal;
            _onPlaySlow = onPlaySlow;
        }

        public void ClearCallbacks()
        {
            _onClose = null;
            _onPlayNormal = null;
            _onPlaySlow = null;
        }

        public void ShowContent(
            string thai,
            string phonetics,
            bool showPhonetics,
            string translation,
            int mark,
            int markMax,
            IReadOnlyList<bool> recentOutcomes)
        {
            SetText(thaiText, thai);

            if (phoneticsText != null)
            {
                phoneticsText.gameObject.SetActive(showPhonetics);
                phoneticsText.text = showPhonetics ? phonetics : string.Empty;
            }

            SetText(translationText, translation);
            SetText(masteryText, string.Format(
                LocalizationService.Localize("Lobby.WordDetail.Mastery", "Mastery {0} / {1}"),
                mark,
                markMax));

            SetMeter(mark);
            SetHistory(recentOutcomes);
            ResetAudioButtons();
        }

        public void SetAudioButtons(bool showNormal, bool normalInteractable, bool showSlow, bool slowInteractable)
        {
            SetAudioButton(playBtn, showNormal, normalInteractable);
            SetAudioButton(playSlowBtn, showSlow, slowInteractable);
        }

        public void SetSoundPlaying(bool isSlow, bool isPlaying)
        {
            PlayStopButton target = isSlow ? playSlowBtn : playBtn;
            if (isPlaying)
            {
                if (_playingBtn != null && _playingBtn != target)
                {
                    _playingBtn.SetPlay(true);
                }

                _playingBtn = target;
            }

            if (target != null)
            {
                target.SetPlay(!isPlaying);
            }

            if (!isPlaying && _playingBtn == target)
            {
                _playingBtn = null;
            }
        }

        public void SetActiveSoundPlaying(bool isPlaying)
        {
            if (_playingBtn != null)
            {
                _playingBtn.SetPlay(!isPlaying);
            }
        }

        public void ResetAudioButtons()
        {
            if (playBtn != null)
            {
                playBtn.SetPlay(true);
            }

            if (playSlowBtn != null)
            {
                playSlowBtn.SetPlay(true);
            }

            _playingBtn = null;
        }

        private void SetMeter(int mark)
        {
            if (meterSegments == null)
            {
                return;
            }

            int lit = Math.Clamp(mark, 0, meterSegments.Length);
            for (int i = 0; i < meterSegments.Length; i++)
            {
                if (meterSegments[i] != null)
                {
                    meterSegments[i].color = i < lit ? meterOnColor : meterOffColor;
                }
            }
        }

        private void SetHistory(IReadOnlyList<bool> recentOutcomes)
        {
            int available = historyDots != null ? historyDots.Length : 0;
            int total = recentOutcomes != null ? recentOutcomes.Count : 0;
            int count = Math.Min(total, available);

            if (historyRoot != null)
            {
                historyRoot.SetActive(count > 0);
            }

            if (count <= 0)
            {
                return;
            }

            SetText(historyText, string.Format(
                LocalizationService.Localize("Lobby.WordDetail.LastAnswers", "Last {0} answers"),
                count));

            int start = total - count;
            for (int i = 0; i < available; i++)
            {
                Graphic dot = historyDots[i];
                if (dot == null)
                {
                    continue;
                }

                bool active = i < count;
                dot.gameObject.SetActive(active);
                if (active)
                {
                    dot.color = recentOutcomes[start + i] ? historyCorrectColor : historyWrongColor;
                }
            }
        }

        private static void SetAudioButton(PlayStopButton control, bool visible, bool interactable)
        {
            if (control == null)
            {
                return;
            }

            control.gameObject.SetActive(visible);
            Button button = control.GetComponent<Button>();
            if (button != null)
            {
                button.interactable = interactable;
            }
        }

        private static void SetText(TMP_Text target, string value)
        {
            if (target != null)
            {
                target.text = value;
            }
        }

        private void OnEnable()
        {
            if (scrimCloseBtn != null) scrimCloseBtn.onClick.AddListener(OnCloseClick);
            if (grabberCloseBtn != null) grabberCloseBtn.onClick.AddListener(OnCloseClick);
            if (playBtn != null) playBtn.OnClick += OnPlayNormalClick;
            if (playSlowBtn != null) playSlowBtn.OnClick += OnPlaySlowClick;
        }

        private void OnDisable()
        {
            if (scrimCloseBtn != null) scrimCloseBtn.onClick.RemoveListener(OnCloseClick);
            if (grabberCloseBtn != null) grabberCloseBtn.onClick.RemoveListener(OnCloseClick);
            if (playBtn != null) playBtn.OnClick -= OnPlayNormalClick;
            if (playSlowBtn != null) playSlowBtn.OnClick -= OnPlaySlowClick;
        }

        private void OnCloseClick()
        {
            _onClose?.Invoke();
        }

        private void OnPlayNormalClick()
        {
            SwitchPlayingButton(playBtn);
            _onPlayNormal?.Invoke();
        }

        private void OnPlaySlowClick()
        {
            SwitchPlayingButton(playSlowBtn);
            _onPlaySlow?.Invoke();
        }

        private void SwitchPlayingButton(PlayStopButton target)
        {
            if (_playingBtn != null && _playingBtn != target)
            {
                _playingBtn.SetPlay(true);
            }

            _playingBtn = target;
        }
    }
}

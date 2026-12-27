using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Chang
{
    public class OverviewLogItem : MonoBehaviour
    {
        [SerializeField] private TMP_Text text;
        [SerializeField] private TMP_Text mark;

        [Tooltip("How many times the word was shown")]
        [SerializeField] private TMP_Text totalShown;

        [Tooltip("Last time the word was shown")]
        [SerializeField] private TMP_Text date;

        // todo chang implement this logic
        [Tooltip("Repetition iteration number. The bigger the number, the less show priority. Will reset to 0 after each wront answer")]
        [SerializeField] private TMP_Text timeStep;

        [SerializeField] private Button button;

        private Action _onClick;

        public void Set(string text,
        string mark,
        string totalShown,
        string date,
        string timeStep,
        Action onClick = null)
        {
            SetText(this.text, text);
            SetText(this.mark, mark);
            SetText(this.totalShown, totalShown);
            SetText(this.date, date);
            SetText(this.timeStep, timeStep);

            _onClick = onClick;
            if (button != null)
            {
                button.onClick.RemoveListener(HandleClick);
                if (_onClick != null)
                {
                    button.onClick.AddListener(HandleClick);
                }
            }
        }

        private void OnDisable()
        {
            if (button != null)
            {
                button.onClick.RemoveListener(HandleClick);
            }
        }

        private void OnDestroy()
        {
            if (button != null)
            {
                button.onClick.RemoveListener(HandleClick);
            }

            _onClick = null;
        }

        private void HandleClick()
        {
            _onClick?.Invoke();
        }

        private static void SetText(TMP_Text target, string value)
        {
            if (target != null)
            {
                target.text = value;
            }
        }
    }
}
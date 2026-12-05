using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Chang.Games
{
    public class GameCardData
    {
        public string Id;
        public Sprite Icon;
        public string Title;
        public string Description;
        public string LockedReason;
        public bool IsLocked => !string.IsNullOrEmpty(LockedReason);
    }

    public class GameCardItem : MonoBehaviour
    {
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text description;
        [SerializeField] private Button button;
        [SerializeField] private GameObject lockedRoot;
        [SerializeField] private TMP_Text lockedReason;

        public void SetIcon(Sprite sprite)
        {
            icon.sprite = sprite;
            icon.enabled = sprite != null;
        }

        public void Set(GameCardData data, Action<string> onClick)
        {
            SetIcon(data.Icon);
            title.text = data.Title;
            description.text = data.Description;
            lockedRoot.SetActive(data.IsLocked);
            lockedReason.text = data.LockedReason;
            button.interactable = !data.IsLocked;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => onClick(data.Id));
        }
    }
}

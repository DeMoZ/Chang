using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Chang.Games
{
    public class GamesView : MonoBehaviour
    {
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private Transform cardContainer;
        [SerializeField] private GameCardItem cardPrefab;
        [SerializeField] private GameObject errorRoot;
        [SerializeField] private TMP_Text errorText;
        [SerializeField] private Button retryButton;

        private readonly Dictionary<string, GameCardItem> _cards = new();

        public void SetTitle(string title)
        {
            titleText.text = title;
        }

        public void Set(List<GameCardData> cards, Action<string> onCardClicked)
        {
            Clear();
            errorRoot.SetActive(false);

            foreach (GameCardData card in cards)
            {
                GameCardItem item = Instantiate(cardPrefab, cardContainer);
                item.Set(card, onCardClicked);
                _cards[card.Id] = item;
            }
        }

        public void ShowError(string message, Action onRetry)
        {
            Clear();
            errorText.text = message;
            retryButton.onClick.RemoveAllListeners();
            retryButton.onClick.AddListener(() => onRetry());
            errorRoot.SetActive(true);
        }

        public void SetIcon(string gameId, Sprite icon)
        {
            if (_cards.TryGetValue(gameId, out GameCardItem card) && card != null)
            {
                card.SetIcon(icon);
            }
        }

        private void Clear()
        {
            _cards.Clear();
            foreach (Transform child in cardContainer)
            {
                if (child.gameObject != errorRoot)
                {
                    Destroy(child.gameObject);
                }
            }
        }
    }
}

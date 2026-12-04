using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Chang.Games
{
    public class GamesView : MonoBehaviour
    {
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private Transform cardContainer;
        [SerializeField] private GameCardItem cardPrefab;

        public void SetTitle(string title)
        {
            titleText.text = title;
        }

        public void Set(List<GameCardData> cards, Action<string> onCardClicked)
        {
            foreach (Transform child in cardContainer)
            {
                Destroy(child.gameObject);
            }

            foreach (GameCardData card in cards)
            {
                Instantiate(cardPrefab, cardContainer).Set(card, onCardClicked);
            }
        }
    }
}

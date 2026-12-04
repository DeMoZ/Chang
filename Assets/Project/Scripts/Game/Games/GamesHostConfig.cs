using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Chang.Games
{
    public enum ProductType
    {
        NonConsumable
    }

    [Serializable]
    public class GameProduct
    {
        public string Id;
        public ProductType Type;
        public string DevPriceText;
    }

    [CreateAssetMenu(fileName = "GamesHostConfig", menuName = "Chang/Games Host Config")]
    public class GamesHostConfig : ScriptableObject
    {
        /// <summary>
        /// Assets/Project/Resources/GamesHostConfig.asset
        /// </summary>
        public const string ResourcePath = "GamesHostConfig";

        [Min(0)] public float CorrectFeedbackSeconds = 0.5f;
        [Min(0)] public float SaveIntervalSeconds = 10f;

        public List<GameProduct> Products = new()
        {
            new GameProduct { Id = "mytharmy.full", Type = ProductType.NonConsumable, DevPriceText = "175 THB" }
        };

        [Header("Theme (design-system tokens: Prompt/Regular, Prompt/Bold, Lotus, Rice paper, Ink, Jade, Coral)")]
        public TMP_FontAsset Font;
        public TMP_FontAsset BoldFont;
        public Color Accent = Color.white;
        public Color Surface = Color.white;
        public Color Text = Color.black;
        public Color Positive = Color.green;
        public Color Negative = Color.red;

        public GameProduct GetProduct(string productId) => Products.Find(product => product.Id == productId);
    }
}

using System.Collections.Generic;
using KruChaang.Games;
using UnityEngine;

namespace Chang.Games
{
    [CreateAssetMenu(fileName = "GamesCatalog", menuName = "Chang/Games Catalog")]
    public class GamesCatalog : ScriptableObject
    {
        /// <summary>
        /// Assets/Project/Resources/GamesCatalog.asset
        /// </summary>
        public const string ResourcePath = "GamesCatalog";

        public List<MinigameDefinition> Games = new();
        public List<MinigameDefinition> DevGames = new();
    }
}

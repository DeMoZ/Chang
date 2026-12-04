using System;
using Assets.SimpleLocalization.Scripts;
using KruChaang.Games;
using UnityEngine;

namespace Chang.Games
{
    public class GameLocalization : IGameLocalization
    {
        private readonly LocalizationTable _table;

        public GameLocalization(TextAsset csv)
        {
            _table = LocalizationTable.Parse(csv != null ? csv.text : null);
        }

        public event Action Changed
        {
            add => LocalizationManager.OnLocalizationChanged += value;
            remove => LocalizationManager.OnLocalizationChanged -= value;
        }

        public string Get(string key, string fallback)
        {
            return _table.TryGet(key, LocalizationManager.Language, out string text) ? text : fallback;
        }
    }
}

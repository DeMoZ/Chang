using System;
using Assets.SimpleLocalization.Scripts;
using KruChaang.Games;
using UnityEngine;

namespace Chang.Games
{
    public class GameLocalization : IGameLocalization, IDisposable
    {
        private readonly LocalizationTable _table;

        public GameLocalization(TextAsset csv)
        {
            _table = LocalizationTable.Parse(csv != null ? csv.text : null);
            LocalizationManager.OnLocalizationChanged += OnLocalizationChanged;
        }

        public event Action Changed;

        public void Dispose()
        {
            LocalizationManager.OnLocalizationChanged -= OnLocalizationChanged;
            Changed = null;
        }

        private void OnLocalizationChanged()
        {
            Changed?.Invoke();
        }

        public string Get(string key, string fallback)
        {
            return _table.TryGet(key, LocalizationManager.Language, out string text) ? text : fallback;
        }
    }
}

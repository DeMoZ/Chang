using System;
using System.Collections.Generic;
using System.Threading;
using Chang.Services;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using Assets.SimpleLocalization.Scripts;
using Zenject;
using Debug = DMZ.DebugSystem.DMZLogger;

namespace Chang.Games
{
    public class GamesController : IViewController
    {
        private readonly GamesView _view;
        private readonly GamesCatalogClient _catalogClient;
        private readonly Dictionary<string, Sprite> _icons = new();

        private Action<string> _onGameClicked;
        private CancellationToken _ct;

        [Inject]
        public GamesController(GamesView view, GamesCatalogClient catalogClient)
        {
            _view = view;
            _catalogClient = catalogClient;
        }

        public void Dispose()
        {
            foreach (Sprite sprite in _icons.Values)
            {
                if (sprite != null)
                {
                    UnityEngine.Object.Destroy(sprite.texture);
                    UnityEngine.Object.Destroy(sprite);
                }
            }

            _icons.Clear();
        }

        public void Init(Action<string> onGameClicked)
        {
            _onGameClicked = onGameClicked;
        }

        public void SetViewActive(bool active)
        {
            _view.gameObject.SetActive(active);
        }

        public UniTask SetAsync(CancellationToken ct)
        {
            _ct = ct;
            return LoadAsync(false);
        }

        private async UniTask LoadAsync(bool force)
        {
            _view.SetTitle(LocalizationService.Localize("Lobby.Tab.Games", "Games"));

            GamesCatalogResult result = await _catalogClient.GetAsync(force);
            if (_ct.IsCancellationRequested)
                return;

            if (result.Games == null)
            {
                _view.ShowError(LocalizationService.Localize("Games.CatalogError", "Could not load the games"), OnRetry);
                return;
            }

            string languageCode = GameLanguageCodes.Get(LocalizationManager.Language);
            var cards = new List<GameCardData>();
            foreach (GameCatalogEntry entry in result.Games)
            {
                _icons.TryGetValue(entry.IconUrl ?? string.Empty, out Sprite icon);
                cards.Add(new GameCardData
                {
                    Id = entry.Id,
                    Icon = icon,
                    Title = entry.GetTitle(languageCode),
                    Description = entry.GetDescription(languageCode),
                });
            }

            _view.Set(cards, _onGameClicked);

            foreach (GameCatalogEntry entry in result.Games)
            {
                if (!string.IsNullOrEmpty(entry.IconUrl) && !_icons.ContainsKey(entry.IconUrl))
                {
                    LoadIconAsync(entry).Forget();
                }
            }
        }

        private void OnRetry()
        {
            LoadAsync(true).Forget();
        }

        private async UniTaskVoid LoadIconAsync(GameCatalogEntry entry)
        {
            _icons[entry.IconUrl] = null;
            using var request = UnityWebRequestTexture.GetTexture(entry.IconUrl);
            request.timeout = 15;

            try
            {
                await request.SendWebRequest();
            }
            catch (UnityWebRequestException)
            {
                Debug.LogWarning($"[{nameof(GamesController)}] [{nameof(LoadIconAsync)}] Icon of {entry.Id} failed: {request.error}");
                _icons.Remove(entry.IconUrl);
                return;
            }

            Texture2D texture = DownloadHandlerTexture.GetContent(request);
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
            _icons[entry.IconUrl] = sprite;
            _view.SetIcon(entry.Id, sprite);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Threading;
using Chang.Services;
using Cysharp.Threading.Tasks;
using KruChaang.Games;
using Zenject;

namespace Chang.Games
{
    public class GamesController : IViewController
    {
        private readonly GamesView _view;
        private readonly GamesCatalog _catalog;
        private readonly RepetitionService _repetitionService;
        private readonly Dictionary<string, GameLocalization> _localizations = new();

        private Action<string> _onGameClicked;

        [Inject]
        public GamesController(GamesView view, GamesCatalog catalog, RepetitionService repetitionService)
        {
            _view = view;
            _catalog = catalog;
            _repetitionService = repetitionService;
        }

        public void Dispose()
        {
            foreach (GameLocalization localization in _localizations.Values)
            {
                localization.Dispose();
            }
        }

        public void Init(Action<string> onGameClicked)
        {
            _onGameClicked = onGameClicked;
        }

        public void SetViewActive(bool active)
        {
            _view.gameObject.SetActive(active);
        }

        public async UniTask SetAsync(CancellationToken ct)
        {
            await UniTask.Yield(ct);

            var cards = new List<GameCardData>();
            bool hasPlayedWords = _repetitionService.HasPlayedWords();

            foreach (MinigameDefinition definition in _catalog.Games)
            {
                cards.Add(CreateCard(definition, hasPlayedWords));
            }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            foreach (MinigameDefinition definition in _catalog.DevGames)
            {
                cards.Add(CreateCard(definition, hasPlayedWords));
            }
#endif
            _view.SetTitle(LocalizationService.Localize("Games.Title", "Games"));
            _view.Set(cards, _onGameClicked);
        }

        private GameCardData CreateCard(MinigameDefinition definition, bool hasPlayedWords)
        {
            if (!_localizations.TryGetValue(definition.Id, out GameLocalization localization))
            {
                localization = new GameLocalization(definition.Localization);
                _localizations[definition.Id] = localization;
            }

            return new GameCardData
            {
                Id = definition.Id,
                Icon = definition.Icon,
                Title = localization.Get(definition.TitleKey, definition.TitleFallback),
                Description = localization.Get(definition.DescriptionKey, definition.DescriptionFallback),
                LockedReason = definition.RequiresPlayedWords && !hasPlayedWords
                    ? LocalizationService.Localize("Games.Card.NeedsLesson", "Play a lesson first")
                    : null
            };
        }
    }
}

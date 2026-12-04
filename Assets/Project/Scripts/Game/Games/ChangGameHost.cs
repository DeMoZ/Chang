using System;
using Chang.Services;
using KruChaang.Games;
using Zenject;

namespace Chang.Games
{
    public class ChangGameHost : IGameHost
    {
        private readonly ProfileService _profileService;
        private readonly GamesHostConfig _config;

        private GameSaveService _saveService;
        private GameLocalization _localization;

        public event Action ExitRequested;
        public event Action SignInRequested;

        public IPlayerContext Player { get; }
        public IQuestionService Questions { get; }
        public IEntitlements Entitlements { get; }
        public IGameAudio Audio { get; }
        public IGameTheme Theme { get; }
        public IGameSave Save => _saveService;
        public IGameLocalization Localization => _localization;
        public GameSaveService SaveService => _saveService;

        [Inject]
        public ChangGameHost(IPlayerContext player, IQuestionService questions, IEntitlements entitlements,
            IGameAudio audio, IGameTheme theme, ProfileService profileService, GamesHostConfig config)
        {
            Player = player;
            Questions = questions;
            Entitlements = entitlements;
            Audio = audio;
            Theme = theme;
            _profileService = profileService;
            _config = config;
        }

        public void Begin(MinigameDefinition definition)
        {
            _saveService = new GameSaveService(definition.Id, _profileService, _config);
            _localization = new GameLocalization(definition.Localization);
        }

        public void End()
        {
            _saveService = null;
            _localization?.Dispose();
            _localization = null;
        }

        public void RequestExit()
        {
            ExitRequested?.Invoke();
        }

        public void RequestSignIn()
        {
            if (!Player.IsGuest)
            {
                return;
            }

            SignInRequested?.Invoke();
        }
    }
}

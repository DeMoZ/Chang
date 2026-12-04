using Chang.Resources;
using Chang.Services;
using KruChaang.Games;
using Popup;
using UnityEngine;
using Zenject;

namespace Chang.Games
{
    public class QuestionService : IQuestionService
    {
        private readonly QuestionPanelView _view;
        private readonly RepetitionService _repetitionService;
        private readonly QuestionPresetBuilder _builder;
        private readonly GameBus _bus;
        private readonly ProfileService _profileService;
        private readonly PagesSoundController _soundController;
        private readonly IResourcesManager _assetManager;
        private readonly WordPathHelper _wordPathHelper;
        private readonly PopupManager _popupManager;
        private readonly GamesHostConfig _config;

        private QuestionSession _session;

        [Inject]
        public QuestionService(QuestionPanelView view, RepetitionService repetitionService,
            QuestionPresetBuilder builder, GameBus bus, ProfileService profileService,
            PagesSoundController soundController, IResourcesManager assetManager, WordPathHelper wordPathHelper,
            PopupManager popupManager, GamesHostConfig config)
        {
            _view = view;
            _repetitionService = repetitionService;
            _builder = builder;
            _bus = bus;
            _profileService = profileService;
            _soundController = soundController;
            _assetManager = assetManager;
            _wordPathHelper = wordPathHelper;
            _popupManager = popupManager;
            _config = config;
        }

        public QuestionAvailability GetAvailability(QuestionPreset preset)
        {
            if (!PresetRules.Validate(preset))
            {
                return new QuestionAvailability(QuestionAvailabilityState.Unsupported);
            }

            (bool needsWords, int minSentenceWords) = PresetRules.RequiredContent(preset);

            if (needsWords)
            {
                return _repetitionService.HasPlayedWords()
                    ? new QuestionAvailability(QuestionAvailabilityState.Available)
                    : new QuestionAvailability(QuestionAvailabilityState.NeedsPlayedWords);
            }

            return _repetitionService.HasPlayedSentences(minSentenceWords)
                ? new QuestionAvailability(QuestionAvailabilityState.Available)
                : new QuestionAvailability(QuestionAvailabilityState.NeedsPlayedSentences, minSentenceWords);
        }

        public void CloseSession()
        {
            _session?.Close();
        }

        public IQuestionSession Open(QuestionPreset preset, RectTransform area)
        {
            if (!GetAvailability(preset).IsAvailable)
            {
                return null;
            }

            _session?.Close();

            QuestionSession session = new(preset, area, _view, _builder, _bus, _profileService, _soundController,
                _assetManager, _wordPathHelper, _popupManager, _config.CorrectFeedbackSeconds);
            session.Closed += () =>
            {
                if (_session == session)
                {
                    _session = null;
                }
            };

            _session = session;
            session.Start();
            return session;
        }
    }
}

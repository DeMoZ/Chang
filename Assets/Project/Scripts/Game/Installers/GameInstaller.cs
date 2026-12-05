using Chang.FSM;
using Chang.Games;
using UnityEngine;
using Zenject;
using Chang.UI;
using Chang.GameBook;
using Chang.Resources;
using Chang.Services;
using Debug = DMZ.DebugSystem.DMZLogger;

namespace Chang
{
    public class GameInstaller : MonoInstaller
    {
        [SerializeField] private MainUiView mainUiScreen;
        [SerializeField] private RepetitionView repetitionScreen;
        [SerializeField] private ProfileView profileScreen;
        [SerializeField] private GamesView gamesScreen;
        [SerializeField] private MascotEditorView mascotEditorScreen;
        [SerializeField] private BookVocabularyView bookVocabularyScreen;
        [SerializeField] private Sentences.BookSentencesView bookSentencesScreen;
        [SerializeField] private GameOverlayView gameOverlayScreen;

        [Space, SerializeField] private PagesContainer pagesContainer;

        [Space, SerializeField] private PlayResultView playResultScreen;

        [SerializeField] private DemonstrationWordView demonstrationScreen;
        [SerializeField] private MatchWordsView matchWordScreen;
        [SerializeField] private SelectWordView selectWordScreen;
        [SerializeField] private SentenceSelectWordView sentenceSelectWordScreen;

        [Space, SerializeField] private AudioSource pagesAudioSource;
        [SerializeField] private AudioSource gamesAudioSource;

        [Space, SerializeField] private MinigameRoot minigameRoot;
        [SerializeField] private QuestionPanelView questionPanelScreen;

        public override void InstallBindings()
        {
            Debug.Log($"{nameof(GameInstaller)} InstallBindings");

            Container.BindInterfacesAndSelfTo<Game>().AsSingle();
            Container.BindInterfacesAndSelfTo<GameFSM>().AsSingle();
            Container.BindInterfacesAndSelfTo<GameBus>().AsSingle();
            Container.Bind<RepetitionConfig>().FromScriptableObjectResource(RepetitionConfig.ResourcePath).AsSingle();
            Container.Bind<GamesHostConfig>().FromScriptableObjectResource(GamesHostConfig.ResourcePath).AsSingle();
            Container.Bind<GamesCatalog>().FromScriptableObjectResource(GamesCatalog.ResourcePath).AsSingle();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Container.Bind<IPurchaseProvider>().To<DevPurchaseProvider>().AsSingle();
#else
            Container.Bind<IPurchaseProvider>().To<UnavailablePurchaseProvider>().AsSingle();
#endif
            Container.BindInterfacesAndSelfTo<PlayerContext>().AsSingle();
            Container.BindInterfacesAndSelfTo<GameAudio>().AsSingle().WithArguments(gamesAudioSource);
            Container.BindInterfacesAndSelfTo<GameTheme>().AsSingle();
            Container.BindInterfacesAndSelfTo<EntitlementService>().AsSingle();
            Container.BindInterfacesAndSelfTo<QuestionService>().AsSingle();
            Container.BindInterfacesAndSelfTo<ChangGameHost>().AsSingle();
            Container.BindInterfacesAndSelfTo<MinigameHostController>().AsSingle();
            Container.BindInterfacesAndSelfTo<RepetitionService>().AsSingle();
            Container.BindInterfacesAndSelfTo<RepetitionLessonBuilder>().AsSingle();
            Container.BindInterfacesAndSelfTo<SentenceQuestionPreparer>().AsSingle();
            Container.BindInterfacesAndSelfTo<QuestionPresetBuilder>().AsSingle();
            Container.BindInterfacesAndSelfTo<SectionSortService>().AsSingle();
            Container.BindInterfacesAndSelfTo<WordPathHelper>().AsSingle();
            Container.BindInterfacesAndSelfTo<ScreenManager>().AsSingle();

            Container.BindInstance(pagesAudioSource).AsSingle();

            #region Views

            Container.BindInstance(mainUiScreen).AsSingle();
            Container.BindInstance(repetitionScreen).AsSingle();
            Container.BindInstance(bookVocabularyScreen).AsSingle();
            Container.BindInstance(bookSentencesScreen).AsSingle();
            Container.BindInstance(gameOverlayScreen).AsSingle();
            Container.BindInstance(pagesContainer).AsSingle();
            Container.BindInstance(playResultScreen).AsSingle();
            Container.BindInstance(profileScreen).AsSingle();
            Container.BindInstance(gamesScreen).AsSingle();
            Container.BindInstance(minigameRoot).AsSingle();
            Container.BindInstance(questionPanelScreen).AsSingle();
            Container.BindInstance(mascotEditorScreen).AsSingle();
            
            Container.BindInstance(demonstrationScreen).AsSingle();
            Container.BindInstance(matchWordScreen).AsSingle();
            Container.BindInstance(selectWordScreen).AsSingle();
            Container.BindInstance(sentenceSelectWordScreen).AsSingle();
            
            #endregion

            #region Controllers

            Container.BindInterfacesAndSelfTo<LobbyController>().AsSingle();
            
            Container.BindInterfacesAndSelfTo<RepetitionController>().AsSingle();
            Container.BindInterfacesAndSelfTo<Vocabulary.VocabularyController>().AsSingle();

            Container.BindInterfacesAndSelfTo<Sentences.SentencesController>().AsSingle();
            
            Container.BindInterfacesAndSelfTo<GameOverlayController>().AsSingle();
            Container.BindInterfacesAndSelfTo<PlayResultController>().AsSingle();
            Container.BindInterfacesAndSelfTo<DemonstrationWordController>().AsSingle();
            Container.BindInterfacesAndSelfTo<MatchWordsController>().AsSingle();
            Container.BindInterfacesAndSelfTo<SelectWordController>().AsSingle();
            Container.BindInterfacesAndSelfTo<SentenceSelectWordController>().AsSingle();
            Container.BindInterfacesAndSelfTo<ProfileController>().AsSingle();
            Container.BindInterfacesAndSelfTo<GamesController>().AsSingle();
            Container.BindInterfacesAndSelfTo<MascotEditorController>().AsSingle();
            Container.BindInterfacesAndSelfTo<PagesSoundController>().AsSingle();

            #endregion
        }
    }
}
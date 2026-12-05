using System.Collections.Generic;
using Chang.Games.Surfaces;
using DMZ.FSM;
using Zenject;
using Debug = DMZ.DebugSystem.DMZLogger;

namespace Chang.FSM
{
    public class GameFSM : FSMResultBase<StateType>
    {
        protected override StateType _defaultStateType => StateType.Lobby; 

        private readonly DiContainer _diContainer;
        private readonly GameBus _gameBus;

        [Inject]
        public GameFSM(DiContainer diContainer, GameBus gameBus)
        {
            _diContainer = diContainer;
            _gameBus = gameBus;
            
            var lobbyState = new LobbyState(_gameBus, OnStateResult);
            var pagesState = new PagesState(_gameBus, OnStateResult);
            var minigameState = new MinigameState(_gameBus, OnStateResult);

            _diContainer.Inject(lobbyState);
            _diContainer.Inject(pagesState);
            _diContainer.Inject(minigameState);

            lobbyState.Init();

            _states = new Dictionary<StateType, IResultState<StateType>>
            {
                { StateType.Lobby, lobbyState },
                { StateType.PlayPages, pagesState },
                { StateType.Minigame, minigameState },
            };

            _currentState.Subscribe(s => OnStateChanged(s.Type));
        }

        public void Initialize()
        {
            Init();
        }

        protected override void Init()
        {
            GameReturnRequest returnRequest = GameReturnRequest.Take();
            if (returnRequest != null)
            {
                _gameBus.LobbyTab = MainTabType.Games;
                _gameBus.MinigameId = returnRequest.GameId;
                _gameBus.ReopenMinigame = returnRequest.IsGame;
            }

            _currentState.Value = _states[_defaultStateType];
            _currentState.Value.Enter();
        }

        /// <summary>
        /// it is just for outside messages
        /// </summary>
        protected override void OnStateChanged(StateType stateType)
        {
            Debug.Log($"New game stateType {stateType}");
        }
    }
}
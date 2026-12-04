using System;
using Chang.Games;
using DMZ.FSM;
using Zenject;

namespace Chang.FSM
{
    public class MinigameState : ResultStateBase<StateType, GameBus>
    {
        public override StateType Type => StateType.Minigame;

        [Inject] private readonly MinigameHostController _hostController;
        [Inject] private readonly LobbyController _lobbyController;

        public MinigameState(GameBus gameBus, Action<StateType> onStateResult) : base(gameBus, onStateResult)
        {
        }

        public override void Enter()
        {
            base.Enter();
            _hostController.Enter(Bus.MinigameId, OnFinished);
        }

        public override void Exit()
        {
            base.Exit();
            _hostController.Stop();
        }

        private void OnFinished(bool toSignIn)
        {
            if (toSignIn)
            {
                _lobbyController.ReturnToTab(MainTabType.Profile, true);
            }

            OnStateResult.Invoke(StateType.Lobby);
        }
    }
}

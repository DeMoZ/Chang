using System;
using System.Linq;
using Chang.Games;
using Cysharp.Threading.Tasks;
using DMZ.FSM;
using Zenject;
using Debug = DMZ.DebugSystem.DMZLogger;

namespace Chang.FSM
{
    public class MinigameState : ResultStateBase<StateType, GameBus>
    {
        public override StateType Type => StateType.Minigame;

        [Inject] private readonly GameLaunchController _launchController;
        [Inject] private readonly GamesCatalogClient _catalogClient;

        private bool _isActive;

        public MinigameState(GameBus gameBus, Action<StateType> onStateResult) : base(gameBus, onStateResult)
        {
        }

        public override void Enter()
        {
            base.Enter();
            _isActive = true;
            EnterAsync().Forget();
        }

        public override void Exit()
        {
            base.Exit();
            _isActive = false;
            _launchController.Cancel();
        }

        private async UniTaskVoid EnterAsync()
        {
            GamesCatalogResult result = await _catalogClient.GetAsync();
            if (!_isActive)
                return;

            GameCatalogEntry entry = result.Games?.FirstOrDefault(game => game.Id == Bus.MinigameId);
            if (entry == null)
            {
                Debug.LogWarning($"[{nameof(MinigameState)}] [{nameof(EnterAsync)}] Game {Bus.MinigameId} is not in the catalog");
                OnClosed(MainTabType.Games, false);
                return;
            }

            _launchController.Launch(entry, OnClosed);
        }

        private void OnClosed(MainTabType tab, bool openGuestSignIn)
        {
            Bus.LobbyTab = tab;
            Bus.OpenGuestSignIn = openGuestSignIn;
            OnStateResult.Invoke(StateType.Lobby);
        }
    }
}

using System;
using System.Collections.Generic;
using Chang.Games.Contracts;
using Chang.Games.Surfaces;
using Chang.Services.Backend;
using Cysharp.Threading.Tasks;
using UnityEngine;
using Zenject;
using Debug = DMZ.DebugSystem.DMZLogger;

namespace Chang.Games
{
    public class GamesCatalogResult
    {
        public List<GameCatalogEntry> Games;
        public BackendError Error;
    }

    public class GamesCatalogClient
    {
        private const string Path = "/v1/games";
        private const float CacheSeconds = 60f;

        private readonly BackendClient _backendClient;

        private List<GameCatalogEntry> _games;
        private float _loadedAt;
        private UniTask<GamesCatalogResult> _pending;
        private bool _isLoading;

        [Inject]
        public GamesCatalogClient(BackendClient backendClient)
        {
            _backendClient = backendClient;
        }

        public UniTask<GamesCatalogResult> GetAsync(bool force = false)
        {
            if (_isLoading)
                return _pending;

            if (!force && _games != null && Time.realtimeSinceStartup - _loadedAt < CacheSeconds)
                return UniTask.FromResult(new GamesCatalogResult { Games = _games });

            _pending = LoadAsync().Preserve();
            return _pending;
        }

        private async UniTask<GamesCatalogResult> LoadAsync()
        {
            _isLoading = true;
            try
            {
                BackendResult<GameCatalog> result = await _backendClient.GetAsync<GameCatalog>(Path, false);
                if (!result.IsSuccess || result.Data?.Games == null)
                {
                    BackendError error = result.Error ?? new BackendError { Code = "invalid-response", Message = "The catalog has no games list" };
                    Debug.LogWarning($"[{nameof(GamesCatalogClient)}] [{nameof(LoadAsync)}] {Path} failed: {error.Code}");
                    return new GamesCatalogResult { Games = _games, Error = error };
                }

                _games = GameCatalog.Filter(result.Data.Games, GamePlatform.Detect(), HostProtocol.Version);
                _loadedAt = Time.realtimeSinceStartup;
                return new GamesCatalogResult { Games = _games };
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[{nameof(GamesCatalogClient)}] [{nameof(LoadAsync)}] {Path} threw {e.GetType().Name}");
                return new GamesCatalogResult { Games = _games, Error = new BackendError { Code = "network-error", Message = e.Message } };
            }
            finally
            {
                _isLoading = false;
            }
        }
    }
}

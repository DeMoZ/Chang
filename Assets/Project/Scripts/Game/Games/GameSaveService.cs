using System;
using Chang.Services;
using Cysharp.Threading.Tasks;
using KruChaang.Games;
using UnityEngine;
using Debug = DMZ.DebugSystem.DMZLogger;

namespace Chang.Games
{
    public class GameSaveService : IGameSave
    {
        private readonly string _gameId;
        private readonly ProfileService _profileService;
        private readonly GamesHostConfig _config;

        private bool _isDirty;
        private float _dirtyTime;

        public bool IsDirty => _isDirty;

        public GameSaveService(string gameId, ProfileService profileService, GamesHostConfig config)
        {
            _gameId = gameId;
            _profileService = profileService;
            _config = config;
        }

        public GameSaveSlot Load()
        {
            return _profileService.ProfileData.Games.TryGetValue(_gameId, out GameSaveSlot slot) && slot != null
                ? Copy(slot)
                : new GameSaveSlot();
        }

        public void Store(GameSaveSlot slot)
        {
            _profileService.ProfileData.Games[_gameId] = slot == null ? new GameSaveSlot() : Copy(slot);

            if (!_isDirty)
            {
                _isDirty = true;
                _dirtyTime = 0f;
            }
        }

        public void Tick(float deltaTime)
        {
            if (!_isDirty)
            {
                return;
            }

            _dirtyTime += deltaTime;

            if (_dirtyTime >= _config.SaveIntervalSeconds)
            {
                Flush();
            }
        }

        public void Flush()
        {
            if (!_isDirty)
            {
                return;
            }

            _isDirty = false;
            SaveAsync().Forget();
        }

        private async UniTaskVoid SaveAsync()
        {
            try
            {
                await _profileService.SaveProfileDataAsync(Application.exitCancellationToken);
                Debug.Log($"[{nameof(GameSaveService)}] [{nameof(SaveAsync)}] saved the slot of {_gameId}");
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception e)
            {
                _isDirty = true;
                Debug.LogError($"[{nameof(GameSaveService)}] [{nameof(SaveAsync)}] failed to save the slot of {_gameId}: {e}");
            }
        }

        private static GameSaveSlot Copy(GameSaveSlot slot)
        {
            return new GameSaveSlot { Version = slot.Version, MergeRank = slot.MergeRank, Json = slot.Json };
        }
    }
}

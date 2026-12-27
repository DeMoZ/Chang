using System;
using UnityEngine;

namespace Chang.Services.Auth
{
    public interface IRefreshTokenStorage
    {
        string Load(string key);
        void Save(string key, string value);
        void Delete(string key);
    }

    public sealed class PlayerPrefsRefreshTokenStorage : IRefreshTokenStorage
    {
        public string Load(string key) => PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null;

        public void Save(string key, string value)
        {
            PlayerPrefs.SetString(key, value ?? string.Empty);
            PlayerPrefs.Save();
        }

        public void Delete(string key)
        {
            PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
        }
    }

    public sealed class BackendSessionStore
    {
        public const string RefreshTokenKeyPrefix = "Chang.Auth.RefreshToken.";

        private readonly string _refreshTokenKey;
        private readonly IRefreshTokenStorage _storage;

        public string Environment { get; }
        public string RefreshTokenKey => _refreshTokenKey;
        public string AccessToken { get; private set; }
        public DateTime ExpiresAtUtc { get; private set; }
        public BackendPlayer Player { get; private set; }

        public string PlayerId => Player?.PlayerId;
        public bool IsSignedIn => Player != null && !string.IsNullOrEmpty(AccessToken);
        public bool HasRefreshToken => !string.IsNullOrEmpty(GetRefreshToken());

        public BackendSessionStore(string environment, IRefreshTokenStorage storage = null)
        {
            Environment = string.IsNullOrEmpty(environment) ? "dev" : environment;
            _refreshTokenKey = RefreshTokenKeyPrefix + Environment;
            _storage = storage ?? new PlayerPrefsRefreshTokenStorage();
        }

        public string GetRefreshToken()
        {
            string value = _storage.Load(_refreshTokenKey);
            return string.IsNullOrEmpty(value) ? null : value;
        }

        public void SetSession(string accessToken, int expiresInSeconds, string refreshToken, BackendPlayer player, DateTime? utcNow = null)
        {
            if (!string.IsNullOrEmpty(refreshToken))
            {
                _storage.Save(_refreshTokenKey, refreshToken);
            }

            AccessToken = accessToken;
            DateTime now = utcNow ?? DateTime.UtcNow;
            ExpiresAtUtc = now.AddSeconds(Math.Max(0, expiresInSeconds));
            if (player != null)
            {
                Player = player;
            }
        }

        public void SetSession(AuthSessionResponse session, DateTime? utcNow = null)
        {
            if (session == null)
            {
                return;
            }

            SetSession(session.AccessToken, session.ExpiresIn, session.RefreshToken, session.Player, utcNow);
        }

        public void UpdatePlayer(BackendPlayer player)
        {
            Player = player;
        }

        public void ClearSession()
        {
            AccessToken = null;
            ExpiresAtUtc = DateTime.MinValue;
            Player = null;
            _storage.Delete(_refreshTokenKey);
        }
    }
}

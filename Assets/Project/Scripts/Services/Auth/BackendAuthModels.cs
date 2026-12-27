using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace Chang.Services.Auth
{
    public static class AuthErrorCodes
    {
        public const string UsernameTaken = "username_taken";
        public const string InvalidCredentials = "invalid_credentials";
        public const string IdentityAlreadyLinked = "identity_already_linked";
        public const string ProviderAlreadyLinked = "provider_already_linked";
        public const string LastIdentity = "last_identity";
        public const string ProviderDisabled = "provider_disabled";
        public const string RateLimited = "rate_limited";
        public const string Unauthorized = "unauthorized";
    }

    public static class LinkOutcomes
    {
        public const string Linked = "linked";
        public const string AlreadyLinked = "already_linked";
        public const string SwitchedAndMerged = "switched_and_merged";
    }

    public sealed class BackendIdentity
    {
        [JsonProperty("id")] public string IdentityId { get; set; }
        [JsonProperty("provider")] public string Provider { get; set; }
        [JsonProperty("displayLabel")] public string DisplayLabel { get; set; }
        [JsonProperty("linkedAt")] public string CreatedAt { get; set; }
    }

    public sealed class BackendPlayer
    {
        [JsonProperty("playerId")] public string PlayerId { get; set; }
        [JsonProperty("env")] public string Env { get; set; }
        [JsonProperty("signInProvider")] public string SignInProvider { get; set; }
        [JsonProperty("isGuest")] public bool IsGuest { get; set; }
        [JsonProperty("identities")] public List<BackendIdentity> Identities { get; set; } = new();
    }

    public sealed class AuthSessionResponse
    {
        [JsonProperty("accessToken")] public string AccessToken { get; set; }
        [JsonProperty("expiresIn")] public int ExpiresIn { get; set; }
        [JsonProperty("refreshToken")] public string RefreshToken { get; set; }
        [JsonProperty("player")] public BackendPlayer Player { get; set; }
    }

    public sealed class GuestAuthRequest
    {
        [JsonProperty("env")] public string Env { get; set; }
    }

    public sealed class RegisterAuthRequest
    {
        [JsonProperty("env")] public string Env { get; set; }
        [JsonProperty("username")] public string Username { get; set; }
        [JsonProperty("password")] public string Password { get; set; }
    }

    public sealed class LoginAuthRequest
    {
        [JsonProperty("env")] public string Env { get; set; }
        [JsonProperty("username")] public string Username { get; set; }
        [JsonProperty("password")] public string Password { get; set; }
    }

    public sealed class ProviderAuthRequest
    {
        [JsonProperty("env")] public string Env { get; set; }
        [JsonProperty("idToken")] public string IdToken { get; set; }
        [JsonProperty("nonce")] public string Nonce { get; set; }
    }

    public sealed class RefreshAuthRequest
    {
        [JsonProperty("refreshToken")] public string RefreshToken { get; set; }
    }

    public sealed class LogoutAuthRequest
    {
        [JsonProperty("refreshToken")] public string RefreshToken { get; set; }
    }

    public sealed class LinkIdentityRequest
    {
        [JsonProperty("provider")] public string Provider { get; set; }
        [JsonProperty("mode")] public string Mode { get; set; }
        [JsonProperty("username")] public string Username { get; set; }
        [JsonProperty("password")] public string Password { get; set; }
        [JsonProperty("idToken")] public string IdToken { get; set; }
        [JsonProperty("nonce")] public string Nonce { get; set; }
    }

    public sealed class LinkIdentityResponse
    {
        [JsonProperty("status")] public string Outcome { get; set; }
        [JsonProperty("accessToken")] public string AccessToken { get; set; }
        [JsonProperty("expiresIn")] public int ExpiresIn { get; set; }
        [JsonProperty("refreshToken")] public string RefreshToken { get; set; }
        [JsonProperty("player")] public BackendPlayer Player { get; set; }
    }

    public sealed class IdentitiesResponse
    {
        [JsonProperty("identities")] public List<BackendIdentity> Identities { get; set; } = new();
    }

    public sealed class ExternalAuthCredential
    {
        public string Provider { get; }
        public string Token { get; }
        public string Nonce { get; }

        public ExternalAuthCredential(string provider, string token, string nonce = null)
        {
            Provider = provider;
            Token = token;
            Nonce = nonce;
        }
    }
}

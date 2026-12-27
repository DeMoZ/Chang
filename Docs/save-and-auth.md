# Profile, Saves and Authentication

## Player data (`Scripts/Profile/`)

- `PlayerProfile`:
  - `ProfileData`: `Name`, `Gender`, `Mascot` (`MascotLook`), `LearnLanguage` (Thai by default), `NativeLanguage`, `UnityCloudSavePlayerId` (holds the canonical KruChaang backend player id for compatibility), `UtcTime`;
  - per language, `ProgressData<VocabularyQuestLog>` and `ProgressData<SentenceQuestLog>`, with a log per word or sentence key (see [learning-logic.md](learning-logic.md#mark)).

Timestamps written to and compared with the backend are normalized to UTC millisecond precision via `UtcTimeUtil.TruncateToMillis` (`Scripts/Services/SaveLoad/UtcTimeUtil.cs`).

## Storage (`Scripts/Services/SaveLoad/`)

Both providers implement `IDataProvider` and serialize to JSON (Newtonsoft).

| Provider | Where |
|---|---|
| `PrefsDataProvider` | `PlayerPrefs` (local device cache) |
| `BackendDataProvider` | KruChaang backend (`AppEnvironment.BackendUrl`) via `BackendClient`: `GET/PUT /v1/me/profile` and `GET/POST /v1/me/progress/{lang}`. Caches the language progress payload per `LoadStoredData` cycle so vocabulary and sentence loads share one `GET`. |

## Sync (`ProfileService`)

`LoadStoredData`:

1. Without an active session or stored refresh token, requests authentication.
2. Invalidates the progress cache and wipes local data belonging to a different player (by player id).
3. Compares backend and local data by millisecond-truncated `UtcTime` and keeps the newer copy. If local data is newer, pushes it to the backend.

`SaveProgressAsync` writes locally and posts **only changed word and sentence logs** (`POST /v1/me/progress/{lang}`) via `BackendDataProvider.SaveChangedProgressAsync`.

Transient `429` (honoring `Retry-After`) and `5xx` responses are retried up to three times by `BackendClient` before reporting an error.

## Authentication (`Scripts/Services/Auth/`, `Scripts/Services/Backend/`)

Chang authenticates directly against `kruchaang-api` (`AppEnvironment.BackendUrl`):

- `dev` → `https://dev-api.kruchaang.win`
- `staging` / `production` → `https://api.kruchaang.win`

Unity Authentication and Unity Cloud Save are not used at runtime (Unity CCD remains for Addressables content delivery).

Key classes:

- `BackendClient`: HTTP transport with `429`/`5xx` retries, anonymous request support (`SendAnonymousAsync<T>`), error parsing, and single-flight `401` refresh retry.
- `BackendSessionStore`: stores the rotating `refreshToken` in `PlayerPrefs` under `Chang.Auth.RefreshToken.{env}` (immediate `PlayerPrefs.Save()`); keeps `accessToken`, `expiresAtUtc`, and `BackendPlayer` strictly in memory.
- `BackendSessionManager` (`IBackendTokenProvider`): single-flight `EnsureValidAccessTokenAsync` with a 60-second expiry buffer and persist-before-resolve refresh rotation.
- `KruChaangAuthClient`: typed wrapper for `/v1/auth/{guest,register,login,google,refresh,logout,logout-all}`, `/v1/me`, `/v1/me/identities`, `/v1/me/identities/link`, `DELETE /v1/me/identities/{id}`, and `DELETE /v1/me`.
- `AuthorizationService`: drives `LogInModel` and `AccountIdentitiesPanel` (`Scripts/UI/AccountIdentitiesPanel.cs`) directly.
- `IBackendAuthProvider` / `ExternalAuthCredential`: provider extension point implemented by `GoogleSignInProvider` (and ready for Apple #127 and Telegram #128).

Input validation rules match the backend:

- Username: 3–32 ASCII `[A-Za-z0-9._@-]`.
- Password: 8–128 characters.

> Note: `DMZ.Legacy.LoginScreen/LogInView.cs` (external submodule) still displays legacy Unity Auth password hint labels (`A-Z, a-z, 1-9, @#$, Min 8, Max 30`) on the Sign Up form; updating that hint text is tracked as a submodule follow-up. Validation itself accepts any 8–128 character password.

### Linked sign-in methods and conflict handling

When a signed-in non-guest player opens Profile → Log out, `AccountIdentitiesPanel` inside `AccountCard/Default`:

- displays linked methods with their `displayLabel` (from `GET /v1/me/identities`);
- offers **Link** for supported unlinked methods (Google, username/password);
- allows **Unlink** (`DELETE /v1/me/identities/{identityId}`) only when more than one non-guest method remains;
- displays `ConflictCard` with **Stay** and **Switch account** on `409 identity_already_linked` without merging accounts.

### Guest upgrade

When a signed-in guest links Google or username/password:

1. `ProfileService.FlushLocalChangesAsync` flushes unsynced progress and profile changes to the backend.
2. `AuthorizationService` calls `POST /v1/me/identities/link`.
3. If the credential is unowned (`outcome: "linked"`), the guest remains signed in on the same player with the method linked.
4. If the credential belongs to an existing player (`outcome: "switched_and_merged"`), the backend merges guest data atomically and deletes the guest record; Chang adopts the returned session, clears local cached data, and triggers `OnAccountSwitched`.

### Account deletion

Profile → Log out → **Delete account** → confirm calls `DELETE /v1/me` in one atomic backend transaction.

- On failure (offline or server error): local data and session remain untouched, and a localized error (`Login.DeleteFailed`) displays on `ConfirmStatusLbl` inside the confirmation card.
- On success: `BackendSessionManager.ClearSession()` and `ProfileService.ClearLocalDataAfterDelete()` wipe local profile, progress, and refresh token, then return to sign-in.

## Google (`GoogleSignInProvider`)

| Platform | How the credential is obtained |
|---|---|
| WebGL | `Plugins/WebGL/ChangGoogleSignIn.jslib` opens Google's OIDC popup (`response_type=id_token`, random `state` and `nonce`) and returns JSON `{idToken, nonce}` to `GoogleWebSignIn`. |
| Android | `Plugins/Android/ChangGoogleSignIn.androidlib` uses Credential Manager and returns `ExternalAuthCredential("google", idToken, null)`. |
| Editor, iOS, other | Not supported; Google buttons are hidden. |

Backend verification uses `GOOGLE_CLIENT_IDS` in the stack `.env` (public Web Client ID matching `Assets/Project/Resources/GoogleSignInConfig.asset`).

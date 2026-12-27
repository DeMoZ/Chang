# Design

## Context

See `proposal.md` for motivation and scope. Current codebase and platform state shaping this design:

- **KruChaang backend (`DeMoZ/KruChaangPlatform`, PRs #11–#12 merged on `main`)**:
  - Implements canonical backend-owned identity (`contracts-v1.2.0` in `contracts/auth.schema.json` and `contracts/player-data.schema.json`):
    - Public auth: `POST /v1/auth/guest`, `POST /v1/auth/register`, `POST /v1/auth/login`, `POST /v1/auth/google`, `POST /v1/auth/apple`, `POST /v1/auth/telegram`, `POST /v1/auth/refresh`.
    - Authenticated session & identity: `POST /v1/auth/logout`, `POST /v1/auth/logout-all`, `GET /v1/me`, `GET /v1/me/identities`, `POST /v1/me/identities/link`, `DELETE /v1/me/identities/{identityId}`, `DELETE /v1/me`.
    - Player data: `GET/PUT /v1/me/profile`, `GET/POST /v1/me/progress/{lang}` (with millisecond-truncated RFC 3339 UTC timestamps and `writer-merge` / `guest-merge`).
  - Access JWTs are HS256 (1-hour TTL); refresh tokens are opaque `kcr_...` strings with 90-day sliding TTL and reuse-detection rotation (replaying a rotated token revokes the entire session).
  - Operations follow-up: `Deploy dev` currently fails until `JWT_SIGNING_SECRET`, `JWT_ISSUER`, `UNITY_AUTH_ENABLED=true`, and `GOOGLE_CLIENT_IDS` are added to `/opt/kruchaang-dev/.env` (and `/opt/kruchaang/.env` before production promotion).
- **Chang (`DeMoZ/Chang`, `main`)**:
  - `ProjectInstaller` binds `AuthorizationService`, `ProfileService`, and `LogInController` / `LogInView` / `LogInModel` (from the `Assets/DMZ.Legacy.LoginScreen` submodule).
  - `ProfileService` synchronizes `PrefsDataProvider` with `UnityCloudDataProvider` (`CloudSaveService.Instance`). Because Unity Cloud Save requires Unity Authentication, retiring Unity Auth also requires replacing `UnityCloudDataProvider` with `BackendDataProvider`.
  - Owner decision: no live production players exist, so Unity Cloud Save data does not need migration and legacy Unity session exchange (`POST /v1/auth/unity`) is not needed.
  - Parallel branch `DeMoZ/web-minigames-explore` (#132) already introduced `AppEnvironment.BackendUrl` (`dev` → `https://dev-api.kruchaang.win`, `staging`/`production` → `https://api.kruchaang.win`) and `Assets/Project/Scripts/Services/Backend/BackendClient.cs`. Aligning our namespaces, URLs, and method signatures with `#132` minimizes merge conflicts.
  - `Assets/Project/Scripts/Editor/DesignSystem/DesignViewsBuilder.Login.cs` generates `Assets/Project/UI/Views/LoginView.prefab` from Penpot components.

## Goals / Non-Goals

**Goals:**
- Move Chang authentication and player data completely to `kruchaang-api`, removing runtime dependency on `Unity.Services.Authentication` and `Unity.Services.CloudSave`.
- Support guest, username/password, and Google (WebGL + Android, with WebGL OIDC nonce verification) through a clean provider interface ready for Apple (#127) and Telegram (#128).
- Provide single-flight refresh token rotation so concurrent `401` responses never trigger server-side reuse revocation.
- Extend the generated Account card to display linked identities, link/unlink methods (enforcing the last-method guard), and explicitly ask **Stay** vs **Switch account** on `409 identity_already_linked`.
- Keep `AppEnvironment.BackendUrl` and `BackendClient` compatible with `#132` (`web-minigames`).

**Non-Goals:**
- Legacy Unity session exchange (`POST /v1/auth/unity`) or Unity Cloud Save data migration.
- Modifying `Assets/DMZ.Legacy.LoginScreen` with KruChaang-specific HTTP DTOs (keep `DMZ.Legacy.LoginScreen` UI components reusable and put KruChaang auth orchestration in Chang's `Assets/Project/Scripts/Services/Auth/`).
- Implementing Apple (#127) or Telegram (#128) credential plugins.
- Changing Unity CCD / Addressables content delivery.

## Decisions

### D1. Keep KruChaang Auth Controller in Chang Instead of Coupling `DMZ.Legacy.LoginScreen`

- **Decision**: Keep `LogInView` and `LogInModel` from `Assets/DMZ.Legacy.LoginScreen` as the view/event layer for the login screen, username/password form, guest card, account card, and delete confirmation card, while replacing `LogInController` in `ProjectInstaller.BindLogin()` with Chang's `AuthorizationService` (or a dedicated `BackendAuthController` owned by `AuthorizationService`) plus a small Chang-owned `AccountIdentitiesPanel` MonoBehaviour attached to `AccountCard/Default` by `DesignViewsBuilder.Login.cs`.
- **Rationale**: `LogInController` is tightly coupled to `UnityServices.InitializeAsync` and `AuthenticationService.Instance` inside a separate submodule repo (`DeMoZ/DMZ.Legacy.LoginScreen`). Putting `KruChaangAuthClient`, `BackendSessionStore`, and identity-linking flows in `Assets/Project/Scripts/Services/Auth/` avoids cross-repo submodule churn, keeps `LoginView.prefab` layout/buttons working, and makes EditMode unit testing straightforward with fake HTTP/provider delegates.
- **Alternative considered**: Refactoring `DMZ.Legacy.LoginScreen` to accept an `IAuthBackend` interface. Rejected because `DMZ.Legacy.LoginScreen` has no concept of linked identity lists, unlink guards, or non-guest conflict cards; pushing all of that into a legacy submodule adds two-repo overhead without benefit.

### D2. `AppEnvironment.BackendUrl` and `BackendClient` Alignment with `#132`

- **Decision**:
  - Add `AppEnvironment.BackendUrl` (`dev` → `https://dev-api.kruchaang.win`, `staging` and `production` → `https://api.kruchaang.win`) and `AppEnvironment.GetBackendUrl(string environmentName)` in `Assets/Project/Scripts/Game/Resources/AppEnvironment.cs` — matching `#132` (`web-minigames` task 3.1).
  - Place `BackendClient` in `Assets/Project/Scripts/Services/Backend/BackendClient.cs` (namespace `Chang.Services.Backend`), bound `AsSingle()` in `ProjectInstaller`.
  - Expose `GetAsync<T>`, `PutAsync<T>`, `PostAsync<T>`, `DeleteAsync<T>`, `GetMeAsync()`, plus an unauthenticated `SendAnonymousAsync<T>` helper for `/v1/auth/{guest,register,login,google,refresh}` so public auth calls reuse the same JSON serialization, `429`/`5xx` retry logic, and error parsing without sending stale bearer headers.
  - Inject an `IBackendTokenProvider` (implemented by `BackendSessionManager`) into `BackendClient` instead of reading `AuthenticationService.Instance.AccessToken`.
- **Rationale**: Identical file path and public methods ensure `#132` (`web-minigames`) can adopt `BackendClient` directly on rebase and `GameLaunchController` can request a fresh `accessToken` from `BackendSessionManager` for `launch` / `auth.token`.

### D3. Session Storage, Single-Flight Refresh, and Token Hygiene (`BackendSessionStore` / `BackendSessionManager`)

- **Decision**:
  - Store `refreshToken` in `PlayerPrefs` under a per-environment key (`Chang.Auth.RefreshToken.{AppEnvironment.Current}`) so Editor switching between `dev`, `staging`, and `production` never mixes or overwrites sessions.
  - Keep `accessToken`, `expiresAtUtc`, and the cached `BackendPlayer` (`playerId`, `env`, `signInProvider`, `isGuest`, `identities`) strictly in memory.
  - Provide a single-flight `EnsureValidAccessTokenAsync(bool forceRefresh, CancellationToken ct)` guarded by an in-flight `UniTask<bool>` reference:
    - If `accessToken` is present and `expiresAtUtc - DateTime.UtcNow > 60s` and `!forceRefresh`, return immediately.
    - Otherwise, if a refresh task is already running, await that same task instead of firing a second `POST /v1/auth/refresh`.
    - When `POST /v1/auth/refresh` succeeds, persist the newly rotated `refreshToken` to `PlayerPrefs` **before** completing the task so a subsequent crash/reload does not replay the old hash.
    - When `BackendClient` receives `401` on an authenticated route, it calls `EnsureValidAccessTokenAsync(forceRefresh: true)` once and retries the request once; if refresh fails with `401`, it clears the stored session and invokes `AuthorizationService.RequestAuthentication()`.
  - Never log `accessToken`, `refreshToken`, `idToken`, `password`, or `Authorization` headers.
- **Rationale**: `kruchaang-api` revokes the entire session if a rotated refresh token is replayed. Single-flight locking + persist-before-resolve prevents self-revocation during parallel loads (`LoadStoredData` loads profile and progress concurrently).

### D4. External Provider Abstraction and WebGL Nonce Passing

- **Decision**:
  - Introduce `IBackendAuthProvider` in `Assets/Project/Scripts/Services/Auth/` with `string Id`, `bool IsSupported`, and `Task<ExternalAuthCredential> RequestCredentialAsync()`, where `ExternalAuthCredential` carries `Provider`, `Token`, and optional `Nonce`.
  - Update `ChangGoogleSignIn.jslib` and `GoogleWebSignIn.cs` to pass the generated random `nonce` back alongside `idToken` (e.g. JSON `{ "idToken": "...", "nonce": "..." }` in the callback payload) so `POST /v1/auth/google` and `POST /v1/me/identities/link` include `"nonce"` for OIDC replay protection.
  - On Android (`GoogleAndroidSignIn.cs`), return `ExternalAuthCredential("google", idToken, null)` (nonce remains optional in `auth.schema.json` until Android bridge optionally supplies one).
  - Keep `IExternalSignInProvider` unused by Chang; Apple (#127) and Telegram (#128) will implement `IBackendAuthProvider` directly.
- **Rationale**: `kruchaang-api` already validates `nonce` when supplied on `/v1/auth/google`. Passing the existing jslib `nonce` takes only a few lines and closes OIDC token replay on WebGL.

### D5. Replacing `UnityCloudDataProvider` with `BackendDataProvider`

- **Decision**:
  - Implement `BackendDataProvider : IDataProvider` in `Assets/Project/Scripts/Services/SaveLoad/BackendDataProvider.cs` using `BackendClient`:
    - `LoadProfileDataAsync`: `GET /v1/me/profile` → `{}` maps to `null` (new profile), otherwise deserializes `ProfileData`.
    - `SaveProfileDataAsync`: `PUT /v1/me/profile` with millisecond-truncated `UtcTime`.
    - `LoadVocabularyProgressDataAsync` / `LoadSentencesProgressDataAsync`: `GET /v1/me/progress/{lang}` → maps `words[]` and `sentences[]` wire logs (`key`, `mark`, `successSequence`, `utcTime` RFC 3339 ms, `answers[{utcTime, isCorrect}]`) to `ProgressData<VocabularyQuestLog>` / `ProgressData<SentenceQuestLog>`. Cache both from a single `GET /v1/me/progress/{lang}` call during `LoadStoredData` to avoid duplicate HTTP requests.
    - `SaveProgressDataAsync`: `POST /v1/me/progress/{lang}` sending changed logs (or all dirty logs) with millisecond-truncated UTC timestamps, updating local logs with the backend's merged response.
  - Add a small UTC millisecond truncation helper (`UtcTimeUtil.TruncateToMillis(DateTime)`) used whenever `ProfileData` or `QuestLog` timestamps are written or compared, matching `KruChaangPlatform/docs/API.md` (so .NET 100 ns ticks never cause spurious "local is newer" loops).
  - Replace `UnityCloudDataProvider` in `ProfileService` with `BackendDataProvider` and remove `ProfileService.GuestUpgrade.cs`'s `PendingGuestData` / `MergePendingGuestDataAsync` flow, replacing it with a simple `FlushLocalChangesAsync(CancellationToken ct)` hook invoked right before a guest calls `POST /v1/me/identities/link`.
  - Keep `ProfileData.UnityCloudSavePlayerId` JSON property name compatible (or populate it with the backend `playerId`) so `PrefsDataProvider` player-ownership checks continue working cleanly without renaming serialized fields mid-flight.
- **Rationale**: Owner confirmed no live players exist, so we avoid carrying two cloud backends or dual auth sessions. Single `GET /v1/me/progress/{lang}` + server-side `POST /v1/me/progress/{lang}` merge aligns directly with `KruChaangPlatform` and `#132`.

### D6. Account Card Linked-Methods UI & Conflict Prompt

- **Decision**:
  - Extend `DesignViewsBuilder.Login.cs` to add two minimal sections built from existing Design System components (no new Penpot primitives needed):
    1. Inside `AccountCard/Default` (above Log out / Delete account, with `ContentSizeFitter` vertical `PreferredSize` so it grows cleanly on 375 px phone and desktop): a compact `IdentitiesSection` (`AccountIdentitiesPanel`) with:
       - A status label (`AccountStatusLbl`, error color, initially hidden) for non-guest link/unlink errors;
       - One row per supported method (`Google`, `Username / Password`, extensible for future providers): shows linked state + `displayLabel` (e.g. masked email or username) + **Unlink** button when linked (disabled when total non-guest linked identities ≤ 1), or **Link** button when not linked.
       - For **Link username / password**, opens the existing `LogInState` card in link-register mode (validating `3–32` ASCII `[A-Za-z0-9._@-]` username and `8–128` char password, matching backend rules in `API.md`!).
    2. Inside `AccountState`: a `ConflictCard` (same `AccountCard/Confirm` template as Delete confirmation) with title, localized body ("This account is already linked to another player. Switch to it or stay on your current account?"), **Stay**, and **Switch account** buttons.
  - Wire `AccountIdentitiesPanel` on `LoginView.prefab` and inject/bind it alongside `LogInView` in `ProjectInstaller.BindLogin()`.
  - New localization keys (to be added to the `Lobby` Google Sheet; English fallbacks in code until synced):
    - `Login.LinkedMethods` ("Sign-in methods")
    - `Login.MethodGoogle` ("Google")
    - `Login.MethodPassword` ("Name and password")
    - `Login.Link` ("Link")
    - `Login.Unlink` ("Unlink")
    - `Login.LastMethodHint` ("Keep at least one sign-in method.")
    - `Login.ConflictTitle` ("Account already in use")
    - `Login.ConflictBody` ("This sign-in method already belongs to another player. Your two accounts won’t be merged.")
    - `Login.Stay` ("Stay")
    - `Login.SwitchAccount` ("Switch account")
    - `Login.ProviderDisabled` ("This sign-in method is currently unavailable.")
    - `Login.RateLimited` ("Too many attempts. Please wait and try again.")
- **Rationale**: Reuses the exact `AccountCard/Confirm` and `Button/Secondary` design system components already proven in `DesignViewsBuilder.Login.cs` (mobile-first, auto-sizing height), keeping the diff small and consistent with `#135`.

### D7. Input Validation Rules Aligned with `kruchaang-api`

- **Decision**: Align client-side username/password validation for backend auth with `KruChaangPlatform/docs/API.md`:
  - Username: 3–32 ASCII `[A-Za-z0-9._@-]`.
  - Password: 8–128 characters (no mandatory uppercase/digit/symbol check that Unity Auth required).
- **Rationale**: Prevents rejecting valid backend passwords (e.g. passphrases) on the client while giving instant feedback before network calls.

### D8. Docs Pages Updated

- `Docs/save-and-auth.md`: Rewrite auth, session storage, linked methods, guest upgrade, account deletion, and backend data sync sections for `kruchaang-api` (replacing Unity Auth / Cloud Save sections).
- `Docs/architecture.md`: Update `ProjectInstaller` bindings (`BackendClient`, `BackendSessionManager`, `KruChaangAuthClient`, `BackendDataProvider`) and `AuthorizationService` / `ProfileService` roles.
- `Docs/build-and-deploy.md`: Document `AppEnvironment.BackendUrl` per environment and note backend `.env` prerequisites (`GOOGLE_CLIENT_IDS`, `JWT_SIGNING_SECRET`, `JWT_ISSUER`).
- `Assets/WebGLTemplates/ChangPWA/privacy/index.html`: Update data inventory, processors (KruChaang backend server + R2 backups instead of Unity Auth/Cloud Save), guest deletion wording, and effective date.

## Risks / Trade-offs

- **Merge overlap with `DeMoZ/web-minigames-explore` (#132)** → Mitigated by placing `BackendUrl` in `AppEnvironment.cs` and `BackendClient` in `Assets/Project/Scripts/Services/Backend/BackendClient.cs` with the same public API so `#132` can rebase cleanly and drop its Unity-token wiring.
- **Refresh token reuse revocation on concurrent requests or unstable mobile networks** → Mitigated by single-flight refresh locking and persisting the new `refreshToken` to `PlayerPrefs` immediately on `200` before resolving callers; if a network drop still triggers server revocation, the client cleanly falls back to the sign-in screen.
- **Staging/production backend not yet configured with `#151` env vars** → Mitigated by putting owner `.env` setup and dev/prod health + auth smoke checks as Section 1 of `tasks.md` before client integration tests.
- **WebGL `PlayerPrefs` persistence (`IndexedDB`) delay on tab close** → Mitigated by calling `PlayerPrefs.Save()` immediately after storing or clearing a refresh token.
- **Stale Unity packages still in `Packages/manifest.json`** → Removing `com.unity.services.authentication` / `com.unity.services.cloudsave` from `manifest.json` could break `DMZ.Legacy.LoginScreen` compilation (since the submodule still references them in `LogInController.cs`). Keep packages installed in this change unless `DMZ.Legacy.LoginScreen` is decoupled/removed in a dedicated cleanup task; Chang simply stops calling them at runtime.

## Migration Plan

1. **Backend dev & prod `.env` setup (owner)**: Add `JWT_SIGNING_SECRET`, `JWT_ISSUER`, `UNITY_AUTH_ENABLED=true`, and `GOOGLE_CLIENT_IDS` to `/opt/kruchaang-dev/.env`, re-run `Deploy dev`, verify `GET /health` (`200`) and `POST /v1/auth/guest` (`200`). Repeat for `/opt/kruchaang/.env` and `Promote to production` before Chang staging/production deploys.
2. **Chang client implementation**: Implement `AppEnvironment.BackendUrl`, `BackendClient`, `BackendSessionStore`/`Manager`, `KruChaangAuthClient`, `BackendDataProvider`, `AuthorizationService`, `GoogleSignInProvider` nonce update, `AccountIdentitiesPanel` + `DesignViewsBuilder.Login.cs`, and EditMode tests.
3. **Verification**: Run EditMode tests, check in Editor (dev env), build and test local WebGL build against dev, then deploy to staging (owner) and test guest/password/Google sign-in, linking, unlinking, conflict prompt, and account deletion end-to-end.
4. **Rollback**: Previous Cloudflare Pages deployment still uses Unity Auth/Cloud Save; `UNITY_AUTH_ENABLED=true` remains on the backend until Chang production is verified.

# Proposal

## Why

GitHub issue #151 requires every sign-in method (guest, username/password, Google, and upcoming Apple #127 and Telegram #128) to resolve to one canonical player on the KruChaang backend (`DeMoZ/KruChaangPlatform`). The backend identity and linking API (`151-backend-identity-linking`, PRs #11–#12) is already merged into `KruChaangPlatform`, while Chang still authenticates through Unity Authentication (`DMZ.Legacy.LoginScreen`) and saves player data to Unity Cloud Save (`UnityCloudDataProvider`). Because Unity Cloud Save requires a Unity Authentication session and Chang has no live production players yet, moving Chang directly to `kruchaang-api` for both authentication and player data unlocks unified multi-provider accounts, unblocks Apple (#127) and Telegram (#128), and removes Unity Auth / Cloud Save lock-in cleanly.

## What Changes

- **Backend deployment follow-up (`DeMoZ/KruChaangPlatform`)**: Configure the required #151 auth environment variables (`JWT_SIGNING_SECRET`, `JWT_ISSUER`, `UNITY_AUTH_ENABLED`, `GOOGLE_CLIENT_IDS`) on the dev and production VM stacks so `Deploy dev` succeeds and production promotion is ready before Chang switches over.
- **BREAKING — Replace Unity Authentication with `kruchaang-api` auth in Chang**:
  - Add `AppEnvironment.BackendUrl` (`dev` → `https://dev-api.kruchaang.win`, `staging`/`production` → `https://api.kruchaang.win`), aligned with `#132` (`web-minigames`).
  - Add `BackendClient` (HTTP transport with `429`/`5xx` retries and transparent single-flight `401` token refresh), `BackendSessionStore` (per-environment `refreshToken` persistence in `PlayerPrefs`, in-memory `accessToken`), and `KruChaangAuthClient` covering `/v1/auth/*`, `/v1/me`, `/v1/me/identities*`, and `DELETE /v1/me`.
  - Refactor `AuthorizationService` and `GoogleSignInProvider` (including returning the OIDC `nonce` from WebGL `ChangGoogleSignIn.jslib`) to authenticate, link, refresh, log out, and delete accounts via `kruchaang-api` without `UnityServices` / `AuthenticationService`.
  - Skip legacy Unity session exchange (`POST /v1/auth/unity`): there are no live production players, so testers sign in cleanly on the new backend auth flow.
- **BREAKING — Replace Unity Cloud Save with `BackendDataProvider` in Chang**:
  - Replace `UnityCloudDataProvider` in `ProfileService` with `BackendDataProvider` reading/writing `/v1/me/profile` and `/v1/me/progress/{lang}` (with millisecond-truncated UTC timestamps) alongside local `PrefsDataProvider` cache.
  - Retire client-side `PendingGuestData` / `PlayerDataMerge` reboot workarounds: guest upgrade flushes local unsynced changes and calls `POST /v1/me/identities/link`, handling both `linked` (in-place) and `switched_and_merged` (server-side atomic merge + reboot).
  - Replace Cloud Save key erasure + Unity `DeleteAccountAsync` with a single `DELETE /v1/me` call plus local storage cleanup.
- **Account view linked-methods UI**:
  - Extend the generated Account card (`DesignViewsBuilder.Login.cs` + `AccountIdentitiesPanel`) to list linked sign-in methods (`displayLabel`), link additional supported methods (Google, username/password; extensible for Apple/Telegram), unlink a method when at least one non-guest method remains, and prompt **Stay** vs **Switch account** when a non-guest tries to link a credential owned by another player (`409 identity_already_linked`).
  - Provide Google Sheets rows for new localization keys (never editing `Localization/*.csv` directly).
- **Documentation & privacy policy**:
  - Update `Assets/WebGLTemplates/ChangPWA/privacy/index.html` (backend storage, linked providers, deletion semantics, effective date) and `Docs/save-and-auth.md`, `Docs/architecture.md`, `Docs/build-and-deploy.md`.

### Out of Scope

- Migrating existing Unity Cloud Save data or exchanging legacy Unity Auth sessions (`POST /v1/auth/unity`) — no live production players exist.
- Apple Sign-In (#127) and Telegram Mini App Sign-In (#128) provider implementations (this change prepares the provider/UI extension points only).
- `DeMoZ/ChangGamesSdk`, `DeMoZ/MythArmy`, Games tab, and game launch bridge (#132 — handled in `web-minigames`; `AppEnvironment.BackendUrl` and `BackendClient` stay compatible with `#132`).
- Removing Unity CCD / Addressables content delivery (content remains on Unity CCD).

## Capabilities

### New Capabilities
- `backend-auth-client`: Backend-owned player authentication, token refresh lifecycle, multi-provider linking/unlinking, guest switch-and-merge, and non-guest conflict handling in Chang against `kruchaang-api`.
- `backend-player-data`: Player profile and progress synchronization against `kruchaang-api` (`/v1/me/profile`, `/v1/me/progress/{lang}`) with local `PlayerPrefs` offline caching, replacing Unity Cloud Save.

### Modified Capabilities
- `account-view`: Account card lists linked sign-in methods, supports linking and unlinking (with last-method guard), and presents a Stay vs Switch choice on non-guest identity conflict (`409 identity_already_linked`).
- `google-sign-in`: Google sign-in and guest linking authenticate and link directly against `kruchaang-api` (including WebGL OIDC nonce verification) and use server-side guest switch-and-merge.
- `player-account-deletion`: In-game **Delete account** calls `DELETE /v1/me` on `kruchaang-api` in one atomic transaction instead of overwriting Unity Cloud Save keys and deleting a Unity Authentication account.
- `privacy-policy`: Privacy policy page accurately describes KruChaang backend storage, linked sign-in methods, and single-step account deletion without orphaned Unity guest accounts.

## Impact

- **Chang code**: `AppEnvironment.cs`, `ProjectInstaller.cs`, `AuthorizationService.cs`, `ProfileService.cs`, `ProfileService.GuestUpgrade.cs`, `GoogleSignInProvider.cs`, `GoogleWebSignIn.cs`, `ChangGoogleSignIn.jslib`, `DesignViewsBuilder.Login.cs`, new `Services/Backend/` & `Services/Auth/` & `UI/AccountIdentitiesPanel.cs`, `UnityCloudDataProvider.cs` removed/retired, EditMode tests under `Assets/Project/Scripts/Editor/Tests/`.
- **WebGL template & Docs**: `Assets/WebGLTemplates/ChangPWA/privacy/index.html`, `Docs/save-and-auth.md`, `Docs/architecture.md`, `Docs/build-and-deploy.md`.
- **Operations (`DeMoZ/KruChaangPlatform`)**: Owner `.env` updates on dev (`/opt/kruchaang-dev/.env`) and production (`/opt/kruchaang/.env`) stacks and workflow re-runs (`Deploy dev`, `Promote to production`).
- **Localization**: New keys added to the `Lobby` Google Sheet (English fallbacks in code until synced).

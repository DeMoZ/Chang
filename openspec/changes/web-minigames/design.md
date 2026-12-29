# Design

This change spans four repositories. Each part says where it lives:

- **Part A — Chang (this repo):** Games tab, game launch and bridge, backend data provider, content export, account deletion, learning vector tests. Specs: `games-tab`, `game-launch`, `player-data-sync`, `games-content-export`, `player-account-deletion`.
- **Part B — `DeMoZ/KruChaangPlatform` (new):** Rust backend, contracts (catalog, protocol, content base schemas), learning-rules vectors, operations. Specs: `games-protocol`, `backend-identity`, `player-data-api`, `entitlements`, `learning-rules`, `platform-operations`. At bootstrap (tasks.md §2) the repo gets its own OpenSpec seeded with these specs and Part B; its change is where Part B is ticked. Before this change is archived, those six spec folders are deleted from it, so Chang's `openspec/specs/` keeps only the Chang capabilities.
- **Part C — `DeMoZ/ChangGamesSdk`:** the C# client for Unity-made games. Planned in its own OpenSpec change, seeded from Part C.
- **Part D — `DeMoZ/MythArmy`:** the Unity game becomes a standalone WebGL site. Planned in its own OpenSpec change (after `myth-army-mvp`), seeded from Part D.

Each repo's change runs in its own session started in that repo (the OpsX hooks check commits in the session's repo).

## Context

See proposal.md for the why. What exists and shapes the approach:

- **Chang** (Unity 6000.3, Built-in RP, IL2CPP, WebGL without threads) runs on `kruchaang.win` (Cloudflare Pages, also opened in Telegram) and Android; iOS later. Three environments `dev`, `staging`, `production`, picked by `AppEnvironment` (`Docs/build-and-deploy.md`). The WebGL template `ChangPWA` has a start screen whose build loads after **Play** (skipped on reload in the same tab via `sessionStorage` `chang-started`).
- **Identity:** Unity Authentication (guest, username/password, Google). Google gives an ID token for the Web client "KruChaang Web" on WebGL (popup `ChangGoogleSignIn.jslib`) and Android (Credential Manager). Player accounts are shared by all Unity environments; data is per environment (`Docs/save-and-auth.md`).
- **Saves:** `ProfileService` loads/saves through two `IDataProvider`s: `PrefsDataProvider` and `UnityCloudDataProvider` (keys `ProfileData`, `{Language}_VocabularyProgressData`, `{Language}_SentencesProgressData`), newer `UtcTime` wins per whole blob; `PlayerDataMerge` merges a guest into an account per key. Logs (`VocabularyQuestLog`, `SentenceQuestLog`) hold `FileName` (the key), `Mark`, `SuccessSequence`, `UtcTime`, `Log` (queue of `LogUnit`, limit `LOG_LIMIT` 10).
- **Content:** Google Sheets → ScriptableObject configs (`Resources_Bundled/BookConfigs/Thai/*.asset`) → Addressables → Unity CCD, promoted dev → production with the hand-assigned `live` badge (`Docs/content-pipeline.md`, `Docs/build-and-deploy.md`, #154; `staging` stays in code/CCD but is out of the release flow). Pictures and sounds are Addressables with their path as address.
- **Previous plan:** branch `army-quiz-minigame` (not merged) has the games host (PR #133 merged into it) and the UI (PR #139, closed unmerged). `DeMoZ/ChangGamesSdk` (v0 contract, archived change `games-sdk-v0`) and `DeMoZ/MythArmy` (Unity project, change `myth-army-mvp`, 42 of 45 tasks done: ECS battle, art, Penpot screens, balance, localization) exist and are public.
- **Ops reference:** 101online (`~/Git/101online/docs/OPERATIONS.md`): Docker Compose on an Oracle Always Free ARM VM, Caddy, GitHub Actions CI, automatic deploy to dev, **Promote to production** reusing the dev image by digest, dev behind Cloudflare Access, daily backups to R2, no secrets in docs.
- **Chang is a public repo** and already has its own small native plugin (`Plugins/Android/ChangGoogleSignIn.androidlib`, a Java bridge with Gradle dependencies, chosen over an archived third-party plugin). The owner does not want paid plugins.

## Goals / Non-Goals

**Goals:**
- A game is added, updated or removed without touching Chang: a catalog entry and the game's own deploy.
- One player identity and one copy of the player's data for Chang and every game, on every platform and standalone.
- Games in any engine (Unity WebGL, TS, Godot) speak one small protocol.
- The first spike proves the risky parts (two engines in one tab, iframe in Telegram, WebView on Android, Access in an iframe, token handoff) before the rest is built.
- The platform is deployable from CI and documented so the development computer can change.

**Non-Goals:**
- Payments and store receipts (follow-up changes, see D9); iOS app.
- The TypeScript learning package and TS games.
- Chang reading its own content from the CDN instead of Addressables.
- Server-side anti-cheat of game progress (a game save is trusted from the signed-in player).

## Architecture

```
                        Cloudflare (account demozbox, zone kruchaang.win)
 +---------------------------------------------------------------------------------+
 |  kruchaang.win / staging. / dev.     mytharmy. / dev-mytharmy.   content.          |
 |  (Pages: Chang WebGL)                (Pages: game build)         (R2: base+media)  |
 +------+-----------------------------------+--------------------------+-------------+
        |  iframe / WebView / navigate       |                          |
        |  launch{token} <-- postMessage --> |  GET manifest, base,     |
        |                                    |  sounds  ----------------+
        v                                    v
 +------------------- Rust backend: api.kruchaang.win / dev-api.kruchaang.win ------+
 |  /v1/games (catalog)  /v1/me  /v1/me/profile  /v1/me/progress/{lang}             |
 |  /v1/me/games/{id}/save  /v1/me/entitlements[/dev-grant]  DELETE /v1/me          |
 |  verifies Unity JWT (JWKS) -> (env, playerId);  PostgreSQL;  Caddy;  Docker      |
 +-----------------------------------------------------------------------------------+
        ^ Unity access token (JWT) from Chang or from the game's own sign-in
 +----- Unity Authentication (project Chang): guest, Google, username/password -----+
```

Chang `staging` and `production` use `api.kruchaang.win` (data apart by the token's environment); Chang `dev` uses `dev-api.kruchaang.win`. Games have `dev` and production sites; the production catalog points at production game sites, so Chang staging opens production games against staging data.

---

## Decisions

### D1. Games are separate web builds; Myth Army stays Unity

Each game is a static web build on its own Pages project and subdomain (`<game>.kruchaang.win`, `dev-<game>.kruchaang.win`; flat names because Universal SSL covers one level). Engine is per game: Myth Army keeps its Unity project and ships a Unity WebGL build; later games may be TypeScript (Phaser/PixiJS) or Godot. Chang holds no game code or files.

- Alternative: UPM packages compiled into Chang (previous plan) — every game release needs a Chang release; rejected by the owner.
- Alternative: rewrite Myth Army in TS — loses finished Unity work (ECS battle, art, screens); the owner chose to keep Unity. Cost: a second Unity WASM heap in the tab (see R1).

### D2. Identity: Unity Authentication stays; the backend verifies Unity tokens itself

The backend accepts `Authorization: Bearer <Unity access token>` and verifies it locally: RS256 signature against `https://player-auth.services.api.unity.com/.well-known/jwks.json` (cached, refetched on an unknown `kid`), `iss` = `https://player-auth.services.api.unity.com`, `aud` contains `upid:<Unity project id>`, `exp`/`nbf`, environment from the token's `envName` claim. The player key is `(env, sub)`. Sources: [client auth](https://docs.unity.com/en-us/services-web-apis/client-auth), [JWT claims and own backend](https://support.unity.com/hc/en-us/articles/44608153508884-What-do-Unity-Authentication-JWT-claims-idd-sign-in-provider-mean-and-can-I-use-the-accessToken-with-my-backend).

- **Standalone game sign-in** (no host): Google Identity Services popup with the same Web client "KruChaang Web" (each game origin added to its JavaScript origins and redirect URIs), then the Unity Authentication REST call `POST https://player-auth.services.api.unity.com/v1/authentication/external-token/google.com` with headers `ProjectId` and `UnityEnvironment` → the same Unity player id as in Chang ([player auth API](https://docs.unity.com/en-us/oas-player-auth-client/1.0.0)). A Unity WebGL game can instead use the Unity Authentication SDK with the same project (Part D). Guest: anonymous sign-in, a separate player per game origin; the game offers "Continue with Google" to link like Chang.
- **Hosted game:** the host passes its current access token (D5); a guest in Chang stays the same guest in the game.
- Unity rate-limits player auth to 600 requests/hour per IP, so sign-in always runs on the client, never through the backend.
- Alternatives: the backend as identity provider (own accounts, Unity as a linked login) — more work and a migration of Chang's login now, kept as the exit path (Unity's Custom ID sign-in allows it later); Unity's restricted child session tokens for the handoff (`singleUse`, `audiences`, `ttlSeconds`) — in the API spec but unverified in practice, noted as a hardening follow-up.

### D3. All player data moves to the backend; Cloud Save is retired

The backend's PostgreSQL holds profile, progress logs, game saves and entitlements. Chang's `UnityCloudDataProvider` is replaced by `BackendDataProvider`; PlayerPrefs stays the offline copy.

- Why not keep Cloud Save as the source of truth: Chang writes whole per-language blobs (last writer wins), so a game writing the same progress would be overwritten or overwrite Chang; the Cloud Save Admin API allows 1000 requests per 30 minutes per project, too few for a server path ([Cloud Save Admin API](https://docs.unity.com/en-us/oas-cloud-save-admin/latest)); entitlements would need the Protected class plus access policies to keep clients from writing them ([access classes](https://docs.unity.com/en-us/cloud-save/concepts/player-data)).
- No production users: no migration. Leftover dev/staging Cloud Save data is cleared once in the Unity Dashboard.

**Data model** (all tables keyed by `env` + `player_id`):

| Table | Columns |
|---|---|
| `players` | `env`, `player_id`, `sign_in_provider` (last seen), `created_at`, `last_seen_at` |
| `profiles` | `env`, `player_id`, `doc` (jsonb, Chang's `ProfileData` JSON, ≤ 64 KB), `updated_at` |
| `progress_logs` | `env`, `player_id`, `lang`, `kind` (`word`/`sentence`), `key`, `mark`, `success_sequence`, `utc_time`, `answers` (jsonb, ≤ 10 `LogUnit`s) — PK on all but the data columns |
| `game_saves` | `env`, `player_id`, `game_id`, `revision`, `data` (jsonb ≤ 256 KB), `updated_at` |
| `entitlements` | `id`, `env`, `player_id`, `product_id`, `source`, `source_txn_id`, `status`, `granted_at`, `revoked_at`; unique (`source`, `source_txn_id`) |

**API v1** (JSON; CORS for the Chang and game origins of the stack; errors `{code, message}`):

| Method, path | What |
|---|---|
| `GET /health` | liveness and DB check |
| `GET /v1/games` | the stack's catalog (no token) |
| `GET /v1/me` | `{playerId, env, signInProvider}`; creates the `players` row |
| `GET`, `PUT /v1/me/profile` | profile document |
| `GET /v1/me/progress/{lang}` | `{words: [log], sentences: [log]}` |
| `POST /v1/me/progress/{lang}` | `{words: [log], sentences: [log]}` changed logs → merged logs of those keys |
| `GET`, `PUT /v1/me/games/{gameId}/save` | `{revision, data}`; `PUT` with the base revision, 409 + current on mismatch |
| `GET /v1/me/entitlements` | `{owned: [productId]}` |
| `POST /v1/me/entitlements/dev-grant`, `dev-revoke` | dev stack only, products of the catalog |
| `DELETE /v1/me` | deletes every row of the player in the token's env |

**Writer merge** (backend and Chang's load): per key, the log whose `utc_time` is later gives `mark`, `success_sequence`, `utc_time`; `answers` = union of both by time (dedup on time + result), last `LOG_LIMIT`. It differs from the guest merge (`PlayerDataMerge`, where the account's mark is never lowered) on purpose: between writers of one player, the later answer is the truth. Both are in the vectors (D8).

### D4. Chang ↔ game protocol 1

Schemas live in `KruChaangPlatform/contracts/` (`catalog.schema.json`, `protocol.schema.json`, `content-base.schema.json`), checked in CI.

**Catalog entry:** `id`, `iconUrl`, `title` {lang: text, `en` required}, `description` {…}, `url` (production or dev game site), `protocol` (1), `minHostProtocol` (1), `platforms` (`webgl`, `telegram`, `android`, `ios`), `webLaunchMode` (`iframe` | `navigate`), `products` (ids, for the dev grant). Catalog files `catalog/dev.json` and `catalog/production.json` are in the platform repo and served by `/v1/games` of each stack; a new game reaches production by the normal promotion.

**Envelope:** `{"v":1,"type":"…","id":"…?","payload":{…}}`.

| Direction | Type | Payload |
|---|---|---|
| game → host | `ready` | `{protocol}` |
| host → game | `launch` | `{token, env, apiUrl, contentUrl, uiLang, learnLang, platform, safeArea, muted, isGuest}` |
| game → host | `auth.refresh` (request) | — → host replies `auth.token {token}` |
| game → host | `exit` | `{reason?}` |
| host → game | `pause`, `resume` | — |
| host → game | `back` | — |
| game → host | `purchase.request` (request) | `{productId}` → `purchase.result {result}` (`success`, `cancelled`, `failed`, `not-available`, `signin-needed`) |
| game → host | `signin.request` | — (host closes the game, opens the guest card) |
| either | `error` | `{code, message, replyTo?}` |

**Launch flow:** the host opens `url#host=chang&v=1` (the marker is not secret). The game, seeing `host=chang`, shows a splash, sends `ready` and waits up to 5 s for `launch`; no login UI before that. With no `launch` it shows its own login. In navigate mode the fragment carries `token`, `env`, `return` (a Chang URL from an allowlist) instead, and the game strips it with `history.replaceState` before anything else.

**Transports:**

| Platform | Host side (Chang) | Game side |
|---|---|---|
| WebGL, Telegram | `ChangGameFrame.jslib`: a fixed full-viewport `<iframe allow="autoplay; fullscreen" referrerpolicy="no-referrer">` over the canvas; `postMessage` with the exact game origin; incoming checked by `event.origin` and `event.source`; messages to C# via `SendMessage` | `window.parent.postMessage(msg, hostOrigin)`; host origins allowlisted in the game build (`kruchaang.win`, `www.`, `staging.`, `dev.`) |
| WebGL navigate | `NavigateGameSurface`: save, then `location.assign(url#…)`; the return URL opens Chang with `#games` (auto-start, Games tab) | fragment in, `location.assign(return)` out |
| Android (iOS later) | `ChangGameWebView.androidlib`: a full-screen `android.webkit.WebView` over the Unity view; game → host through the AndroidX WebKit message listener (JS object `changHost` injected only into the game's origin), host → game through the listener's reply proxy; Back → `back` sent to the game first | detects `window.changHost`, otherwise `window.parent.postMessage`; listens on `changHost.onmessage` or `message` events |
| Editor | no surface: tapping a card shows a popup that games open in WebGL and Android builds; the bridge is covered by EditMode tests and the local WebGL build | — |

Telegram is the WebGL build inside Telegram's WebView; Chang detects it by `tgWebAppData`/`tgWebAppPlatform` in the URL fragment to report `platform: telegram`. Chang loads no Telegram SDK in this change, so the game's own exit control (protocol requirement) is the way back.

- **Navigate mode and token expiry:** with no host to refresh the 1-hour token, the game saves and returns to Chang with `#game=<id>` when its token has under 5 minutes left; Chang reopens the game with a new token. Passing the long-lived Unity session token instead was rejected (account takeover if it leaks).
- **WebView: Chang's own Android plugin `ChangGameWebView.androidlib`** (no paid dependency, owner decision). Java, about 200 lines, next to `ChangGoogleSignIn.androidlib`, Gradle dependency `androidx.webkit:webkit`:
  - a `WebView` in a full-screen `FrameLayout` added to the Unity activity's content view (works with Activity and GameActivity), so Unity keeps running (at the low frame rate of `HostPause`) and can answer `auth.refresh`;
  - bridge: `WebViewCompat.addWebMessageListener(webView, "changHost", {gameOrigin}, listener)` — the JS object exists only on the game's origin, unlike `addJavascriptInterface`, which every page sees and which Google Play's Device and Network Abuse policy warns about for untrusted content ([AndroidX WebKit](https://developer.android.com/reference/androidx/webkit/WebViewCompat#addWebMessageListener(android.webkit.WebView,java.lang.String,java.util.Set%3Cjava.lang.String%3E,androidx.webkit.WebViewCompat.WebMessageListener)), [policy](https://support.google.com/googleplay/android-developer/answer/9888379)); messages to C# by `UnityPlayer.UnitySendMessage`, from C# by the listener's `JavaScriptReplyProxy.postMessage` (the first `ready` gives the proxy);
  - navigation outside the game's origin is blocked (`shouldOverrideUrlLoading`, opened in the external browser instead), except main-frame navigation to the Cloudflare Access team domain `https://kruchaang.cloudflareaccess.com`, which stays in the WebView (dev sites behind Access); `changHost` exists only on the game origin; JavaScript and DOM storage on, `setMediaPlaybackRequiresUserGesture(false)`, `android:hardwareAccelerated="true"` set on the Unity activity manifest via `IPostGenerateGradleAndroidProject` (for WebGL games);
  - Back (`KEYCODE_BACK` on the WebView for API 25–32, plus `OnBackInvokedCallback` with `PRIORITY_OVERLAY` for API 33+) → C# → `back` sent to the game; a second Back within 2 s, or no answer in 2 s, closes the surface;
  - `onRenderProcessGone` returns true, destroys the WebView and reports a crash to C# (surface closes with the error popup) instead of killing the app;
  - safe area: the WebView fills the screen; the game gets the insets in `launch`.

  iOS (with the iOS release): the same surface in Objective-C/Swift with `WKWebView`, `WKScriptMessageHandler` limited to the game's origin and `evaluateJavaScript` for host → game. Alternatives considered: UniWebView 6 ($29.99, rejected: paid, and Chang is public so it would need a private submodule); gree/unity-webview (free, Zlib, but Unity 6 support not stated and its bridge uses `addJavascriptInterface` for every page — [repo](https://github.com/gree/unity-webview)); Vuplex (> $300); Chrome Custom Tabs with a deep link back (no live bridge: no `auth.refresh` or purchase requests, same as `navigate`).

  C# side: `IGameSurface` (open URL, send a message, close; events message received, back pressed, closed, crashed) in Chang's new `Chang.Games.Contracts` asmdef (plain C#: protocol messages, `GameBridge`, `IGameSurface`); `AndroidWebViewGameSurface` in `Game/Games/Surfaces/` calls the plugin through `AndroidJavaObject` and receives `UnitySendMessage` on a host GameObject.

### D5. Token handoff

Chang reads `AuthenticationService.Instance.AccessToken` (the SDK refreshes it); before sending, if it expires in under 5 minutes, Chang refreshes the session first. The token goes only in `launch` and `auth.token` messages to the open game's origin, or in the navigate fragment. Chang never logs message payloads (only types). Sources: [RFC 9700 §4.3.2](https://www.rfc-editor.org/rfc/rfc9700.html) (no tokens in query strings), [MDN postMessage](https://developer.mozilla.org/en-US/docs/Web/API/Window/postMessage).

### D6. Chang structure (follows `Docs/architecture.md`)

| Where | What |
|---|---|
| `Scripts/Services/Backend/BackendClient.cs` (ProjectInstaller) | `UnityWebRequest` JSON client: base URL from `AppEnvironment.BackendUrl`, bearer token, 3 retries on 429/5xx with `Retry-After`, 401 → `AuthorizationService.RequestAuthentication` |
| `Scripts/Services/SaveLoad/BackendDataProvider.cs` (replaces `UnityCloudDataProvider`) | `IDataProvider` over `/v1/me/profile` and `/v1/me/progress/{lang}`; `SaveChangedLogsAsync(lang, words, sentences)` |
| `ProfileService` | tracks changed keys per language and kind since the last successful backend save (persisted in PlayerPrefs `PendingSyncKeys` for offline answers); load = per-key writer merge of backend and local, then push the keys where local is newer; `ReloadProgressAsync()` for after a game |
| `AppEnvironment` | `BackendUrl` (`dev` → `https://dev-api.kruchaang.win`, `staging`/`production` → `https://api.kruchaang.win`), `ContentUrl` (`https://content.kruchaang.win/<env>/`) |
| `Game/Games/GamesCatalogClient.cs` (GameInstaller) | `GET /v1/games`, cached 60 s, filtered by platform and `HostProtocol.Version = 1` |
| `Game/MainTabs/GamesScreen/GamesController`, `GamesView`, `GameCardItem` | ported from `origin/DeMoZ/army-quiz-ui` (Penpot screens, five-tab `TabBar` already built there), fed by the catalog; icon by `UnityWebRequestTexture` |
| `Game/FSM/GameFSMStates/MinigameState.cs` | `StateType.Minigame` (appended); runs `GameLaunchController` |
| `Game/Games/GameLaunchController.cs` | picks the surface, runs the protocol through `GameBridge`, 20 s ready timeout, pause/resume, exit → `ProfileService.ReloadProgressAsync` → Lobby on the Games tab |
| `Game/Games/Contracts/` (`Chang.Games.Contracts.asmdef`) | protocol message types, `GameBridge` (parse, dispatch, request ids), `IGameSurface`; EditMode-tested |
| `Game/Games/Surfaces/IframeGameSurface.cs`, `NavigateGameSurface.cs` + `Plugins/WebGL/ChangGameFrame.jslib` | WebGL/Telegram |
| `Game/Games/HostPause.cs` | `Time.timeScale = 0`, `AudioListener.pause = true`, `Application.targetFrameRate = 5`, restore on close |
| `Game/Games/GamePurchaseRouter.cs` | `purchase.request`: guest → `signin-needed`; `dev` env → backend dev grant → `success`; else `not-available` |
| Account deletion (`LogInController.BeforeAccountDelete` → `ProfileService`) | `DELETE /v1/me` instead of `UnityCloudDataProvider.EraseAllAsync`; same failure handling |
| `Editor/Content/GamesContentExport.cs` | D7 |

Not ported from `army-quiz-minigame`: `QuestionService`/`QuestionSession`/`QuestionPanelView`/`BlurSnapshot`/`QuestionPresetBuilder`, `GameSaveService`, `ProfileData.Games`/`Entitlements`, `EntitlementService` and providers, `GamesCatalog`/`GamesHostConfig` assets, `ChangGameHost`, `MinigameHostController`, the `Games` Addressables group, the SDK package dependency. The question panel and `SentenceQuestionPreparer`/`SentenceAnswerChecker` move to Myth Army (Part D).

### D7. Content export to R2

Editor menu **Chang/Content/Export for games** reads the four book configs (`Resources_Bundled/BookConfigs/Thai`) and the localization CSVs (read only), and writes to `Builds/GamesContent/<version>/`:

- `base.json` (schema `content-base.schema.json`): `schema`, `contentVersion`, `learnLanguage`, `books` (vocabulary and sentences: sections → lessons → keys), `words` (`key`, `learnWord`, `phonetics`, `translations` {lang}, `media` {image, sound {female, male}, slow {…}, syllables {…}} — only files that exist), `sentences` (`key`, `translations`, `words` [`wordKey`, `displayIndex`, `modifiers`]);
- the media files copied from `Resources_Bundled` at their Addressables paths.

`contentVersion` = first 12 hex of SHA-256 over `base.json` without the version field plus the media file hashes. **Chang/Content/Publish games content to dev** uploads the folder to R2 bucket `kruchaang-content` under `dev/<version>/` (skipping existing files), then writes `dev/manifest.json` `{contentVersion, publishedAt}` (`Cache-Control: no-cache`; version folders `immutable`). Promotion copies `manifest.json` from `dev/` to `production/` with the version folder, and is called by the existing **Chang/Content/Promote dev to production (live)** menu (#154; if staging promotion is re-enabled later, it uses the same helper), so CCD and R2 move together. Upload uses `rclone` with an R2 S3 token kept in `ChangExternal` (read by name, never printed). R2 custom domain `content.kruchaang.win`, public read, CORS GET for the game origins. Sources: [R2 public buckets](https://developers.cloudflare.com/r2/buckets/public-buckets/).

- Alternative: Chang reads the same base and media from R2 instead of Addressables — the "one base" end state, but a large Chang change; deferred (Non-Goals). The single export step from the same configs keeps both in step.

### D8. Learning-rules vectors

`KruChaangPlatform/vectors/*.json` with `vectors.schema.json`, tagged `vectors-vX.Y.Z`. Files: `mark-update.json` (question kind, mark, hint, result → mark, success sequence), `log-append.json` (log limit), `writer-merge.json`, `guest-merge.json`, `sentence-hidden-words.json` (display indices + mark → hidden indices), `sentence-check.json` (placed vs expected words → result, misplaced words). Only deterministic rules; random choices (option mix, replaceable words) are not vectors.

Chang: `Tools/LearningVectors/fetch.sh <tag>` downloads the tag's vectors into `Assets/Project/Tests/Editor/LearningVectors/` (committed, the tag in a `VERSION` file); NUnit tests in `Assets/Project/Tests/Editor/` (compiled into `Assembly-CSharp-Editor`, so they can call Chang's code without an asmdef) run each case against `ProfileService`/log methods, `PlayerDataMerge`, and the sentence code. Where Chang's code mixes a rule with state, the rule is pulled into a small static method in the same file (no new classes).

### D9. Purchases and entitlements

The backend ledger is the only owner record (spec `entitlements`). This change: ledger, read, dev grant on dev, `purchase.request` routing in Chang. Follow-up changes, in this order, each re-checking the store rules before shipping:

1. `games-purchases-android`: Unity IAP (Google Play Billing) in Chang; the backend verifies the purchase token with `purchases.productsv2` and acknowledges it, and handles voided purchases ([Play payments policy](https://support.google.com/googleplay/android-developer/answer/9858738), [productsv2](https://developers.google.com/android-publisher/api-ref/rest/v3/purchases.productsv2)). JS in a WebView is allowed ([Device and Network Abuse](https://support.google.com/googleplay/android-developer/answer/9888379)); the JS bridge is limited to the catalog's game origins.
2. `games-purchases-web`: standalone checkout. Stripe's merchant-of-record option does not serve a Thailand-based business ([eligibility](https://docs.stripe.com/payments/managed-payments/eligibility)); Paddle is a merchant of record ([pricing](https://www.paddle.com/pricing)) if it accepts a Thai seller. Fixed fees argue for packs of about $3–5.
3. `games-purchases-telegram`: Telegram Stars only for digital goods in Mini Apps ([Stars](https://core.telegram.org/bots/payments-stars)); the bot in the backend creates invoices, grants on `successful_payment`.
4. iOS (with the iOS release): StoreKit via Unity IAP, the backend verifies the JWS transaction (App Store Server API). Guideline 4.7 requires digital goods in HTML5 games to use IAP (4.7.1), an index of the games with universal links (4.7.4) and age gating (4.7.5); web-bought items may unlock in the app only if they are also sold as IAP (3.1.3(b)); no web checkout inside the iOS app outside the US/EU ([guidelines](https://developer.apple.com/app-store/review/guidelines/)).

Products are non-consumable unlocks with the same id in every store. A game inside a host never shows its own checkout; standalone web shows it.

### D10. Platform repo and operations

```
KruChaangPlatform/                 private
  backend/                         Rust workspace: crates `api` (axum, tokio, sqlx/PostgreSQL, jsonwebtoken, reqwest)
                                   and `rules` (writer merge, pure, vector-tested)
  contracts/                       catalog, protocol, content-base JSON schemas
  vectors/                         learning-rules vectors + schema
  catalog/                         dev.json, production.json
  deploy/                          compose.yaml (api, db, caddy), Caddyfile, deploy.sh, backup.sh,
                                   bootstrap-vm.sh, .env.example (names only)
  docs/                            OPERATIONS.md (accounts, DNS, secrets by name, runbooks), SETUP.md (new computer),
                                   API.md
  .github/workflows/               ci.yml (fmt, clippy, tests incl. vectors, schema checks), deploy-dev.yml, promote.yml
  openspec/
```

- **Hosting:** one Ubuntu 24.04 VM with Docker Compose, two stacks (`/opt/kruchaang`, `/opt/kruchaang-dev`), Caddy in front behind the Cloudflare proxy, like 101online. `bootstrap-vm.sh` installs Docker, firewall, unattended upgrades, swap, fail2ban.
- **CI/CD:** `ci.yml` on every PR; `deploy-dev.yml` on merge to `main` builds an `aarch64`/`x86_64` image (cross-compiled static binary, no emulation), pushes to GHCR by commit sha, deploys dev over SSH; `promote.yml` (manual) deploys the image digest dev runs to production; rollback = promote an older sha. Secrets: GitHub environments `dev` and `production` (SSH key, DB passwords, Unity project id), mirrored in the password manager.
- **New computer:** `docs/SETUP.md` lists the tools (git, gh, Rust via rustup, Docker/Colima, Node for wrangler) and needs nothing from the old machine; deploys never run locally.
- **Backups:** nightly `pg_dump` of production to R2 bucket `kruchaang-backups`, restore runbook tested into dev once.
- **Game sites:** Pages project per game (`mytharmy`: branch `dev` → `dev-mytharmy.kruchaang.win`, `main` → `mytharmy.kruchaang.win`); dev behind the existing Access app "KruChaang dev & staging"; `_headers` with `Referrer-Policy: no-referrer`, `Content-Security-Policy: frame-ancestors` the Chang hosts.

### D11. Spike first, with a decision gate

Before the rest of the work, a vertical slice on dev (tasks.md §1–§6): dev backend with `/health`, `/v1/me`, `/v1/games`, progress read; Myth Army's current WebGL build on `dev-mytharmy.kruchaang.win` with the protocol's `ready`/`launch`/`auth.refresh`/`exit` and one `GET /v1/me/progress/Thai`; Chang dev opening it in an iframe (WebGL desktop Chrome, Android Chrome, iPhone Safari), in Telegram (iOS, Android, Web) and in the Android WebView; a `base.json` for one section on R2. Measured and written down in `Docs/games.md` (Spike results): the tab's memory with both engines (Safari Web Inspector, Chrome `performance.memory`/task manager), load time, whether Access works in the iframe, whether the iPhone survives 10 minutes of play. **Gate:** the owner decides per platform `iframe` vs `navigate` for Myth Army and whether Access stays on dev game sites before §7 starts.

## Risks / Trade-offs

- **R1. Two Unity WASM heaps in one tab on iPhone** (Safari and Telegram iOS cap a tab at roughly 300–500 MB and reload it silently — [WebKit 300782](https://bugs.webkit.org/show_bug.cgi?id=300782)) → measured in the spike; `navigate` mode unloads Chang; Myth Army's WebGL memory settings (initial/maximum heap) tuned in Part D.
- **R2. Cloudflare Access login inside an iframe** (Access cookies are cross-site for the iframe, Safari blocks them) → spike; fallback: open the dev game once top-level to get its cookie, or exclude dev game sites from Access and rely on `noindex` plus dev-only tokens.
- **R3. Telegram native WebViews and nested iframes are undocumented** → spike on all three clients; fallback `navigate`.
- **R4. Telegram Web partitions the iframe's storage** (cross-site under `web.telegram.org` — [storage partitioning](https://privacysandbox.google.com/3pcd/storage-partitioning)) → tokens only in memory, no cookies; game saves on the backend.
- **R5. Unity lock-in for identity** (no bulk export; player ids resolvable only through Unity) → all data is in our database keyed by Unity player id; Custom ID sign-in keeps an exit path; noted in `Docs/save-and-auth.md`.
- **R6. A hosted game holds a 1-hour token able to write the player's data** → only our own origins are allowlisted; the token never leaves memory; restricted child tokens as a later hardening.
- **R7. Own WebView plugin is code we maintain** (WebView quirks per Android version, renderer crashes, audio, rotation) → kept small (one surface, one bridge), crash handling built in, checked on the dev APK on at least two Android versions; gree/unity-webview stays the fallback if it grows.
- **R8. Game progress is client-trusted** → acceptable for a learning app without competitive play; entitlements are never client-written.
- **R9. Learning rules drift between C#, TS and Rust** → vectors pinned by tag in every implementation's tests; a rule change is a vectors release.
- **R10. One VM is a single point of failure** → daily backups, scripted rebuild; Chang keeps working offline from PlayerPrefs and syncs later.

## Migration Plan

1. Spike (§1–§6) on dev only; production is untouched.
2. After the gate, Chang switches to `BackendDataProvider` on dev; staging and production switch with the next Chang release (no users to migrate; old Cloud Save data cleared in the Dashboard).
3. Production backend and `mytharmy.kruchaang.win` go live by promotion before the Chang release that shows the Games tab in production.
4. Rollback: Chang release rollback in Pages (the previous build still reads Cloud Save — acceptable without production users); backend rollback by promoting the previous image; content rollback by moving `manifest.json` back.

## Docs (Chang)

- New `Docs/games.md`: architecture, catalog, protocol summary with a link to the platform contracts, launch per platform, the Android WebView plugin, content export and publish, spike results, how to add a game; row in `Docs/README.md`.
- New ADR `Docs/decisions/0002-web-minigames.md` (supersedes the UPM-package plan).
- `architecture.md` (MinigameState, Games tab, BackendClient, the one asmdef), `save-and-auth.md` (backend instead of Cloud Save, sync and merge, deletion, standalone game sign-in, token handoff), `content-pipeline.md` (export for games, R2), `build-and-deploy.md` (backend and content URLs per environment, promotion including R2, the Android WebView plugin and its Gradle dependency), `ui-design-system.md` (five tabs, Games screen and card), `glossary.md` (catalog, host, surface, content version), `learning-logic.md` (vectors are the reference), privacy policy page (backend host, R2, data kept on our server).

## Part C — ChangGamesSdk (own change `games-sdk-v1`)

Seed for its proposal: the package `com.kruchaang.games.sdk` v1 replaces the v0 contract (major bump) and becomes the client for Unity WebGL games:
- `HostBridge`: protocol 1 over a `.jslib` (`postMessage` to the parent with origin checks) and the Android WebView's `changHost` object; `launch`, `auth.refresh`, `exit`, `back`, `pause`/`resume`, `purchase.request`, `signin.request`; `IsHosted` from the URL fragment; 5 s wait.
- `PlayerSession`: hosted → host token; standalone → Unity Authentication SDK (Google via a GIS popup `.jslib` like Chang's, guest) with the same Unity project and environment from the hostname (`dev-*` → `dev`).
- `BackendClient`: `/v1/me`, progress read and changed-log writes, game save with revision, entitlements.
- `ContentClient`: manifest, `base.json`, sound files (UnityWebRequest).
- `LearningRules`: mark update, log append, sentence hidden words, sentence check — passing the pinned vectors in its tests.
- `FakeHost` for the Editor and standalone dev.

## Part D — MythArmy (own change `myth-army-web`, after `myth-army-mvp`)

Seed for its proposal:
- Myth Army stays a Unity project; it ships as a Unity WebGL site (Brotli, file hashing, memory settings from the spike) on Pages project `mytharmy` (dev → `dev-mytharmy.kruchaang.win`, main → `mytharmy.kruchaang.win`), with a deploy script and `Docs` for it.
- It drops the `IMinigame`/`IGameHost` package entry and uses SDK v1: hosted or standalone start, its own login screen (Google, guest) only when not hosted, a visible exit control when hosted.
- Questions: ports `QuestionPanelView`, `QuestionSession`, `BlurSnapshot`, `SentenceQuestionPreparer`, `SentenceAnswerChecker` from `origin/army-quiz-minigame` into the game, fed by `ContentClient` and the player's progress, writing answers through `BackendClient` with `LearningRules`.
- Save: its run/permanent save becomes a backend game save with revision; paywall reads `mytharmy.full` from entitlements and sends `purchase.request` when hosted (standalone checkout comes with `games-purchases-web`).
- Google OAuth client "KruChaang Web": add `https://mytharmy.kruchaang.win` and `https://dev-mytharmy.kruchaang.win` to JavaScript origins and their `/google-auth/` to redirect URIs (owner step).

## Open Questions

- VM provider (Oracle Always Free ARM on the personal account vs a small Hetzner VM): the scripts target any Ubuntu 24.04 VM, so this is chosen when the VM is created (task 2.4).
- Whether Paddle accepts a Thailand-based seller: decided in `games-purchases-web`.

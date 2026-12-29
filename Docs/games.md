# Games

Chang hosts minigames as external web apps (for example Myth Army on its own Cloudflare Pages site) instead of bundling them as UPM packages — see [ADR 0002](decisions/0002-web-minigames.md).

## Architecture

```mermaid
flowchart LR
    C[Chang Host<br/>WebGL / Telegram / Android] -->|GET /v1/games (public)<br/>/v1/me* (Bearer token)| API[KruChaangPlatform<br/>dev-api / api.kruchaang.win]
    C -->|protocol 1 over<br/>iframe or WebView| G[Minigame Site<br/>mytharmy.kruchaang.win]
    G -->|ChangGamesSdk v1<br/>profile, progress, saves, entitlements| API
    G -->|base.json + media| R2[Cloudflare R2<br/>content.kruchaang.win/env/]
    C -->|export / publish / promote| R2
```

- **Chang host:** `GameFSM` appends `StateType.Minigame` (`Assets/Project/Scripts/Game/FSM/GameFSMStates/MinigameState.cs`). Shared protocol contracts live in `Assets/Project/Scripts/Game/Games/Contracts/Chang.Games.Contracts.asmdef` (`GameBridge`, `GameMessages`, `IGameSurface`).
- **Backend:** `DeMoZ/KruChaangPlatform` serves `/v1/games`, `/v1/me`, profile, progress (`writer-merge`), game saves, entitlements, and `DELETE /v1/me` on `https://dev-api.kruchaang.win` (`dev`) and `https://api.kruchaang.win` (`staging`/`production`).
- **Games SDK:** `DeMoZ/ChangGamesSdk` (`com.kruchaang.games.sdk` v1.0.0) provides `PlayerSession`, `BackendClient`, `ContentClient`, `LearningRules` (passing pinned `vectors-v1.0.0`), and `FakeHost` for standalone/editor testing.
- **Shared content:** exported to Cloudflare R2 at `https://content.kruchaang.win/<env>/` (see [Content pipeline](content-pipeline.md#games-content-export-cloudflare-r2)).

## Catalog

- `Assets/Project/Scripts/Game/Games/GamesCatalogClient.cs` calls `GET /v1/games` without auth (`authorized: false`) with a 60 s cache, filters entries by current platform and supported protocol (`1`), and preserves the last loaded catalog on subsequent network errors while initial load failures (`Games == null`) show the error/Retry state (`GetAsync(force: true)`).
- The **Games** tab (`Assets/Project/Scripts/Game/MainTabs/GamesScreen/`: `GamesController.cs`, `GamesView.cs`, `GameCardItem.cs`) renders catalog cards (icon, title, description) and the error/Retry state.

## Protocol 1 summary

Messages are JSON envelopes `{ "v": 1, "type": "<type>", "id": "<optional>", "payload": { ... } }` parsed and serialized by `GameBridge.cs`. The authoritative JSON schema lives in `DeMoZ/KruChaangPlatform` (tags `contracts-v1.0.0` / `contracts-v1.1.0`), copied for contract tests at `Assets/Project/Tests/Editor/Games/protocol.schema.json`.

| Direction | `type` | Purpose |
| --- | --- | --- |
| Game → Host | `ready` | Game finished booting and is ready for `launch` (`protocol: 1`) |
| Host → Game | `launch` | Initial session: `token`, `env`, `apiUrl`, `contentUrl`, `uiLang`, `learnLang`, `platform`, `safeArea`, `muted`, `isGuest` |
| Game → Host | `auth.refresh` | Requests a refreshed access token (matched by `id`) |
| Host → Game | `auth.token` | Reply with a token valid for at least 5 more minutes |
| Host → Game | `pause` / `resume` | App focus or visibility changes |
| Host → Game | `back` | Android Back button forwarded to the game first |
| Game → Host | `exit` | Closes the game and returns Chang to the Games tab |
| Game → Host | `purchase.request` | Requests purchase of `productId` (matched by `id`) |
| Host → Game | `purchase.result` | `success`, `cancelled`, `failed`, `not-available`, or `signin-needed` |
| Game → Host | `signin.request` | Closes the game and opens the Profile tab with the guest card |
| Both | `error` | Error code/message (optional `replyTo`) |

Unknown message types are ignored. Malformed JSON envelopes are dropped without throwing.

## Launch per platform and HostPause

`GameLaunchController.cs` opens one game at a time via `IGameSurface`, applies `HostPause.cs` (`Time.timeScale = 0`, `AudioListener.pause = true`, `Application.targetFrameRate = 5`, restored on close), enforces a 20 s `ready` timeout with the `Games.LoadFailed` popup, and awaits `ProfileService.ReloadProgressAsync(closeCt)` on close (with `_closeCts` cancelling in-flight reloads if `MinigameState.Exit()` fires).

- **WebGL `iframe` (default for web):** `IframeGameSurface.cs` + `Assets/Plugins/WebGL/ChangGameFrame.jslib` mounts a full-viewport iframe (`allow="autoplay; fullscreen"`, `referrerpolicy="no-referrer"`), posts only to the game's exact origin, checks both `event.origin` and `event.source` on incoming messages, and removes the iframe on close.
- **WebGL `navigate` (fallback):** `GameLaunchController.NavigateAsync` saves progress first, then `NavigateGameSurface.cs` navigates the tab to the game URL with fragment parameters (`host`, `v`, `token`, `env`, `return`), and relies on `Assets/WebGLTemplates/ChangPWA/index.html` (`#games` / `#game=<id>`) to auto-start Chang and return to the Games tab or reopen the game. Telegram in-app browsers are detected from `tgWebAppPlatform` or `tgWebAppData` in the start URL fragment (`platform: telegram`).
- **Android WebView:** `AndroidWebViewGameSurface.cs` delegates to the native plugin below.
- **Editor:** `LobbyState.ShowOpenInBuildPopup` shows `Games.OpenInBuild` instead of launching a surface.

## Token handoff, purchases, and sign-in

- **Token handoff:** `GameTokenProvider.cs` checks JWT expiry (`GameToken.cs`) and refreshes when less than 5 minutes remain. Tokens are delivered only via origin-scoped `postMessage` / WebView reply proxy (or the URL fragment in `navigate` mode) — never in query strings, logs, or catalog requests.
- **Purchases:** `GamePurchaseRouter.cs` handles `purchase.request`: guests receive `signin-needed` without calling the backend; `dev` calls `POST /v1/me/entitlements/dev-grant` and returns `success` (or `signin-needed` on `403 signin_needed`, `failed` on errors); `staging` and `production` return `not-available` until store providers are added.
- **Sign-in requests:** `signin.request` closes the game with `MainTabType.Profile` and `openGuestSignIn: true` (`GameBus.OpenGuestSignIn` → `LobbyState` → `LobbyController.ReturnToTab(tab, openGuestSignIn)`), opening the guest account card (`MainScreenBus.OnLogOutClicked`).

## Android WebView plugin

`Assets/Plugins/Android/ChangGameWebView.androidlib` provides a thin native overlay (`GameWebViewBridge.java`, `androidx.webkit:webkit`):

- Full-screen WebView layered over the Unity view with autoplay and hardware acceleration enabled.
- `AndroidWebViewManifestPostprocessor` in `Assets/Project/Scripts/Editor/Build/AndroidBuild.cs` sets `android:hardwareAccelerated="true"` on `UnityPlayerActivity` / `UnityPlayerGameActivity` in the generated Gradle manifest so WebGL renders inside the WebView.
- Origin-scoped `addWebMessageListener` sends game messages via `UnitySendMessage` to `GameWebViewReceiver.cs` and replies over the reply proxy; navigation to other origins opens externally (`shouldOverrideUrlLoading`).
- API 33+ `OnBackInvokedCallback` is isolated inside the nested `Api33Back` class behind `Build.VERSION.SDK_INT < Build.VERSION_CODES.TIRAMISU` to avoid ART verification soft-fails on API 25–32.
- `onRenderProcessGone` closes the WebView, fires the crash callback (`Games.LoadFailed` popup), and keeps Chang alive.

## Content export and R2 layout

Games read shared Thai learning content from Cloudflare R2 (`https://content.kruchaang.win/<env>/`):

- `<env>/<contentVersion>/base.json` and media files copied at their Addressables paths (`Cache-Control: public, max-age=31536000, immutable`).
- `<env>/manifest.json` (`{"contentVersion":"<12-hex>","publishedAt":"<UTC ISO-8601>"}`, `Cache-Control: no-cache`).

Use **Chang/Content/Export for games** (`GamesContentExport.cs`), **Chang/Content/Publish games content to dev** (`GamesContentPublish.cs`), and **Chang/Content/Promote dev to production (live)** (`ContentRelease.cs`). See [Content pipeline](content-pipeline.md) and [Build and deploy](build-and-deploy.md) for the exact release order and token setup.

## How to add a game

1. Create a Cloudflare Pages project for the game (`dev-<slug>.kruchaang.win` for branch `dev`, `<slug>.kruchaang.win` for branch `main`) with `_headers` setting `Referrer-Policy: no-referrer` and `Content-Security-Policy: frame-ancestors` for the Chang hosts.
2. Integrate `com.kruchaang.games.sdk` v1 (`HostBridge` / `PlayerSession` / `BackendClient` / `ContentClient` / `LearningRules`) and implement protocol 1 (`ready`, `launch`, `auth.refresh`, `exit`, `back`, `pause`/`resume`, optional `purchase.request` / `signin.request`).
3. Add the game entry (and optional product IDs for entitlements) to `catalog/dev.json` in `DeMoZ/KruChaangPlatform` (with `webLaunchMode: "iframe"` or `"navigate"`), including its icon URL.
4. Verify in Chang dev (WebGL + Android APK): card renders, `PlayerId` matches, `auth.refresh` works, exit returns to the Games tab, and progress updates appear in Chang after close.
5. For production, disable any dev debug overlays, verify standalone login origins, add the entry to `catalog/production.json`, and promote.

## Spike results

Measured against:

- **Chang dev host:** `https://dev.kruchaang.win/` (Cloudflare Pages deployment `5c3a5bc0-e618-4859-8531-7fd2ad24c21a`, WebGL Release `0.1.2` Brotli, CCD `dev` release `#41`)
- **Myth Army dev build:** `https://dev-mytharmy.kruchaang.win/#host=chang&v=1` (spike commit `357f779`, `059becb5.mytharmy.pages.dev`; updated 2026-12-28 to commit `0f8f181`, `1cf0d26f.mytharmy.pages.dev`, `ChangGamesSdk v1.0.0`)
- **Dev backend:** `https://dev-api.kruchaang.win` (`platform-v0`, `main` `9e70fa1`)
- **Date:** 2026-12-27 (Android WebView + Access removal update: 2026-12-29)

### Hosted launch matrix (5.1)

| Client | Launch mode | Opens / Access | Player ID match | `auth.refresh` | Exit returns | Load time | Memory (both engines) | Notes / 10-min check |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Desktop Chrome (Orca Chromium, 481×767) | `iframe` (`allow="autoplay; fullscreen"`, `referrerpolicy="no-referrer"`) | Pass (no Access block inside iframe; no 20 s `Ready timeout`) | Yes (`QtXTI6akvjTV24a2hnXxTfpiXHGN`, `env dev`, `words 0`) | Pass (`refresh ok`; `auth.refresh id=g1` → `auth.token id=g1`) | Pass (iframe removed, returned to Games tab, `GET /v1/games -> 200`, no error popup) | ≤ ~18 s warm-cache (`.data.br` revalidated from `UnityCache`; 4× 10 s heap logs within 48 s of click; cold load unmeasured) | Chang JS heap: 33.0 → 51.3 MB (52.4 MB total) → 51.5 MB after exit; Myth Army WASM heap: 64.0 MB (`performance.memory` excludes cross-origin iframe WASM heap) | No tokens logged, no console errors (only Unity `persistentDataPath` deprecation warning); 10-min check N/A on desktop |
| Android Chrome (Galaxy S10e `SM-G970F`, Android 12 API 31, 360×650) | `iframe` (`allow="autoplay; fullscreen"`, `referrerpolicy="no-referrer"`) | Pass (Access signed in on Chang; no Access block inside iframe; no 20 s `Ready timeout`) | Yes (`mccsTGqK8dWIvubE4YgTlCKNhhV9`, `env dev`, `words 0`) | Pass (`refresh ok`; `auth.refresh id=g1` → `auth.token id=g1`) | Pass (iframe removed, returned to Games tab, no error popup) | 4.6 s to `ready` / 8.0 s to `auth.token` cold (`.data.br` download 1.4 s; 4.7 s from tap to `MinigameState`) | Chrome PSS: renderer 421.7 → 604.0 MB (607.3 MB post-exit), GPU 295.5 → 357.3 MB (295.5 MB post-exit), browser 177.0 → 173.7 MB (active total 894 → 1,135 MB, +241 MB); Chang JS heap 9.5 MB; Myth Army WASM heap 64.0 MB | No tokens logged, no console errors. Warnings: DXT1/DXT5 decompression on mobile GPU, Unity `persistentDataPath` deprecation, 3 origin-mismatch `postMessage` warnings during host-origin probe. Dev debug label overlaps bottom edge of `Check` button at 360×650; 10-min check N/A on Android |
| iPhone Safari | `iframe` | Pass (owner confirmed working) | Deferred (owner) | Deferred (owner) | Deferred (owner) | Deferred (owner) | Deferred (owner) | Detailed metrics and 10-min check deferred by owner until iOS build work starts |
| Telegram iOS | `iframe` | Deferred (owner) | Deferred (owner) | Deferred (owner) | Deferred (owner) | Deferred (owner) | Deferred (owner) | Deferred by owner until iOS build work starts (plain link in Telegram in-app browser) |
| Telegram Android | `iframe` | Skipped (owner) | Skipped (owner) | Skipped (owner) | Skipped (owner) | Skipped (owner) | Skipped (owner) | Skipped by owner (equivalent to Android Chrome in-app browser, covered above) |
| Telegram Web | `iframe` | N/A (plain link) | N/A | N/A | N/A | N/A | N/A | Opening `https://dev.kruchaang.win/` from Telegram Web opens a standard browser tab (equivalent to Desktop Chrome above; no Telegram Mini App bot in this spike) |
| Dev Android APK | `webview` | Pass on Android 12 (`SM-G970F`, S10e, full-screen WebGL render, no Access wall) & Android 16 (`SM-X115`, visible WebGL render, `1,233` frames, 50th `20 ms`, no Access block) | Yes on Android 12 (`FcafRtLTFH4FQ6f5e8q3kGsq7Nac`, `env dev`, `words 0`, `content 0d2ffd44d72c`) & Android 16 (`ts5lsMvK5MmpOIzKFoa2YnOcK1MZ`, `env dev`, `words 0`, `content 0d2ffd44d72c`) | Pass (`host< auth.refresh id=g1` → `host> auth.token id=g1`; `8.32 s` on S10e, `11.7 s` on `SM-X115`) | Pass on Android 12 (`view.setOnKeyListener`: `host> back` → `host< exit` → `GET /v1/me/progress/Thai -> 200` → Games tab, `GET /v1/games -> 200`) & Android 16 (`Api33Back`: `host> back` → `host< exit` → Games tab) | S10e (`SM-G970F`, cold): `3.36 s` to `ready` / `3.40 s` to `launch` / `8.32 s` to `auth.token`; `SM-X115`: `3.9 s` / `4.2 s` / `11.7 s` | S10e: Chang RSS `803 → 709 MB` post-crash, WebView renderer RSS `265.6 MB`; Myth Army WASM heap `80.0 MB`. `SM-X115`: Chang PSS `656.6 → 789.0 MB` (`+132.4 MB`, `768.4 MB` post-exit), WebView renderer PSS `234.0 MB` (`RSS 318.9 MB`, `229.0 MB` post-exit); Myth Army WASM heap `64.0 → 76.8 MB` | Rebuilt Android dev Addressables (`ContentRelease`: CCD `dev` Android release `#8`, `a80d1b41-94fc-4f1b-93e0-b1ed90cb14e0`, badge `live`) and `Chang-0.1.2-dev.apk` (`2026-12-30 03:48:22`, `m_buildTarget: Android`) after previous APK packaged `assets/aa/WebGL/`. Verified on Galaxy S10e `SM-G970F` (Android 12 API 31, `1080×2280`): `am crash 25840` logged `render process gone, crashed=true`, closed WebView with `Error: The game could not be loaded` popup, and kept Chang (`25596`) alive. `shouldOverrideUrlLoading` external redirect and Editor `LobbyState.ShowOpenInBuildPopup` are present in code. Tab A9 re-verification skipped per owner request (single-device verification on S10e; earlier `SM-X115` Android 16 run also recorded above) |

### Navigate mode (5.2)

| Client | Launch mode | Opens / Access | Player ID match | `auth.refresh` | Exit returns | Load time | Memory | Notes / 10-min check |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| iPhone Safari | `navigate` | Deferred (owner) | N/A (returns on expiry) | Deferred (owner) | Deferred (owner) | Deferred (owner) | Deferred (owner) | Deferred by owner until iOS build work starts (`NavigateGameSurface` and `#games`/`#game=<id>` return flow verified in local WebGL build under task `3.4`) |
| Telegram iOS | `navigate` | Deferred (owner) | N/A (returns on expiry) | Deferred (owner) | Deferred (owner) | Deferred (owner) | Deferred (owner) | Deferred by owner until iOS build work starts (`NavigateGameSurface` and `#games`/`#game=<id>` return flow verified in local WebGL build under task `3.4`) |

### Gate decisions (5.3)

- `webLaunchMode` per platform: `iframe` for web (owner decision 2026-12-29; `navigate` remains implemented as fallback; Android uses `webview`). Matches `catalog/dev.json`.
- Cloudflare Access on dev game sites: Disabled on `dev-mytharmy.kruchaang.win` (owner decision 2026-12-28, applied 2026-12-29; verified `HTTP/2 200`; relies on `noindex` + dev-only tokens per design.md R2). `dev.kruchaang.win`, `staging.*`, and `dev.mytharmy.pages.dev` remain behind Access (`HTTP/2 302`).

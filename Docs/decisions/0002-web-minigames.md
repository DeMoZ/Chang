# 0002. Host minigames as external web apps instead of UPM packages

- **Status:** Accepted
- **Date:** 2026-12-29

## Context

The earlier `army-quiz-minigame` approach planned to embed minigames directly inside Chang as Unity Package Manager (UPM) packages. That coupled each game's Unity version, assets, build size, and release cycle to Chang's, made standalone web launches harder, and complicated shipping new games independently.

We also needed a single backend for player data, entitlements, and catalog metadata across Chang (WebGL, Telegram in-app browser, Android) and standalone minigames, plus shared deterministic learning rules so progress behaves identically everywhere.

## Decision

Minigames are built and deployed as standalone web sites (each on its own Cloudflare Pages project, e.g. `mytharmy.kruchaang.win` / `dev-mytharmy.kruchaang.win`) and opened from Chang through a versioned host protocol (protocol 1):

- Chang reads the game catalog from the KruChaangPlatform backend (`GET /v1/games`) and opens each game full screen via a platform surface (`IframeGameSurface` or `NavigateGameSurface` fallback on WebGL/Telegram, `AndroidWebViewGameSurface` backed by `ChangGameWebView.androidlib` on Android).
- Games integrate `com.kruchaang.games.sdk` (`ChangGamesSdk` v1) for hosted/standalone sessions, backend calls, R2 content loading, and learning rules validated against pinned `vectors-v1.0.0` JSON vectors.
- Shared learning content (`base.json` and media) is exported from Chang to Cloudflare R2 (`content.kruchaang.win/<env>/`).
- Player profile, progress, minigame saves, and entitlements live in KruChaangPlatform (`api.kruchaang.win` / `dev-api.kruchaang.win`), retiring Unity Cloud Save.
- This decision supersedes the UPM-package plan of `army-quiz-minigame`.

## Alternatives

- **UPM packages inside Chang (previous `army-quiz-minigame` plan):** keeps everything in one binary, but forces synchronized Unity upgrades, inflates Chang's WebGL/APK download size, and prevents independent game deploys and standalone URLs.
- **Third-party `unity-webview` plugin on Android:** avoided initially to keep the Android surface minimal and directly controlled (`ChangGameWebView.androidlib` handles origin-scoped `addWebMessageListener`, API 33+ back callbacks, and renderer crash recovery; `AndroidWebViewManifestPostprocessor` in `AndroidBuild.cs` enables `android:hardwareAccelerated="true"`); remains a fallback if WebView maintenance grows.

## Consequences

- Games ship independently of Chang releases and can be played both inside Chang and standalone with the same account and learning progress.
- Chang's build size stays small and new games require only a catalog entry and protocol 1 support.
- Requires maintaining the `KruChaangPlatform` backend, versioned contracts (`contracts-v*`), learning-rule test vectors (`vectors-v*`), R2 content publishing/promotion, and the thin Android WebView plugin.
- WebGL iframe launches load a second WASM heap while Chang stays paused at low FPS; `navigate` mode remains implemented as a fallback for constrained browsers.

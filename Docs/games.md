# Games

This page tracks the `web-minigames` spike results. Full architecture, protocol summary, launch flow, Android WebView plugin, content export, and how-to-add-a-game documentation will be written in task `12.1` after the `5.3` gate.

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
| Dev Android APK | `webview` | Pass on Android 16 (`SM-X115`, visible WebGL render, `1,233` frames, 50th `20 ms`, no Access block) | Yes on Android 16 (`ts5lsMvK5MmpOIzKFoa2YnOcK1MZ`, `env dev`, `words 0`, `content 0d2ffd44d72c`, compact bar with no overlap) | Pass (`host< auth.refresh id=g1` → `host> auth.token id=g1`; `11.7 s` on `SM-X115`, `14.1 s` pre-fix on S10e) | Pass on Android 16 (`Api33Back`: `host> back` → `host< exit` → Games tab, `GET /v1/games -> 200`, no error popup) | `SM-X115`: `3.9 s` to `ready` / `4.2 s` to `launch` / `11.7 s` to `auth.token` (S10e pre-fix: `5.7 s` / `6.0 s` / `14.1 s`) | `SM-X115`: Chang PSS `656.6 → 789.0 MB` (`+132.4 MB`, `768.4 MB` post-exit), WebView renderer PSS `234.0 MB` (`RSS 318.9 MB`, warmed `229.0 MB` post-exit); Myth Army WASM heap `64.0 → 76.8 MB` | Rebuilt `Chang-0.1.2-dev.apk` (`bc884e4f`, `android:hardwareAccelerated="true"`, `Api33Back`, EditMode `176/176`) verified on Galaxy Tab A9 `SM-X115` (Android 16 API 36, `800×1340`): `am crash` on WebView renderer (`25604`) logged `render process gone, crashed=true`, closed WebView with `The game could not be loaded` popup, and kept Chang (`24837`) responsive after OK. Android 16 showed a one-time compatibility dialog at first launch ("This app isn't compatible with the latest version of Android"). Second-device S10e (Android 12) re-test waived by owner; `shouldOverrideUrlLoading` external redirect and Editor `LobbyState.ShowOpenInBuildPopup` are present in code |

### Navigate mode (5.2)

| Client | Launch mode | Opens / Access | Player ID match | `auth.refresh` | Exit returns | Load time | Memory | Notes / 10-min check |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| iPhone Safari | `navigate` | Deferred (owner) | N/A (returns on expiry) | Deferred (owner) | Deferred (owner) | Deferred (owner) | Deferred (owner) | Deferred by owner until iOS build work starts (`NavigateGameSurface` and `#games`/`#game=<id>` return flow verified in local WebGL build under task `3.4`) |
| Telegram iOS | `navigate` | Deferred (owner) | N/A (returns on expiry) | Deferred (owner) | Deferred (owner) | Deferred (owner) | Deferred (owner) | Deferred by owner until iOS build work starts (`NavigateGameSurface` and `#games`/`#game=<id>` return flow verified in local WebGL build under task `3.4`) |

### Gate decisions (5.3)

- `webLaunchMode` per platform: `iframe` for web (owner decision 2026-12-29; `navigate` remains implemented as fallback; Android uses `webview`). Matches `catalog/dev.json`.
- Cloudflare Access on dev game sites: Disabled on `dev-mytharmy.kruchaang.win` (owner decision 2026-12-28, applied 2026-12-29; verified `HTTP/2 200`; relies on `noindex` + dev-only tokens per design.md R2). `dev.kruchaang.win`, `staging.*`, and `dev.mytharmy.pages.dev` remain behind Access (`HTTP/2 302`).

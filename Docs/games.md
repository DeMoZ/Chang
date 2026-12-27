# Games

This page tracks the `web-minigames` spike results. Full architecture, protocol summary, launch flow, Android WebView plugin, content export, and how-to-add-a-game documentation will be written in task `12.1` after the `5.3` gate.

## Spike results

Measured against:

- **Chang dev host:** `https://dev.kruchaang.win/` (Cloudflare Pages deployment `5c3a5bc0-e618-4859-8531-7fd2ad24c21a`, WebGL Release `0.1.2` Brotli, CCD `dev` release `#41`)
- **Myth Army dev build:** `https://dev-mytharmy.kruchaang.win/#host=chang&v=1` (commit `357f779`, Cloudflare Pages deployment `059becb5.mytharmy.pages.dev`, `ChangGamesSdk v1.0.0`)
- **Dev backend:** `https://dev-api.kruchaang.win` (`platform-v0`, `main` `9e70fa1`)
- **Date:** 2026-12-27

### Hosted launch matrix (5.1)

| Client | Launch mode | Opens / Access | Player ID match | `auth.refresh` | Exit returns | Load time | Memory (both engines) | Notes / 10-min check |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Desktop Chrome (Orca Chromium, 481×767) | `iframe` (`allow="autoplay; fullscreen"`, `referrerpolicy="no-referrer"`) | Pass (no Access block inside iframe; no 20 s `Ready timeout`) | Yes (`QtXTI6akvjTV24a2hnXxTfpiXHGN`, `env dev`, `words 0`) | Pass (`refresh ok`; `auth.refresh id=g1` → `auth.token id=g1`) | Pass (iframe removed, returned to Games tab, `GET /v1/games -> 200`, no error popup) | ≤ ~18 s warm-cache (`.data.br` revalidated from `UnityCache`; 4× 10 s heap logs within 48 s of click; cold load unmeasured) | Chang JS heap: 33.0 → 51.3 MB (52.4 MB total) → 51.5 MB after exit; Myth Army WASM heap: 64.0 MB (`performance.memory` excludes cross-origin iframe WASM heap) | No tokens logged, no console errors (only Unity `persistentDataPath` deprecation warning); 10-min check N/A on desktop |
| Android Chrome | `iframe` | Pending | Pending | Pending | Pending | Pending | Pending | Pending |
| iPhone Safari | `iframe` | Pending | Pending | Pending | Pending | Pending | Pending | Pending (10-min play check required) |
| Telegram iOS | `iframe` | Pending | Pending | Pending | Pending | Pending | Pending | Pending (10-min play check required) |
| Telegram Android | `iframe` | Pending | Pending | Pending | Pending | Pending | Pending | Pending |
| Telegram Web | `iframe` | Pending | Pending | Pending | Pending | Pending | Pending | Pending |
| Dev Android APK | `webview` | Pending | Pending | Pending | Pending | Pending | Pending | Pending (waiting on task `3.8` APK build and second Android version) |

### Navigate mode (5.2)

| Client | Launch mode | Opens / Access | Player ID match | `auth.refresh` | Exit returns | Load time | Memory | Notes / 10-min check |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| iPhone Safari | `navigate` | Pending | N/A (returns on expiry) | Pending | Pending | Pending | Pending | Pending |
| Telegram iOS | `navigate` | Pending | N/A (returns on expiry) | Pending | Pending | Pending | Pending | Pending |

### Gate decisions (5.3)

- `webLaunchMode` per platform: Pending owner decision.
- Cloudflare Access on dev game sites: Pending owner decision.

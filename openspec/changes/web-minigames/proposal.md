# Proposal

## Why

The owner wants minigames inside KruChaang that can be added, updated or removed without rebuilding Chang, and that also work as standalone web games. The previous plan (change `army-quiz-minigame`, games as UPM packages compiled into Chang, questions asked by Chang's host) ties every game release to a Chang release and keeps all player data in Unity Cloud Save, where a game and Chang cannot safely write the same progress. This change replaces it with web minigames: each game is its own web build on its own subdomain, Chang opens it full screen, and one backend owns the player's data for Chang and every game.

Issue: https://github.com/DeMoZ/Chang/issues/132 (minigames). Related: #125–#128 (sign-in providers; Google is done and is the identity games reuse).

## What Changes

**Chang (this repo):**
- A **Games** tab (Words, Sentences, Repeat, Games, Profile) lists the games of a **games catalog** downloaded from the backend (id, icon, localized title and description, URL, protocol version, platforms, web launch mode). Adding or removing a game never needs a Chang build.
- Chang **opens a game full screen** and pauses itself: an iframe over the Unity canvas on WebGL and in Telegram (or, per game, a full-page navigation that returns to Chang), an in-app WebView on Android (and iOS later). It hands the game the signed-in player's token, refreshes it on request, and comes back when the game exits. Only Chang and one game run at a time.
- Chang **stores the profile and the learning progress through the backend** instead of Unity Cloud Save, so progress written by a game is the same progress Chang shows. **BREAKING** (no production users, so no migration): Cloud Save is no longer used; PlayerPrefs stays as the offline copy.
- **Delete account** removes the player's data from the backend instead of Cloud Save.
- A **content export** publishes the word and sentence base as versioned JSON and its sounds and pictures as plain files on a CDN, for games to read; it is promoted dev → production with Chang's content (matching the `content-release` flow).
- Chang's learning rules are checked against **shared JSON test vectors** (marks, logs, merge, sentence word hiding, answer check).
- Docs and an ADR; the privacy policy lists the new server and storage.

**New repo `DeMoZ/KruChaangPlatform`** (planned here, moves there at bootstrap):
- **Rust backend** (`api.kruchaang.win`, `dev-api.kruchaang.win`): verifies Unity Authentication tokens, stores profile, word and sentence logs (merged per key), game saves and an entitlement ledger (dev grant only in this change), and serves the games catalog.
- **Contracts**: JSON schemas of the games catalog, the Chang ↔ game message protocol and the content base, and the learning-rules test vectors.
- **Operations** like 101online: Docker on a VM, CI on every PR, automatic deploy to dev, production only by a manual promotion, dev behind Cloudflare Access, and a setup that does not depend on one development computer.

**Other repos (own OpenSpec changes, seeded from design.md):**
- `DeMoZ/ChangGamesSdk` becomes the C# client for Unity-made games: the bridge to Chang, the backend client, the content loader, the learning rules (passing the same vectors) and a fake host.
- `DeMoZ/MythArmy` stays a Unity project and becomes a standalone Unity WebGL site at `mytharmy.kruchaang.win` / `dev-mytharmy.kruchaang.win` with its own login and its own question panel.

**Superseded:** change `army-quiz-minigame` and PR #139 are not merged; the branch stays as a reference. Its Games tab is reused here; its question service, save slots and entitlements in Chang are dropped (the question panel moves to Myth Army, saves and entitlements to the backend).

**Out of scope:**
- Real payments: Google Play Billing, App Store IAP, web checkout (Paddle or Stripe), Telegram Stars, and their server-side receipt checks. Each is a follow-up change; this change carries the ledger, the purchase messages and a dev-only grant.
- The iOS app and its WebView build (the code path is kept, iOS ships later); Apple guideline 4.7 items (game index, age gating) are listed for the iOS change.
- The TypeScript learning package and any TypeScript game (deferred to the first TS game; the schemas and vectors it will implement are part of this change).
- Moving Chang's own word and sentence assets from Addressables/CCD to the CDN files.
- Telegram and Apple sign-in providers (#127, #128); leaderboards; offline play of games.

## Capabilities

### New Capabilities
- `games-tab`: the Games tab in Chang and the games catalog it shows (download, platform and protocol filtering, card states).
- `game-launch`: how Chang opens a game full screen on each platform, pauses itself, hands over and refreshes the player token, routes purchase and sign-in requests, and returns when the game exits.
- `player-data-sync`: how Chang loads and saves the profile and learning progress through the backend, keeps an offline copy, and merges a guest into an account.
- `games-content-export`: the published word and sentence base (versioned JSON plus sound and picture files) and its promotion between environments.
- `games-protocol`: the contract between a host and a game: catalog schema, message envelope and types, versions, token handling, and the game's login behaviour with and without a host token. Moves to KruChaangPlatform.
- `backend-identity`: how the backend identifies a player from a Unity Authentication token and per environment. Moves to KruChaangPlatform.
- `player-data-api`: the backend API for profile, word and sentence logs (with per-key merge), game saves and account data deletion. Moves to KruChaangPlatform.
- `entitlements`: the entitlement ledger, reading entitlements, and the dev-only grant. Moves to KruChaangPlatform.
- `learning-rules`: the shared learning rules expressed as JSON test vectors that every implementation (Chang, the C# games SDK, later the TS package, the backend merge) must pass. Moves to KruChaangPlatform.
- `platform-operations`: backend environments, deploy and promotion, game site hosting, and a setup reproducible from the repo on any development computer. Moves to KruChaangPlatform.

### Modified Capabilities
- `player-account-deletion`: **Delete account** removes the player's data from the backend instead of Unity Cloud Save; failure handling stays the same.

## Impact

- **Chang code:** new `Assets/Project/Scripts/Game/Games/` (catalog client, launch, bridge, surfaces), `Game/MainTabs/GamesScreen/` (from the `army-quiz-ui` branch, adapted), `Game/FSM/GameFSMStates/MinigameState.cs`, `Plugins/WebGL/ChangGameFrame.jslib`, `Services/SaveLoad/BackendDataProvider.cs`, Editor content export; changed `ProfileService`, `UnityCloudDataProvider` (removed), `ProjectInstaller`, `GameInstaller`, `MainTabType`, `MainUiView`, `LobbyController`, `LobbyState`, `GameFSM`, `AppEnvironment` (backend and content URLs), the account deletion path, EditMode tests for the learning vectors.
- **New plugin, no paid dependency:** Chang's own small Android WebView plugin `Plugins/Android/ChangGameWebView.androidlib` (Java, AndroidX WebKit message bridge), like the existing `ChangGoogleSignIn.androidlib`; an iOS WKWebView counterpart comes with the iOS release.
- **Services:** a VM for the backend (Docker, PostgreSQL, Caddy), Cloudflare R2 for content files, Cloudflare Pages projects per game, DNS records `api`, `dev-api`, `content`, `mytharmy`, `dev-mytharmy`; Google OAuth client "KruChaang Web" gets the game origins; Unity Cloud Save is no longer written.
- **Penpot:** the five-tab `TabBar` and the Games screen and card (already drawn for PR #139).
- **Localization:** `Games.*` and `Lobby.Tab.Games` rows for the `Lobby` sheet (listed in tasks.md, not edited in CSVs).
- **Docs:** new `Docs/games.md` and ADR `Docs/decisions/0002-web-minigames.md`; `architecture.md`, `save-and-auth.md`, `content-pipeline.md`, `build-and-deploy.md`, `glossary.md`, `ui-design-system.md`, the privacy policy page.
- **Other repos:** KruChaangPlatform (new), ChangGamesSdk and MythArmy (own changes).

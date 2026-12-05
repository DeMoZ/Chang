# Design

## Context

See `proposal.md` (Why). Current state that shapes the approach:

- The site is the WebGL build folder `Builds/WebGL/Chang`, uploaded as is to the Cloudflare Pages project `kruchaang` (`npx wrangler pages deploy … --branch dev|staging|main`, Roman runs it; `Docs/build-and-deploy.md` → Deploy to Cloudflare Pages). `dev.` and `staging.` are behind Cloudflare Access; production `kruchaang.win` and `www.kruchaang.win` are public.
- `WebGLBuild.Build` (`Assets/Project/Scripts/Editor/Build/WebGLBuild.cs:24-52`) only sets the template `PROJECT:ChangPWA` and calls `BuildPipeline.BuildPlayer`. There is no post-processor that copies template files: Unity itself copies every file and folder of `Assets/WebGLTemplates/ChangPWA` into the output and runs its template preprocessor over the text files (that is how `ServiceWorker.js`, `manifest.webmanifest` and `_headers` get there). `google-auth/index.html` (#126) reaches `https://<host>/google-auth/` the same way, so a `privacy/index.html` folder in the template is enough. The only build post-processor is `WebGLBuildVersion` (writes `version.json`).
- The site has no `404.html` and no `_redirects`, so Cloudflare Pages answers an unknown path with the root `index.html` (the game). That is why `/privacy` shows the game today. For a folder that has `index.html`, Pages serves `/privacy/` and redirects `/privacy` and `/privacy/index.html` to `/privacy/` (308) — its standard "pretty URL" handling, no configuration needed.
- `_headers` (`Assets/WebGLTemplates/ChangPWA/_headers`) sets rules only for `Build/*`, `/`, `/index.html`, `/ServiceWorker.js`, `/manifest.webmanifest`, `/version.json`. Other HTML gets Pages' default `Cache-Control: public, max-age=0, must-revalidate`; the zone has **Browser Cache TTL: Respect Existing Headers**. So a policy update is visible on the next request without a `_headers` change.
- `ServiceWorker.js` is registered from the game page with scope `/` (`index.html:63-66`), so it also controls `/privacy/`. Its `fetch` handler (`ServiceWorker.js:41-50`) treats `mode === 'navigate'` as network-first: `/privacy/` is fetched from the network, a 200 is stored under its own URL in the per-build cache, and the cache is used only offline (`cache.match(request)` on the same URL — it never returns the game's `index.html` for another path). A 308 redirect of `/privacy` is an opaque redirect for a navigation, `response.ok` is false, so it is not cached and the browser follows it. No change to the Service Worker is needed.
- The start screen (`index.html:45-54`, `TemplateData/style.css:22-36`) is drawn in game UI units (`--u`) like `Loading.prefab`, with the logo from the top and the **Play** button / progress from the bottom (`bottom: calc(var(--u) * 374)`). The bottom ~370 game units under the button are empty.
- The page and the start-screen link are outside the Unity canvas and outside C#. The account deletion fix is game code; it follows `Docs/architecture.md` by staying in the classes that already own the flow (no new service, no installer change).
- **Delete account today** (`LogInView.cs:131-134` → `LogInModel.OnDeleteClick` → `LogInController.DeleteAccountAsync`, `LogInController.cs:714-729`): only `AuthenticationService.Instance.DeleteAccountAsync()` inside a try/catch that shows `ResponseType.Error`; on success the SDK signs out and the game reboots. Local PlayerPrefs data of the deleted player stays until another player's data is loaded on that device (`ProfileService.cs:70-75`).
- The existing hook pattern for the guest upgrade: `LogInController.BeforeAccountSwitch` (`Func<Task>`) and `AccountSwitchFailed` (`Action`) properties (`LogInController.cs:28`), set by `ProfileService` through `AuthorizationService.SetGuestUpgradeHandlers` (`AuthorizationService.cs:35-39`, `ProfileService.cs:40`). `ProfileService` owns both data providers (`ProfileService.cs:38-39`).
- Cloud Save 3.4.0 has `CloudSaveService.Instance.Data.Player.DeleteAllAsync()` (all keys of the signed-in player, default access class, current environment; `Unity.Services.CloudSave.api:136`). `PrefsDataProvider.Clear()` and `DeletePendingGuestData()` already exist (`PrefsDataProvider.cs:77-107`).
- There is no automated test setup: no test assemblies or `.asmdef` files for project code (all of it is in `Assembly-CSharp`, which a test `.asmdef` cannot reference), `Assets/Project/Scripts/Tests/Tests.cs` is a runtime smoke helper, not NUnit, and `UnityCloudDataProvider` calls the static `CloudSaveService.Instance` (no seam to fake). `com.unity.test-framework` 1.6.0 is installed but unused.

## Goals / Non-Goals

**Goals:**
- One static file in the template, deployed by the existing build + deploy flow, no new tooling.
- Policy text that is true for the code as of this change, with a list (the data inventory below) that a later change can diff against.

**Non-Goals:**
- A general static-pages system (a site generator, a shared stylesheet for sub-pages, a footer component).
- Making the policy page part of the PWA (it is not precached, not in the manifest).
- Translating the page.

## Decisions

1. **Static `privacy/index.html` in the template, not a separate Pages project or a `_redirects` rule.** It ships with every build, so dev/staging/production always have it and a rollback rolls the policy back together with the game. Alternatives: a second Pages project or a Notion/Google Doc link — another place to deploy and an off-domain URL (Google wants the policy on an authorized domain, `kruchaang.win`); a `_redirects` rule to an external page — same problem; a page generated by a build post-processor — more code than a file Unity already copies.

2. **URL `/privacy/` (folder + `index.html`), with `/privacy` handled by Pages' own redirect.** This is exactly how `google-auth/` works. Alternative: a root file `privacy.html` (Pages would serve it at `/privacy`) — it would sit next to the game's `index.html` in the template root and break the pattern of `google-auth/`; the folder form also gives the issue's URL `https://kruchaang.win/privacy/` literally. No `_redirects` entry is added: Pages' trailing-slash redirect already covers `/privacy` and `/privacy/index.html` (verified with `wrangler pages dev` and on the staging deploy, tasks 2.3, 5.2 and 6.1).

3. **Self-contained, mobile-first page.** One HTML file with a `<style>` block, no JavaScript, the page's own markup loads nothing from other hosts (the only exception is the Cloudflare Web Analytics beacon that Cloudflare injects where Web Analytics is enabled, which the policy names), system font stack (`system-ui, -apple-system, "Segoe UI", Roboto, sans-serif`), no web fonts (the template's woff2 files are tiny subsets for the logo and `Play` only, they lack the Latin text). `<meta name="viewport" content="width=device-width, initial-scale=1">`, `lang="en"`, body 16–17 px, line-height ~1.6, content column `max-width: 45em; margin: 0 auto; padding: 24px 16px` (wider padding from ~600 px), headings `h1`/`h2`, links underlined with ≥ 44 px tap height for the "Back to KruChaang" link. Colors from `DesignTheme` as already used in `style.css`: background Rice paper `#FBF6EC`, text Ink `#1D2140`, secondary Ink 2 `#4A4F6E`, links Royal indigo `#2F3C9E`, headings or a thin rule in Temple gold `#D99A1E`. Favicon: `../TemplateData/favicon.ico`. `<title>KruChaang · Privacy Policy</title>` and a `meta description`. No `noindex` (unlike `google-auth/`). Light theme only, like the game page.

4. **No template syntax in the page.** Unity's template preprocessor runs over the template's text files: the page must not contain `{{{`, `}}}`, `<<<`, `>>>` or lines that start with `#if`, `#else`, `#endif`. The check is that the built file is byte-identical to the template file (task 5.1). Hard-coding "KruChaang" instead of `{{{ PRODUCT_NAME }}}` is intended: the product name in Player Settings is `Chang`.

5. **Owner facts given by Roman, no placeholders.** Operator: Roman Kolychev, a private individual, Thailand. Contact: `demozbox@gmail.com` (Roman's choice to publish it), as a `mailto:` link. Children: not directed at children under 13; no kids / Families audience. Effective date: the date the page is written, in the form "4 December 2026"; it changes whenever the policy text changes. A task greps the page for `<`-style placeholders and `&lt;` before any deploy.

6. **Start screen link: yes, in `index.html`.** A small `<a id="unity-privacy" href="privacy/">Privacy policy</a>` inside `#unity-loading-bar`, placed from the bottom in game units (e.g. `bottom: calc(var(--u) * 60)`, centered), system font, Ink 2, underlined, `min-height: 44px`, `display:inline-flex; align-items:center`, focus outline like `#unity-play`. It is hidden when loading starts (`.unity-loading #unity-privacy { display: none }`), so it never sits over the progress bar or the game. Relative `href` keeps the host (dev/staging/prod). It is an ordinary link: no JavaScript, no `Build/*` request. Why: Google's Branding review expects the home page (`https://kruchaang.win/`) to link to the privacy policy, and it is the only visible place on the site outside the Unity canvas. Alternative: an in-game link on the login screen — out of scope (Penpot design, submodule `LogInView`, localization rows via Google Sheets); listed as a follow-up. An installed PWA autostarts and never shows the start screen; that is acceptable (the in-game link follow-up would cover it).

7. **Processors named: Unity Technologies, Google, Cloudflare.** These are the only third parties the code talks to (inventory below). The policy links to each one's privacy policy instead of restating them.

8. **Deletion section anchored `#delete`.** Google Play asks for a web URL where users can request account deletion; `https://kruchaang.win/privacy/#delete` serves that without a second page.

9. **Delete account deletes the data, in the code that owns the flow.** Task 1.1 first finds out whether Unity's `DeleteAccountAsync` removes Cloud Save data. Then:
   - `LogInController` (submodule) gets two properties in the style of `BeforeAccountSwitch` / `AccountSwitchFailed`: `Func<Task> BeforeAccountDelete` and `Action AccountDeleted`. `DeleteAccountAsync` awaits `BeforeAccountDelete` (when set) inside its existing `try`, before `AuthenticationService.Instance.DeleteAccountAsync()`, and calls `AccountDeleted` after it succeeds. An exception from the hook lands in the existing `catch` → the existing error message, and the account is not deleted.
   - `AuthorizationService` sets them, next to `SetGuestUpgradeHandlers` (one more setter or two more parameters, whichever reads simpler).
   - `ProfileService` registers: `BeforeAccountDelete` = `UnityCloudDataProvider.EraseAllAsync(ct)` (Decision 10; first round: `DeleteAllAsync`); `AccountDeleted` = `_prefsDataProvider.Clear()` + `_prefsDataProvider.DeletePendingGuestData()`.
   - **Outcome A, Unity keeps Cloud Save data**: all of the above.
   - **Outcome B, Unity deletes Cloud Save data with the account**: no `BeforeAccountDelete` and no `DeleteAllAsync`; only `AccountDeleted` for the local copy. The source (doc link or the dev test) is written into `Docs/save-and-auth.md`.
   - Order: cloud first, then the account (Cloud Save needs the signed-in player; after the account is gone its data can't be reached from the game), local copy last (so a failure before the account is deleted leaves the device copy that the cloud restores anyway).
   - `Player.DeleteAllAsync()` instead of deleting the known keys one by one: it also catches keys of older builds and future keys, in one request.
   - Alternatives: `LogInController` calling Cloud Save itself — the generic login submodule would depend on the Cloud Save package and the game's data; a constructor parameter — `ProjectInstaller.BindLogin` builds `LogInController` before `ProfileService` exists; an event on `LogInModel` — the model holds view events, the controller already has the hook properties.
   - Other environments: `DeleteAllAsync` works in the current environment only. Production players have data only in `production`; testers' data in `dev`/`staging` stays (out of scope, Dashboard).
   - Tests: no automated test — the project has no test assemblies, project code is in `Assembly-CSharp` (a test `.asmdef` can't reference it) and the Cloud Save call is static. Adding a test assembly plus interfaces only for this would be a larger change than the fix. Verification is a scripted manual check in the Editor on `dev` and on the WebGL dev deploy (tasks 3.x, 7.x).

10. **Overwrite with empty data first, then try to delete (Roman's decision).** Task 1.1 found Outcome A: Unity keeps Cloud Save data after `DeleteAccountAsync`. So that no content can survive a failed or partial delete, `UnityCloudDataProvider.DeleteAllAsync` is replaced by `EraseAllAsync(ct)`; nothing changes in the submodule (the hook is the same `Func<Task>`).
   - **Which keys: every key the player has**, from `CloudSaveService.Instance.Data.Player.ListAllKeysAsync()` (one request, through `RequestAsync`). Not the known list from `DataProviderConstants`: the list misses keys of older builds or of a future build, and writing all `1 + 2 × Languages` known keys would also create keys the player never had. Listing guarantees that every key with content is overwritten.
   - **What "empty" is, per key** — a value the game's loaders read as a fresh state (`Extract` / `LoadDataAsync` deserialize with Newtonsoft into the type):
     - `ProfileData` → `new ProfileData()`: no name, gender `No`, default mascot, default languages, `UtcTime = now`;
     - `{Language}_VocabularyProgressData` → `new ProgressData<VocabularyQuestLog>()`, `{Language}_SentencesProgressData` → `new ProgressData<SentenceQuestLog>()` (for every value of `Languages`): an empty log, `UtcTime = now`;
     - any other key → an empty JSON object (`new Dictionary<string, object>()`): no content, and no current loader reads it.
     - Why fresh objects and not `{}` / `null` for the known keys: `{}` deserializes through the `[JsonConstructor]` with `UtcTime = DateTime.MinValue`, so on a later load the older local copy would win `SelectNewer` (`ProfileService.cs:84-95`) and be pushed back to the cloud; Cloud Save rejects `null` values. The fresh objects have `UtcTime = now`, so if the player stays signed in after a failure, the empty cloud data wins over the local copy and the game shows an empty profile.
   - **Order**: list keys → overwrite them (in parts of `MaxItemsPerSave` = 20 like `SaveAllAsync`; reuse its loop) → try `Player.DeleteAllAsync()` → (hook returns) `DeleteAccountAsync()` → `AccountDeleted` (local clear). No keys listed → skip the overwrite and the delete.
   - **Failures**:
     - listing or overwriting fails → `EraseAllAsync` throws → the existing `catch` in `LogInController` shows the error; the account is not deleted and the local copy stays. A multi-part overwrite may have emptied some keys already; that is accepted (the player confirmed the deletion, a retry finishes it).
     - overwrite done, `DeleteAllAsync` fails → **continue**: log a warning (`EraseAllAsync: the keys are empty but were not deleted: …`) and return normally, so the account is deleted. Only empty values stay in Cloud Save under a player id that no longer exists (Roman's "try to delete"). Cancellation (`OperationCanceledException`) is not swallowed.
     - account deletion fails → the error, the player stays signed in, with empty cloud data; a retry repeats the whole sequence. Nothing old may be written back and the screens must show the empty state — Decision 11.

11. **Reset in memory and locally as soon as the overwrite succeeded; reload the game when the account view closes (Roman's decision, review round 2).** Without it, after `EraseAllAsync` succeeds and `DeleteAccountAsync` fails, `_playerProfile` still holds the old profile and progress; the next `SaveProgressAsync` / `SaveProfileDataAsync` writes it back to Cloud Save with `UtcTime = now`.
   - **Reset** — `ProfileService` gets a private `ResetPlayerData()`, run in the `BeforeAccountDelete` lambda right after `await EraseAllAsync(...)` returns (so also when the key delete only warned, and when there were no keys): `_playerProfile.ProfileData = new ProfileData { NativeLanguage = _languagesConfig.GetDeviceLanguage(Application.systemLanguage) }` with `SetPlayerId(_unityCloudDataProvider.PlayerId)` (the same default as `LoadStoredData`, `ProfileService.cs:84-86`); `VocabularyProgressDict` / `SentencesProgressDict` cleared and the entry for the profile's `LearnLanguage` set to `new ProgressData<…>()` (as `LoadStoredData` does, `:97-99`, so `PlayerProfile.VocabularyProgress` keeps working); `_isVocabularyChanged = _isSentencesChanged = false`; `_prefsDataProvider.Clear()` + `DeletePendingGuestData()`. After that any save writes only empty data. If `EraseAllAsync` throws (listing or overwrite failed), no reset: the old data stays in memory, locally and (except for an already emptied part) in the cloud, so the game works on as before.
   - **Screens** — the screens are built from the loaded data on the way into the lobby: the Reboot scene → authorization → `LobbyState.EnterAsync` → `ProfileService.LoadStoredData` (`Game/FSM/GameFSMStates/LobbyState.cs:59`), the same path used after a log out, a lost session (`AuthorizationService.RequestAuthentication` → `Game.OnAuthenticationRequired` → `LoadRebootScene`) and a guest account switch. That path is reused: when the account view closes after a deletion whose cloud data was erased but whose account still exists, `AuthorizationService` calls `RequestAuthentication()`; the reboot signs the player in silently and loads the empty cloud data (its `UtcTime` is newer and the local copy is gone), so every screen shows the empty profile and progress.
   - **Where** — `AuthorizationService` only, no submodule change: `SetAccountDeleteHandlers` wraps the hook (`_logInController.BeforeAccountDelete = async () => { await beforeAccountDelete(); _isPlayerDataErased = true; }`), and `OnLogOutClicked` awaits `LogOutAsync()` (which completes when the account view closes, `LogInController.cs:127-157`) and then, if `_isPlayerDataErased` and `AuthenticationService.Instance.IsSignedIn`, clears the flag and calls `RequestAuthentication()`. After a successful deletion the SDK has signed out, so the existing `OnLoggedOut` reboot runs and the check does nothing.
   - Why after the view closes and not at once: an immediate reboot would hide the error message of the failed deletion; the player would not know the account still exists.
   - Alternatives: an `AccountDeleteFailed` callback in the submodule — one more submodule change, and it still could not wait for the view to close; refreshing each screen controller — no existing "refresh" entry point, more code than the reboot.
   - Logs (for the manual check): `EraseAllAsync: <n> keys overwritten with empty data: <keys>`, then `EraseAllAsync: all player keys deleted.` or the warning.
   - Alternatives: overwrite only and never delete — leaves empty keys for every deleted player; delete only (first round) — a failed delete leaves full content; `SaveAllAsync(new StoredPlayerData …)` for the overwrite — it writes only known keys and creates missing ones.

### Docs pages that change

- `Docs/build-and-deploy.md`: WebGL build → template changes list gets the privacy page and the start-screen link; a short "Privacy policy page" subsection (where the file is, served URL, no template syntax, update the effective date when the text changes, placeholders must be filled before production).
- `Docs/save-and-auth.md`: Google → Owner setup step 1 gets "Application privacy policy link: `https://kruchaang.win/privacy/`, home page `https://kruchaang.win/`"; Authentication gets an "Account deletion" paragraph (where the button is, the order list keys → overwrite with empty data → try to delete the keys → account → local, what happens on failure, current environment only, the task 1.1 source); a one-line rule under External providers that a new provider (Apple #127, Telegram #128) updates the policy's data and processors sections.
- `Assets/DMZ.Legacy.LoginScreen/README.md` (submodule), only if it lists the controller's hooks: add the two new ones.

## Data inventory

What the game and the site collect, as found in the code on branch `DeMoZ/privacy-policy-page` (from `main` 4636d177). This is the basis for the policy text.

### Unity Authentication (Unity Technologies) — accounts

- Unity Services are initialized with the environment name (`dev` / `staging` / `production`) — `Assets/DMZ.Legacy.LoginScreen/LogInController.cs:169-182`. Accounts are shared by all environments; saved data is per environment (`Docs/build-and-deploy.md` → Unity Cloud terms).
- **Guest (anonymous)**: created automatically on first start with `SignInAnonymouslyAsync` (`LogInController.cs:226`, `:246`). Unity assigns a **player id**; the game shows it in the profile (`Game/MainTabs/ProfileScreen/ProfileController.cs:242` → `ProfileView.SetUserId`).
- **Username + password** (optional): `SignUpWithUsernamePasswordAsync` / `SignInWithUsernamePasswordAsync` / `AddUsernamePasswordAsync` (`LogInController.cs:380-396`, `:472`). The password is sent to Unity only; the game does not store it.
- **Google** (optional, WebGL and Android): the game gets a Google **ID token** and passes it to `SignInWithGoogleAsync` / `LinkWithGoogleAsync` (`Assets/Project/Scripts/Services/Auth/GoogleSignInProvider.cs:53-61`). The game does not read, show or store the email or name from the token. The ID token (a JWT from Google) contains the Google account id (`sub`) and, for the requested scopes, email, email-verified flag, name and picture URL; Unity Authentication verifies it and links the Google identity to the player.
- **Player info** request (`GetPlayerInfoAsync`, `LogInController.cs:672`): only to tell a guest from a full account (username / identities).
- **Session on the device**: the Unity SDK keeps the session token, player id and player name in PlayerPrefs (package `com.unity.services.authentication` 3.6.0, `Runtime/Models/Components/SessionTokenComponent.cs`, `PlayerIdComponent.cs`, `PlayerNameComponent.cs` — keys `session_token`, `player_id`, `player_name`); silent sign-in uses it (`LogInController.cs:213-231`).
- **Account deletion exists in the game**: account card → **Delete account** → confirm (`Assets/DMZ.Legacy.LoginScreen/LogInView.cs:131-134`) → `AuthenticationService.Instance.DeleteAccountAsync()` (`LogInController.cs:714-729`). `Docs/save-and-auth.md:43` lists it. A guest's own anonymous account is left behind after the guest switches to another account (`Docs/save-and-auth.md:78`). Whether Unity also deletes the player's **Cloud Save** data on `DeleteAccountAsync` is checked in task 1.1; either way this change makes Delete account remove the cloud progress and the local copy (Decision 9).

### Unity Cloud Save (Unity Technologies) — progress and profile

`Assets/Project/Scripts/Services/SaveLoad/UnityCloudDataProvider.cs:54-211` (`CloudSaveService.Instance.Data.Player` load/save), keys from `DataProviderConstants.cs:5-12`:

- `ProfileData` (`Assets/Project/Scripts/Profile/ProfileData.cs:9-53`): `Name` (display name the player types, `ProfileController.cs:109`), `Gender` (`No` / `Female` / `Male`, optional, `ProfileController.cs:159`; used to pick the gendered forms of Thai phrases, `Game/FSM/GameFSMStates/PagesState.cs:268`), `Mascot` (look options), `LearnLanguage`, `NativeLanguage` (default from the device language, `Services/ProfileService.cs:78`, `LanguagesConfig.cs:37`), `UnityCloudSavePlayerId`, `UtcTime`, `IsInitialized`.
- `{Language}_VocabularyProgressData`, `{Language}_SentencesProgressData` (`ProgressData.cs`, `VocabularyQuestLog.cs`, `SentenceQuestLog.cs`, `LogUnit.cs`): per word/sentence key the answer log (time + correct/wrong), mark, success sequence, last time; the list scroll position.

### Device storage

- **PlayerPrefs** (`Services/SaveLoad/PrefsDataProvider.cs`): the same keys as Cloud Save, plus `PendingGuestData` during a guest switch (`PrefsDataProvider.cs:90-107`, `Docs/save-and-auth.md:62-66`). Local data of another player id is wiped on load (`ProfileService.cs:70-75`). On WebGL, Unity PlayerPrefs live in the browser's IndexedDB; on Android in the app's private storage.
- **Unity Services Core** installation id in PlayerPrefs (`UnityInstallationId`, package `com.unity.services.core` 1.16.0 `Runtime/Device/InstallationId.cs:9,79-85`), sent with Unity service requests.
- **Browser Cache Storage**: the Service Worker's per-build cache (`ServiceWorker.js`) and Unity's data cache (`webGLDataCaching: 1`, `ProjectSettings/ProjectSettings.asset:802`): game files only.
- **sessionStorage**: `chang-started` and the version-reload key (`Assets/WebGLTemplates/ChangPWA/index.html:83-87`, `:201`, `:210`): flags, no personal data.
- **Cookies**: none set by the game or the page. Cloudflare may set its own security cookies; Cloudflare Access sets its sign-in cookie on `dev.`/`staging.` only.
- No `localStorage`, `document.cookie`, geolocation, camera, microphone or speech APIs anywhere in `Assets/` (searched `.cs`, `.jslib`, `.jspre`, `.js`, `.html`).

### Content downloads — Unity Cloud Content Delivery (Unity Technologies)

- Addressables load the catalog and bundles from Unity CCD (`Assets/Project/Scripts/Game/Resources/AppEnvironment.cs:159-188`). Unity's CDN sees the IP address and request headers. No personal data in the requests.

### Google sign-in (Google)

- **WebGL**: `Assets/Plugins/WebGL/ChangGoogleSignIn.jslib:105-119` opens `https://accounts.google.com/o/oauth2/v2/auth` with `response_type=id_token`, `scope=openid email profile`, random `nonce`/`state`, `prompt=select_account`; Google redirects to `/google-auth/` (`Assets/WebGLTemplates/ChangPWA/google-auth/index.html`), which removes the token from the address and history and sends it to the game with `BroadcastChannel` / `postMessage`.
- **Android**: Credential Manager `GetSignInWithGoogleOption` (`Assets/Plugins/Android/ChangGoogleSignIn.androidlib/src/main/java/com/roman/kolychev/chang/googlesignin/GoogleSignInBridge.java:49-87`), returns only `getIdToken()`; libraries `androidx.credentials` 1.3.0, `credentials-play-services-auth` 1.3.0, `googleid` 1.1.1 (`build.gradle:25-28`). Default Sign in with Google scopes (openid, email, profile).
- Only when the player presses **Continue with Google**. Google sees the sign-in under its own policy.

### Hosting (Cloudflare)

- Cloudflare Pages serves the site and keeps request logs (IP, user agent, URL, time) under Cloudflare's policy. The template has no analytics script of its own; Cloudflare injects its Web Analytics beacon (`static.cloudflareinsights.com`) into the dev site, and Roman decided to keep it and name it in the policy (aggregate, cookie-free statistics; no tracking of individual players).
- Checked 2026-12-04 (task 1.2): `curl -s https://kruchaang.win/ | grep -c cloudflareinsights` prints `0` on prod; the beacon is injected on the dev site. Decision 2026-12-05: keep Web Analytics and say so in the policy.
- `dev.`/`staging.` only: Cloudflare Access asks testers for an email and a one-time code.

### Not present

- **Analytics, crash reporting, ads, IAP, Remote Config usage, Cloud Code**: `ProjectSettings/UnityConnectSettings.asset:7-36` — Unity Connect, Analytics, Crash Reporting, Purchasing, Ads, Performance Reporting all `m_Enabled: 0`; `enableCrashReportAPI: 0` (`ProjectSettings.asset:567`); no `com.unity.services.analytics`, Firebase, Google Analytics, ads or IAP package in `Packages/manifest.json` / `packages-lock.json`. `Docs/build-and-deploy.md` ("Analytics is disabled"). `com.unity.mobile.notifications` and Adaptive Performance are installed (via `com.unity.feature.mobile`) but unused in code.
- **Third-party CDNs in the page**: none apart from the beacon Cloudflare injects (see Hosting) — `index.html` loads only same-origin `TemplateData/*`, `Build/*`, `manifest.webmanifest`, `ServiceWorker.js`, `version.json`.

### Surprising / to verify

- **Outcome A (Unity keeps Cloud Save data)** (task 1.1): Unity's docs say "`DeleteAccountAsync()` only deletes the player's Unity Authentication account. Upon such a deletion request, you must delete all associated player data connected to the player's Unity Authentication account and other UGS services you use." (https://docs.unity.com/en-us/authentication/delete-accounts); and "This doesn't delete data that other services hold about the player, such as Cloud Save data or currency balances." (https://docs.unity.com/en-us/authentication/privacy-and-consent/overview). The game deletes the Cloud Save data itself (Decision 9).
- **Hosts contacted in a real session** (task 1.3): seen in Orca's browser on dev after the Cloudflare Access sign-in, 2026-12-05; hosts in a real dev session: dev.kruchaang.win, static.cloudflareinsights.com (Cloudflare Web Analytics beacon, see Hosting), *.client-api.unity3dusercontent.com (Unity CCD), player-auth.services.api.unity.com, cloud-save.services.api.unity.com; no Unity analytics/telemetry hosts.
- `submitAnalytics: 1` (`ProjectSettings/ProjectSettings.asset:93`): the engine's "submit hardware statistics" player setting is on. Answered by task 1.3: a WebGL session on dev contacted no Unity analytics or telemetry hosts (Android not checked). The policy covers Unity technical data either way ("technical information about your device sent to Unity by its software"); turning `submitAnalytics` off stays a possible follow-up.
- Unity Services SDKs send their own **SDK telemetry** (error and performance metrics, e.g. `com.unity.services.authentication` `Runtime/Metrics/AuthenticationMetrics.cs`), and `com.unity.services.core` ships an Apple privacy manifest (`Runtime/PrivacyInfo.xcprivacy`) declaring user id, coarse location (from IP), usage and crash data. The policy covers this as Unity processing technical data.
- `Gender` is personal data under some laws; it is optional (`No` by default). The policy says it is optional and why it is used.
- Account deletion is already in the game; Cloud Save cleanup on deletion is not confirmed (task 1.1) and the local copy is not removed. Fixed in this change (Decision 9).

## Policy text outline

Headings and content of `privacy/index.html`. Plain English, short paragraphs and lists. Owner facts as in Decision 5; no placeholders.

1. **Privacy Policy** (h1) — "KruChaang (the web game at kruchaang.win and the Android app)". Effective date: the implementation date (Decision 5). Link "Back to KruChaang" → `/`.
2. **Summary** — we collect only what the game needs to keep your account and learning progress; no ads, no advertising trackers, we do not sell or share your data for marketing.
3. **Who we are** — KruChaang is made and run by Roman Kolychev, a private individual in Thailand, who is responsible for your data. Privacy questions and requests: `demozbox@gmail.com`.
4. **What we collect**
   - *Account*: a player id created by Unity when you first open the game (guest account); if you choose, a username and password (the password goes to Unity's sign-in service, we never see or store it); if you choose **Continue with Google**, Google sends us a sign-in token with your Google account id, email address, name and profile picture (scopes `openid`, `email`, `profile`), which we pass to Unity to sign you in — the game does not show or keep your email or name.
   - *Profile you enter*: display name (it can be anything, it does not have to be your real name), gender (optional, used to show the right Thai word forms), mascot look, the language you learn and your native language (first guessed from your device language).
   - *Learning progress*: for each word and sentence, your answers (right or wrong, with the time), the score and when you last practised.
   - *Technical data*: your IP address, browser or device type, and request times, seen by our hosting (Cloudflare) and by Unity when the game, its content and its services are used; a random installation id and technical diagnostics sent by Unity's software. We do not use them to identify you.
   - *Website statistics*: Cloudflare Web Analytics — aggregate, cookie-free visit statistics (page, referrer, browser, operating system, device type, country, page-load speed); no tracking of individual players.
   - What we do not collect: no location, contacts, photos, microphone, payment data; no advertising id.
5. **How we use it** — to create and sign in to your account, save and sync your progress between devices, deliver lessons, keep the service working and secure. No advertising, profiling or sale.
6. **Who processes it** — Unity Technologies (Unity Authentication, Cloud Save, Cloud Content Delivery) — link `https://unity.com/legal/privacy-policy`; Google (only if you sign in with Google) — `https://policies.google.com/privacy`; Cloudflare (website hosting and delivery, and website statistics (Web Analytics)) — `https://www.cloudflare.com/privacypolicy/`. They may process data in other countries, including the United States, under their own safeguards.
7. **Storage on your device** — the game keeps a copy of your profile and progress and the sign-in session in the browser's storage (IndexedDB) or the app's storage, and caches game files for faster and offline start. The game sets no cookies; Cloudflare may set strictly necessary security cookies. Clearing the site data or uninstalling the app removes the local copy.
8. **How long we keep it** — account and saved progress: until you delete the account or ask us to. Local copy: until you delete the account, clear the site or app data, or another player signs in on the device. Hosting and service logs: as long as Cloudflare and Unity keep them under their policies.
9. **Delete your account** (`id="delete"`) — in the game: Profile → **Log out** → **Delete account** → confirm; this deletes your account and your saved progress on our servers and on this device, at once. You need a connection; if it fails, nothing is deleted and you can try again. For anything else — e.g. a guest account you can no longer open, data in a browser you no longer use, or if you can't open the game — email `demozbox@gmail.com` with your player id (shown in the Profile screen) if you have it, and your username or Google email if you use one; we delete the account and its saved data within 30 days and reply by email.
10. **Guest accounts** — created automatically; tied to this browser or device by a session stored there; if the data is cleared, the guest account can't be opened again. Signing in with Google or adding a name and password keeps the progress. A guest that switched to another account stays behind on Unity's side with its old data; email us its player id to delete it.
11. **Children** — KruChaang is not directed at children under 13, and we do not knowingly collect data from them. A parent or guardian who believes a child under 13 has used the game can ask us at `demozbox@gmail.com` to delete the child's account.
12. **Your rights** — you can ask for a copy, correction or deletion of your data, or object to its use, by email; you may also complain to your local data protection authority.
13. **Security** — all connections use HTTPS; passwords and sign-in tokens are handled by Unity and Google.
14. **Changes** — we post changes on this page and update the effective date; important changes are also announced in the game or on the site.

## Risks / Trade-offs

- [The policy drifts from the code when providers or services are added] → spec requirement "Policy matches the collected data" + the rule in `Docs/save-and-auth.md`; Apple (#127) and Telegram (#128) tasks must update it.
- [A placeholder or a wrong fact reaches a deploy] → no placeholders are used; task 2.1 and the build check grep for `<…>` / `&lt;`; Roman reads the page on staging (task 9.1).
- [Delete fails half-way: cloud data emptied, account deletion fails] → the existing error message, the player stays signed in to an empty account: memory and the local copy are reset right after the overwrite, and the game reloads when the account view closes, so nothing old is saved back (Decision 11); a retry deletes the account.
- [Key delete fails after the overwrite] → logged warning, the account is still deleted; empty values stay in Cloud Save for a player id that no longer exists (no personal content).
- [Offline or a Cloud Save error] → listing or the overwrite throws before the account call, the account and the local copy stay, the error is shown (spec "Failed deletion keeps the account usable"). A multi-part overwrite that fails after its first part leaves some keys already empty.
- [Rate limit] → `RequestAsync` retries up to 3 times like the other requests.
- [Guests] → the same flow works for a signed-in guest (anonymous account + its keys). Whether the account card shows **Delete account** to a guest is checked in task 3.4; if not, the policy's email route covers guests, no UI change in this change. A guest left behind after switching to another account can't be signed in to → email route.
- [Data in `dev`/`staging`] → not deleted by the game (current environment only); testers only.
- [The submodule commit is not on its `main` when the main repo is merged] → the submodule branch gets its own PR in `DeMoZ/DMZ.Legacy.LoginScreen`; Roman merges it (merge commit) before or together with the main PR, so the pointer stays reachable.
- [Google rejects the Branding review because the home page link is inside a start screen that autostarts in a PWA] → the browser home page always shows the start screen with the link; Google checks with a browser.
- [Unity template preprocessing changes the file] → no template syntax in the page; task 5.1 compares the built file to the source.
- [Legal adequacy] → this is a plain-language policy for a small free app; not legal advice. Roman decides whether a lawyer reviews it.

## Migration Plan

- Ships with the next WebGL build: local build → `--branch dev` → `--branch staging` (check on a phone) → `--branch main`. Then Roman sets the Branding link and publishes the Google app.
- Rollback: Cloudflare Pages rollback to the previous deployment (the policy disappears with it; Google keeps the app published, but the link must work again before the next review).

## Open Questions

- Whether Cloudflare Web Analytics is on for the Pages project: on (the beacon is injected on dev); Roman decided to keep it and name it in the policy ("Website statistics" item under What we collect); the Summary no longer says "no analytics".

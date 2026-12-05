# Proposal

## Why

Issue [#131](https://github.com/DeMoZ/Chang/issues/131), part of [#125](https://github.com/DeMoZ/Chang/issues/125). Google does not let the OAuth app "Chang" leave Testing (Google Auth Platform → Audience → **Publish app** is disabled) until Branding has an **Application privacy policy link**. Until then only test users can sign in with Google. Sign in with Apple (#127), Google Play and the App Store need a privacy policy URL too. Today `https://kruchaang.win/privacy` is not a page: Cloudflare Pages answers unknown paths with the game's `index.html`.

The policy has to promise that deleting the account deletes the player's data. The game's **Delete account** deletes the Unity account, but it is not confirmed that the player's Cloud Save progress goes with it, and the local copy on the device stays. That gap is closed in this change too.

## What Changes

- A static privacy policy page `privacy/index.html` in the WebGL template `Assets/WebGLTemplates/ChangPWA`, copied into every WebGL build like `google-auth/`. It is served at `https://kruchaang.win/privacy/` (and `www.`, `staging.`, `dev.`); `/privacy` redirects to `/privacy/` (Cloudflare Pages does this for a folder with `index.html`).
- The page is in English, self-contained (inline CSS, no scripts, no external fonts or requests in its own markup; the only exception is the Cloudflare Web Analytics beacon that Cloudflare injects where Web Analytics is enabled, which the policy names), mobile-first, readable at 375 px and on desktop, in the KruChaang colors, with a link back to the game.
- The policy text matches what the code really collects (see the data inventory in `design.md`): Unity Authentication (guest, username/password, Google), Unity Cloud Save keys, local storage on the device, Unity CCD content downloads, Cloudflare hosting, Cloudflare Web Analytics, Google sign-in. Operator: Roman Kolychev, a private individual in Thailand; contact `demozbox@gmail.com`; not directed at children under 13; the effective date is the implementation date. No placeholder is left in the page.
- **Delete account deletes the player's data.** If Unity's `DeleteAccountAsync` does not remove Cloud Save data (checked first), the in-game **Delete account** first overwrites every Cloud Save key the player has in the current environment with empty data, then tries to delete those keys, then deletes the account (Unity docs confirmed it keeps Cloud Save data, task 1.1); in every case the local copy of that player's data (PlayerPrefs) is removed after a successful deletion. A failure (e.g. offline) before the overwrite deletes nothing and shows the existing error. Once the overwrite succeeded, the profile and progress are also reset in memory and locally, so if the account deletion then fails nothing old is saved back, and the game reloads (the existing reboot path) when the account view closes to show the empty state. The hook lives in `LogInController` (submodule `DMZ.Legacy.LoginScreen`) the same way as the guest-upgrade hook, the data code in `ProfileService` / `UnityCloudDataProvider`; the overwrite step changes only `UnityCloudDataProvider` and `ProfileService`.
- The policy's deletion section (anchor `/privacy/#delete`, usable as Google Play's account deletion URL) describes the in-game path (Profile → Log out → Delete account removes the account and its progress) and email for anything else (e.g. a guest's leftover anonymous account).
- The web start screen (`index.html`, under **Play**) gets a small **Privacy policy** link to `privacy/`, so the site's home page links to the policy (Google's Branding checks ask for it).
- Docs: `Docs/build-and-deploy.md` (template changes, the privacy page, how to update it), `Docs/save-and-auth.md` (owner setup: the Branding privacy link; what Delete account deletes; keep the policy in step with collected data).

Out of scope:

- A link to the policy inside the Unity game (login screen, profile): it needs a Penpot design, a `LogInView` change and new localization rows in Google Sheets. Follow-up.
- Other languages of the policy (English only, like the other page texts).
- Deleting a guest's leftover anonymous account automatically after the guest switched to another account (it can't be signed in to); the policy offers deletion by email.
- Deleting the player's Cloud Save data in the other environments (`dev`, `staging`): only testers play there; Roman cleans them in the Unity Dashboard if asked.
- Terms of service, cookie banner, adding analytics of our own, a site footer for the game page.
- Apple, Telegram, store listings: they reuse the same URL later; the policy gets their sections when those providers ship (#127, #128).
- The Google Cloud Branding / Publish steps and the deploys are Roman's manual steps (listed in `tasks.md`).

## Capabilities

### New Capabilities
- `privacy-policy`: the public privacy policy page of the site — where it is served, what it must say (matching the data the game collects), how it looks on phone and desktop, and that the game page and the Service Worker never replace it.
- `player-account-deletion`: what the in-game **Delete account** removes (the account, its saved progress in the cloud, its local copy on the device) and how it behaves when it fails.

### Modified Capabilities
- `webgl-page-loading`: the start screen requirement gains a **Privacy policy** link next to the **Play** button.

## Impact

- New: `Assets/WebGLTemplates/ChangPWA/privacy/index.html` (+ Unity `.meta` files for the folder and the file).
- `Assets/WebGLTemplates/ChangPWA/index.html` — the link on the start screen; `TemplateData/style.css` — its style.
- No change to `ServiceWorker.js` or `_headers` (see `design.md`).
- Account deletion (only the parts task 1.1 shows are needed): submodule `Assets/DMZ.Legacy.LoginScreen/LogInController.cs` (a `BeforeAccountDelete` hook and the local-data cleanup after success), committed on its own branch in the submodule repo `DeMoZ/DMZ.Legacy.LoginScreen` and the submodule pointer bumped in the main repo; `Assets/Project/Scripts/Services/AuthorizationService.cs`, `ProfileService.cs`, `SaveLoad/UnityCloudDataProvider.cs`.
- `Docs/build-and-deploy.md`, `Docs/save-and-auth.md`.
- External: Google Cloud Branding gets `https://kruchaang.win/privacy/`; later Apple, Google Play Console (privacy policy and data deletion URLs).

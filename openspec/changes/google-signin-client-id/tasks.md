# Tasks

## 1. Setup

- [x] 1.1 Initialize the submodules in this worktree (`git submodule update --init`) and verify `git submodule status` shows no leading `-` for `Assets/DMZ.Legacy.LoginScreen` and `Assets/Project/Scripts/Utilities/ChangExternal`

## 2. Config value and docs

- [x] 2.1 Set `_webClientId: 461225971806-k8i5gv2rl3nn4f4nq9imqgem09j8nn5k.apps.googleusercontent.com` in `Assets/Project/Resources/GoogleSignInConfig.asset`; verify `git diff` shows exactly one changed line and no trailing whitespace
- [x] 2.2 Verify the spec's repository check: `git grep -n GOCSPX- -- Assets ProjectSettings` finds nothing, and `git grep -n -E "[0-9]{6,}-[a-z0-9]{20,}\.apps\.googleusercontent\.com" -- Assets ProjectSettings` finds only the config asset (placeholders like `xxxx.apps.googleusercontent.com` don't count)
- [x] 2.3 Update `Docs/save-and-auth.md` → Google → Owner setup: mark steps 1, 2 and 4 as done (2026-12-04; Google Cloud project "Chang", consent screen in Testing with test users, no logo), say the asset now holds the Web client ID, and that step 3 (Android client with the signing key SHA-1) is still open, so Android sign-in fails until then; verify the page renders and the section links still work

## 3. WebGL build and dev check

- [ ] 3.1 Open the project in Unity from this worktree with the WebGL build target and run **Chang/Content/Build & Release to dev**; verify the Editor console reports a new CCD release in `dev`/`WebGL` with no errors
- [ ] 3.2 Run **Chang/Build/WebGL Release**; verify the build finishes without errors and `Builds/WebGL/Chang/index.html`, `version.json` and `google-auth/index.html` exist
- [ ] 3.3 Owner deploys the build to dev (`npx wrangler pages deploy Builds/WebGL/Chang --project-name kruchaang --branch dev`, Roman's command block); verify Wrangler prints a successful deployment for branch `dev`
- [ ] 3.4 Owner checks on `dev.kruchaang.win` (after Cloudflare Access), starting signed out (new private window, or signed out) and opening a new tab or reloading after the deploy (no version bump, so an open tab is not auto-reloaded): the Google button is on the login screen and in the guest card of the profile; signing in with the test Google account closes the popup and the profile shows the Google account; closing the popup without picking an account leaves the game as it was; a Google account that is not a test user gets Google's block page and the game is not signed in. Record the result (and any popup or console error) in the PR

## Workflow follow-up

- Android: create the Android OAuth client (package `com.roman.kolychev.Chang`, SHA-1 of the signing key from `ChangExternal/AndroidKeystore`) and check sign-in on a dev APK, in a separate change.
- Promote to staging with the normal release flow and repeat the check on `staging.kruchaang.win`.
- Before a build with this asset is promoted to production: the owner publishes the consent screen (Google Auth Platform → Audience → Publish app); otherwise non-test players get Google's "access blocked" page.
- Owner rotates or deletes the old OAuth client of the same Google Cloud project and removes `ChangExternal/Depricated/gcloud_client_secret.json` in the private `ChangExternal` submodule (not shipped; outside this change).
- Archive the change after the dev check passes and the PR is reviewed.

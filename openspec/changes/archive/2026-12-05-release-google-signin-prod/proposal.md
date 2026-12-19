# Proposal

## Why

`main` (8ae9c1a5) now has Sign in with Google with the real Web client ID (PR #140, part of #125/#126) and the privacy policy page (#131), and both were checked on `dev.kruchaang.win`. Players see neither until the same build is promoted to staging and production. The Google consent screen is published (In production) and its Branding page links to `https://kruchaang.win/privacy/`, so production must serve that page and a working Google sign-in.

## What Changes

- Release the current `main` with the documented release flow (`Docs/build-and-deploy.md` → Release flow): CCD content Build & Release to `dev`, **Chang/Build/WebGL Release** from this worktree, deploy to `dev`, promote the CCD release `dev` → `staging` and deploy the same build folder to `staging`, then, after Roman's explicit OK, promote `staging` → `production` (badge `live`) and deploy the same folder to production (`--branch main`).
- Increment the version (`bundleVersion`) from `0.1.1` to `0.1.2` (Roman's decision, 2026-12-05) and commit the one-line `ProjectSettings/ProjectSettings.asset` change and the version mentioned in `Docs/build-and-deploy.md` on this branch.
- The agent runs the Unity Editor and the release menu items itself through the `unity` CLI; the Cloudflare deploys stay Roman's own commands.
- Before production, wait for the fix of #136 (the Account card's X button does nothing; separate change on `DeMoZ/fix-account-card-close`, merged into `main` by Roman), merge `main` into this branch, rebuild the client (version stays `0.1.2`), and repeat the dev and staging deploys and checks (Roman's condition for the production OK, 2026-12-05).
- Check every deployed environment in Orca's browser: the build date on the login screen is this build's, the Google button is on the login screen and in the guest card, a Google sign-in completes, and the privacy policy link and page work.
- Close the open production check of the archived #131 change (task 9.2: `/privacy/` on `kruchaang.win` and `www.kruchaang.win`) and the unrecorded "a Google account that is not a test user can sign in on `kruchaang.win`".
- No code changes.

## Out of scope

- Android and iOS releases (Android content promotion, APKs, the Android OAuth client).
- Fixing #136 itself (done in its own change and branch; this release only merges it from `main` and checks it) and #135 (no error text on a failed account deletion; Roman accepted shipping it as is).
- Any change to Google Cloud, Unity Dashboard or Cloudflare settings, unless a check fails and Roman decides to change them.
- Unity Play publishing.

## Capabilities

### New Capabilities
- `build-info`: the game shows which build it is (version and build date) and every hosted environment serves exactly the build that was checked in the environment before it.

### Modified Capabilities
- `google-sign-in`: the requirement "Google sign-in on the web game" gets acceptance scenarios on `staging.kruchaang.win` and on production (`kruchaang.win`, `www.kruchaang.win`); today it has scenarios only for dev.

## Impact

- Code: none. `ProjectSettings/ProjectSettings.asset` (`bundleVersion` 0.1.1 → 0.1.2, one line).
- Docs: `Docs/build-and-deploy.md` (the current version in Project settings; anything in Release flow that turns out wrong or missing during the release).
- External: Unity Cloud CCD (new `dev`/`WebGL` release, promotions to `staging` and `production` with the `live` badge), Cloudflare Pages project `kruchaang` (deploys of branches `dev`, `staging`, `main`). Production `kruchaang.win` is public: players get the new build and Google sign-in.
- Rollback: CCD `live` badge back to the previous production release, Cloudflare Pages → kruchaang → Deployments → Rollback.

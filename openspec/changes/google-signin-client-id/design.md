# Design

## Context

- `GoogleSignInConfig` (`Assets/Project/Scripts/Services/Auth/GoogleSignInConfig.cs`) is loaded from `Resources/GoogleSignInConfig`; `GoogleSignInProvider.IsSupported` is `IsPlatformSupported && WebClientId` is not empty, and the UI hides the Google buttons when it is false. Today `_webClientId` is empty.
- WebGL takes the ID token through a popup (`ChangGoogleSignIn.jslib`) that returns to `<origin>/google-auth/`. Google accepts it only for the registered JavaScript origins and redirect URIs: `kruchaang.win`, `www`, `staging`, `dev` (all done by the owner). `localhost` is not registered.
- Unity Authentication verifies the ID token against the Google identity provider set in Unity Dashboard with the same Web client ID (done). Player accounts are shared by all Unity environments, so one provider setting covers dev, staging and production.
- The consent screen was published on 2026-12-05 (In production): any Google account can sign in.
- Another change (#131, privacy policy page) was merged to `main` and deployed to dev after this change's first dev deploy, replacing it; this branch merges `main` and the dev build and deploy are repeated from the merged branch, so dev carries both changes.
- `dev.kruchaang.win` is behind Cloudflare Access; the `google-auth/` redirect lands on the same host, so the tester's Access session covers it.
- The submodules `Assets/DMZ.Legacy.LoginScreen` and `Assets/Project/Scripts/Utilities/ChangExternal` must be initialized (`git submodule update --init`, task 1.1) before the project opens or builds.

## Goals / Non-Goals

**Goals:**
- Google buttons on and working on the WebGL build at `dev.kruchaang.win`.

**Non-Goals:**
- Any code change in the auth flow, UI or WebGL template.
- A local WebGL run of the sign-in (see Decisions).

## Decisions

- **Edit the serialized field as text**, `_webClientId: 461225971806-….apps.googleusercontent.com` in the `.asset` file, instead of through the Inspector. The result is the same one-line YAML diff and needs no Editor. Alternative (Inspector) is fine too if the Editor is open; the diff must stay one line.
- **One Web client ID for every environment and platform.** Android asks Credential Manager for an ID token for the Web client ID (the Android client is only registered in Google Cloud), and Unity Authentication has one Google provider. Separate clients per environment would need separate Unity providers, which Unity does not support per environment.
- **Check on dev, not locally.** A local WebGL run cannot test the sign-in: `localhost` is not an authorized origin, and the build is Brotli without decompression fallback, so a plain local server can't serve it. The local step is only "the build succeeds"; the real check is on `dev.kruchaang.win`. The project rule's staging check is left to the normal promotion (dev → staging) after this change.
- **Release flow from `Docs/build-and-deploy.md`**: Chang/Content/Build & Release to dev with the WebGL target (a fresh worktree has no content build, and the player build takes the catalog name from it), then Chang/Build/WebGL Release, then `npx wrangler pages deploy Builds/WebGL/Chang --project-name kruchaang --branch dev` run by the owner. No version bump: the version has stayed 0.1.1 across dev deploys; a reload picks up the new network-first page.
- **Android is accepted as "buttons visible, sign-in fails"** until the Android OAuth client exists. There are no Android players yet (dev APKs only), and gating Android in code would be removed again in the follow-up.

## Risks / Trade-offs

- [Origin or redirect URI typo in Google Cloud] → `redirect_uri_mismatch` in the popup. Mitigation: compare with `Docs/save-and-auth.md` → Owner setup step 2; the popup's error names the URI.
- [Unity provider client ID differs] → the popup succeeds but `SignInWithGoogleAsync` fails (invalid token audience). Mitigation: compare Unity Dashboard → Player Authentication → Google with the asset value; the browser console shows the Unity Authentication error.
- [Another session deploys its own build to dev before the check] → dev no longer has the client ID (it happened once, see Context). Mitigation: check the build date shown in the game (`date:` at the bottom of the login screen) against this branch's build before the check.
- [The private `ChangExternal` submodule holds an old Google OAuth client secret file of the same Google Cloud project (`ChangExternal/Depricated/gcloud_client_secret.json`), not shipped: not under Resources, only a commented-out reference] → Mitigation: the owner rotates or deletes that OAuth client and removes the file in `ChangExternal`, outside this change.
- [A dev Android APK built after this change shows Google buttons that fail] → accepted, see Decisions; fixed by the Android follow-up.

## Migration Plan

Rollback: clear `_webClientId` again (buttons hidden), rebuild and redeploy dev; or Cloudflare → kruchaang → Deployments → Rollback for the dev branch.

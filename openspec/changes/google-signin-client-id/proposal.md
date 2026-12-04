# Proposal

## Why

Sign in with Google for WebGL and Android shipped in #126 (part of #125), but `GoogleSignInConfig.asset` still has an empty Web client ID, so the game hides every Google button. The owner has now created the Google Cloud OAuth client "KruChaang Web" and enabled the Google identity provider in Unity Authentication with the same client ID, so the game can turn Google sign-in on.

## What Changes

- Set `_webClientId` in `Assets/Project/Resources/GoogleSignInConfig.asset` to the public Web client ID `461225971806-k8i5gv2rl3nn4f4nq9imqgem09j8nn5k.apps.googleusercontent.com`. No code changes.
- Check it end to end on dev: content Build & Release to dev, WebGL Release build, deploy to `dev.kruchaang.win` (the owner runs the deploy), sign in with Google as a test user of the Google consent screen.
- Update `Docs/save-and-auth.md` (section Google → Owner setup) with what is already set up and what is still open.

## Out of scope

- **Android check**: the Android OAuth client (package name + SHA-1 of the signing key) is not created yet; Android sign-in stays a follow-up. Android builds made after this change show the Google buttons, but sign-in fails until that client exists.
- Staging and production: they get the setting with the normal release flow (promotion of the same build), not in this change.
- Publishing the consent screen (leaving Testing): required before a build with this asset is promoted to production (see design Risks), but done by the owner outside this change. A logo and Google verification are not needed.
- Apple and Telegram sign-in (#125 sub-tasks), iOS.
- Version bump (`bundleVersion`): not needed for a dev check.

## Capabilities

### New Capabilities
- `google-sign-in`: when players can sign in with Google, and which client configuration the game ships with (public client ID only).

### Modified Capabilities
<!-- none -->

## Impact

- Asset: `Assets/Project/Resources/GoogleSignInConfig.asset` (one serialized field).
- Docs: `Docs/save-and-auth.md`.
- Runtime: on WebGL (every environment) and Android, `GoogleSignInProvider.IsSupported` becomes true, so the login screen and the guest card in the profile show the Google buttons.
- External (already done by the owner, outside the repo): Google Cloud project "Chang", OAuth client "KruChaang Web", Unity Dashboard → Player Authentication → Google.

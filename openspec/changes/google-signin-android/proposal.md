# Proposal

## Why

Sign in with Google works on the web game since #140, but on Android (#125, Google sub-task #126) it has never been built or tried: the Credential Manager plugin exists, but Google rejects every request until the Google Cloud project "Chang" has an **Android OAuth client** for the package `com.roman.kolychev.Chang` and the SHA-1 of the key that signs the APK. Android builds made since #140 show the Google buttons, and they fail.

## What Changes

- The owner creates the Android OAuth client in Google Cloud for the key that signs the dev APK (`developer.keystore`, alias `dev`), with the SHA-1 read from the built APK.
- Build the Android content and the dev APK from this branch, install it on a real device and run the device test matrix: sign in from the login screen (new and existing player), link from the guest card, switch and merge from the guest card, cancel the account picker, and the error when the signing key has no Android client yet.
- No code change is planned: the plugin, the C# bridge and the provider were read and are complete (see design.md). A defect that the first Gradle build or the device check exposes is fixed in this change (the plan is updated first).
- Docs: `Docs/save-and-auth.md` → Google → Owner setup step 3 gets what was done and the state/date; `Docs/build-and-deploy.md` → Android and Editor says how the APK is signed (custom keystore, passwords typed in the Editor each session) and how to read the SHA-1 from an APK.

## Out of scope

- Google Play: store build (AAB), Play App Signing key and its Android client, upload key. The doc keeps the note that each signing key needs its own client.
- Staging and production APKs: they are signed with the same key, so the same client covers them; they are checked with the normal Android release flow, not in this change.
- A client for the local Android debug key (`~/.android/debug.keystore`): no build uses it while the project's custom keystore is on.
- Saving the keystore passwords for batch or CI builds (there is no CI; the APK is built in the Editor).
- iOS, Apple (#127) and Telegram (#128) sign-in; WebGL (done in #140).
- `Localization/*.csv` and any UI text change: the generic error status ("Some Error") stays as it is.

## Capabilities

### New Capabilities
<!-- none -->

### Modified Capabilities
- `google-sign-in`: adds a requirement for Google sign-in on Android (login screen, guest card, cancel, error when the signing key is not registered).

## Impact

- Code: none planned (`Assets/Plugins/Android/ChangGoogleSignIn.androidlib`, `Assets/Project/Scripts/Services/Auth/` were reviewed).
- Docs: `Docs/save-and-auth.md`, `Docs/build-and-deploy.md`.
- CCD: a new Android content release in the `dev` environment (Build & Release with the Android target); `staging` and `production` are untouched.
- External (owner, outside the repo): Google Cloud project "Chang" → Google Auth Platform → Clients → a new Android client. The Web client and the Unity Dashboard Google provider stay as they are.
- `ProjectSettings/` must stay unchanged: the keystore passwords are typed in the Editor and are not saved to disk.

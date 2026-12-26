# Proposal

## Why

Sign in with Google works on the web game since #140, but on Android (#125, Google sub-task #126) it has never been built or tried: the Credential Manager plugin exists, but Google rejects every request until the Google Cloud project "Chang" has an **Android OAuth client** for the package `com.roman.kolychev.Chang` and the SHA-1 of the key that signs the APK. Android builds made since #140 show the Google buttons, and they fail.

On 2026-12-05 the owner found that the password of the project keystore (`ChangExternal/AndroidKeystore/developer.keystore`, alias `dev`) is lost, so no APK can be signed at all. That key has signed nothing in any store, so it is replaced now, before the Android client is registered for it. To not lose the new password again and to let a build started from a terminal sign the APK without typing, the password is kept in Apple Passwords and in the macOS login Keychain, and the Android build reads it from the Keychain.

## What Changes

- **New signing key:** the owner creates a new keystore at the same path with the same alias `dev` (PKCS12, one password for the store and the key, RSA 2048, 10000 days, `CN=Roman Kolychev`), so `ProjectSettings/` stays unchanged. It is committed in the private submodule repo `DeMoZ/ChangExternal` through a PR there; Chang then pins the new submodule commit (today Chang pins `fbac2f6`, after #141).
- **Password from the Keychain:** the owner stores the password in Apple Passwords and as the login Keychain item `chang-android-keystore`. A small Editor change makes the Chang/Build/Android APK builds (from the menu or from a terminal `unity command menu`) read it from the Keychain when the keystore passwords are empty in the Editor; it is kept only in memory, never written to disk or logged. Missing item or a non-macOS Editor → a clear error and no build, unless the passwords were typed in the Editor. EditMode tests cover the parts that need no real Keychain.
- The owner creates the Android OAuth client in Google Cloud for the new key, with the SHA-1 read from an APK built with it.
- Release the Android content to `dev` (the owner runs **Chang/Content/Build & Release to dev** in the open Editor: the agent is not allowed to run it), build the dev APK from this branch, install it on a real device and run the device test matrix: sign in from the login screen (new and existing player), link from the guest card, switch and merge from the guest card, cancel the account picker, and the error when the signing key has no Android client yet.
- **Gradle fixes:** (a) the first Android build failed because `Assets/Plugins/Android/ChangGoogleSignIn.androidlib/build.gradle` hardcoded `compileSdk 35` without `buildToolsVersion`, while Unity 6000.3.12f1 ships only `build-tools/36.0.0`, so the plugin module now inherits `compileSdk` and `buildToolsVersion` from `:unityLibrary` (like Unity's `mobilenotifications.androidlib`); (b) the Android 12 device check (task 5.2) crashed with `NoClassDefFoundError` (`androidx.core.app.ComponentActivity`) because `androidx.credentials:credentials-play-services-auth:1.3.0` excludes `androidx.core:*` and `androidx.loader:*` from `play-services-auth`/`play-services-fido` and nothing else in Unity pulls `androidx.core`, so `build.gradle` now explicitly declares `androidx.core:core-ktx:1.13.1` and `androidx.loader:loader:1.1.0`. No Java/C# sign-in code change is planned unless device checks expose a defect.
- After the dev check passes, the agent builds the production APK from the same content build (the client that matches the promoted content, see the `build-info` spec), the owner promotes the Android content dev → production (**Chang/Content/Promote dev to production (live)**, his own step), and the production APK is verified with the full Google sign-in check on the phone (owner decision, 2026-12-19). Staging is out of the release flow since #154 and is not touched.
- Docs: `Docs/save-and-auth.md` → Google → Owner setup step 3 gets what was done and the state/date; `Docs/build-and-deploy.md` → Android and Editor says how the APK is signed (keystore, alias, PKCS12, password in Apple Passwords + Keychain, read automatically), how to set it up on a new Mac, what to do if the password is lost, and how to read the SHA-1 from an APK.

## Out of scope

- Google Play: store build (AAB), Play App Signing key and its Android client, upload key. The doc keeps the note that each signing key needs its own client.
- Staging APKs and staging promotion: staging is out of the release flow since #154 and is not touched. The production APK is not distributed (no store build yet), though it is checked with the full Google sign-in flow on the real phone in group 8 (owner decision, 2026-12-19).
- A client for the local Android debug key (`~/.android/debug.keystore`): no build uses it while the project's custom keystore is on.
- CI or another machine's secret store (there is no CI); Windows/Linux Editors read no secret store and use typed passwords.
- iOS, Apple (#127) and Telegram (#128) sign-in; WebGL (done in #140).
- `Localization/*.csv` and any UI text change: the generic error status ("Some Error") stays as it is.

## Capabilities

### New Capabilities
- `android-build-signing`: how Android player builds are signed (the project keystore and alias) and where the keystore password comes from (macOS Keychain, typed passwords, never on disk or in logs).

### Modified Capabilities
- `google-sign-in`: adds a requirement for Google sign-in on Android (login screen, guest card, cancel, error when the signing key is not registered).

## Impact

- Code: a new Editor class in `Assets/Project/Scripts/Editor/Build/` called by `AndroidBuild.Build`, an EditMode test in `Assets/Project/Scripts/Editor/Tests/`, and `Assets/Plugins/Android/ChangGoogleSignIn.androidlib/build.gradle` (inheriting `compileSdk` and `buildToolsVersion` from `:unityLibrary`, and adding `androidx.core:core-ktx:1.13.1` + `androidx.loader:loader:1.1.0`). Java/C# sign-in code: none planned (`Assets/Plugins/Android/ChangGoogleSignIn.androidlib`, `Assets/Project/Scripts/Services/Auth/` were reviewed).
- Submodule `Assets/Project/Scripts/Utilities/ChangExternal` (`DeMoZ/ChangExternal`): new `AndroidKeystore/developer.keystore` (its `.meta` unchanged) via a PR there, branched from `origin/main` (`fbac2f6`, the commit Chang pins since #141); Chang's submodule pointer moves to the merged commit. The earlier ChangExternal session (`changexternal-remove-old-secret`, #141) is finished; the executor only checks that `origin/main` has not moved.
- Docs: `Docs/save-and-auth.md`, `Docs/build-and-deploy.md`.
- CCD: a new Android content release in `dev` (Build & Release with the Android target; dev `live` of bucket `Android` moves to it), promoted to `production` (production `live`) after the dev check, paired with a production APK built from the same content build. The release rewrites `Assets/AddressableAssetsData/ProfileDataSourceSettings.asset` and may create `Assets/AddressableAssetsData/link.xml`: both are restored/removed, never committed.
- External (owner, outside the repo): Google Cloud project "Chang" → Google Auth Platform → Clients → a new Android client; the password in Apple Passwords and the login Keychain. The Web client and the Unity Dashboard Google provider stay as they are.
- `ProjectSettings/` must stay unchanged: same keystore path and alias; the password is set only in memory.

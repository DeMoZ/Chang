# Proposal

## Why

GitHub issue [#161](https://github.com/DeMoZ/Chang/issues/161) tracks signed Android builds for Chang: a signed APK for dev checks and a signed AAB for Google Play ([#146](https://github.com/DeMoZ/Chang/issues/146)). The APK keystore, macOS Keychain integration, and dev/production APK Google Sign-In verification were completed in archived change `2026-12-27-google-signin-android`, leaving the Google Play AAB build, 64-bit IL2CPP packaging, `AndroidBundleVersionCode` automation, updated build documentation, and issue #161 checklist sync unfinished.

Today `AndroidBuild.cs` only builds `.apk` files (`buildAppBundle = false`), `ProjectSettings.asset` still uses the Mono scripting backend (`scriptingBackend: Android: 0`, which cannot produce the 64-bit `arm64-v8a` libraries Google Play requires), `AndroidBundleVersionCode` is a static `1` with no increment command, and `Docs/build-and-deploy.md` still marks the Android store build as TODO.

## What Changes

- **Reuse existing keystore as the Google Play upload key:** AAB builds sign with the same `Assets/Project/Scripts/Utilities/ChangExternal/AndroidKeystore/developer.keystore` (alias `dev`, PKCS12) and macOS Keychain item `chang-android-keystore` as APK builds (owner decision). No new keystore or `ChangExternal` submodule change is needed; Google Play App Signing still manages a separate app signing key in Play Console.
- **Android AAB build menu command:** Add **Chang/Build/Android AAB (production)** in `AndroidBuild.cs` (callable from the Editor menu or terminal via `unity command menu`) that builds a signed release AAB (`Builds/Android/Chang-<version>-production.aab`) with `EditorUserBuildSettings.buildAppBundle = true`, `BuildOptions.None`, `AppEnvironment.Production`, native debug symbol generation (`SymbolTable` / `Zip`), and Keychain password lookup via `AndroidKeystorePassword.TryFill()`.
- **Global switch to IL2CPP (ARMv7 + ARM64):** Switch Android's scripting backend in `ProjectSettings/ProjectSettings.asset` from Mono (`0`) to IL2CPP (`1`) so both APK and AAB builds ship 64-bit `arm64-v8a` alongside `armeabi-v7a` (`AndroidTargetArchitectures: 3`) on the same runtime. Add `[UnityEngine.Scripting.Preserve]` on `GoogleAndroidSignIn.Callback` so IL2CPP managed code stripping cannot remove the `onSuccess`/`onCanceled`/`onError` callbacks invoked from Java.
- **`AndroidBundleVersionCode` increment command:** Add **Chang/Build/Increment Android Version Code** in `AndroidBuild.cs` to explicitly bump `PlayerSettings.Android.bundleVersionCode` by 1, save project settings, and log the new version code before a store release (avoiding dirtying `ProjectSettings.asset` on test or failed builds). Log the active `bundleVersionCode` on every Android build.
- **Local AAB and IL2CPP verification:** Add EditMode unit tests for the pure Android build/version-code helpers; build and locally validate the signed production AAB (`jarsigner -verify`, `keytool -printcert -jarfile`, `bundletool validate`, verify `arm64-v8a` + `armeabi-v7a` and debug symbols); and verify an IL2CPP dev APK on a real Android device (launch, lesson flow, and Google Sign-In) to confirm the Mono → IL2CPP switch introduces no stripping regressions.
- **Documentation and issue sync:** Update `Docs/build-and-deploy.md` (remove the store-build TODO; document AAB build, IL2CPP + ARM64, upload key reuse with Play App Signing, version code increment, debug symbols, and local AAB signature/structure checks) and `Docs/save-and-auth.md` (clarify upload key vs Play App Signing key). Sync the checkboxes in GitHub issue #161 (marking the completed APK/keystore/docs work and noting that Play Console setup and the Play App Signing Android OAuth client are tracked in #146).

## Out of Scope

- **Google Play Console setup and Play App Signing OAuth client:** Creating the app in Play Console, uploading the first AAB, enrolling Play App Signing, reading Google's Play App Signing certificate SHA-1, registering the second Android OAuth client in Google Cloud, and testing Google Sign-In on a Play-distributed build belong to [#146](https://github.com/DeMoZ/Chang/issues/146).
- **Separate upload keystore or `ChangExternal` PR:** Reusing `developer.keystore` (`alias dev`) was chosen over maintaining a second keystore/Keychain entry.
- **Dev or staging AAB menu items:** Google Play promotes one production AAB across Internal/Closed/Production tracks; staging remains outside the release flow (#154).
- **CI/CD pipelines or non-macOS secret stores:** Builds stay local on macOS; non-macOS Editors continue to use typed passwords in Publishing Settings.
- **Mobile build-number check (#104), iOS builds, Apple/Telegram sign-in (#127, #128), and `Localization/*.csv` edits.**

## Capabilities

### New Capabilities
- `android-store-build`: Google Play Android App Bundle (`.aab`) build command, IL2CPP 64-bit (`arm64-v8a` + `armeabi-v7a`) packaging, native debug symbol output, `AndroidBundleVersionCode` increment command, and IL2CPP JNI callback preservation for Android Google Sign-In.

### Modified Capabilities
- `android-build-signing`: Extends signing and macOS Keychain password retrieval requirements from APK-only commands to cover both APK and Google Play AAB builds signed with `developer.keystore` (alias `dev`) as the upload key.

## Impact

- **Editor build scripts & tests:** `Assets/Project/Scripts/Editor/Build/AndroidBuild.cs`, new `Assets/Project/Scripts/Editor/Tests/AndroidBuildTests.cs` (alongside existing `AndroidKeystorePasswordTests.cs`).
- **Runtime auth bridge:** `Assets/Project/Scripts/Services/Auth/GoogleAndroidSignIn.cs` (add `[UnityEngine.Scripting.Preserve]` on `Callback` and its Java-invoked methods).
- **Project settings:** `ProjectSettings/ProjectSettings.asset` (`scriptingBackend.Android: 0 → 1`). Keystore path, alias, `androidUseCustomKeystore`, and `AndroidTargetArchitectures: 3` stay unchanged.
- **Docs:** `Docs/build-and-deploy.md` (primary), `Docs/save-and-auth.md` (brief clarification on upload key vs Play App Signing key).
- **GitHub tracking:** Issue #161 checklist synced to reflect completed items from `2026-12-27-google-signin-android` and this change, with Play Console / Play App Signing OAuth client explicitly linked to #146.

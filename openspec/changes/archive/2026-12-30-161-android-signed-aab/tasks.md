# Tasks

## 1. Worktree and Android IL2CPP setup

- [x] 1.1 Initialize git submodules (`git submodule update --init`) in the worktree and verify `Assets/Project/Scripts/Utilities/ChangExternal/AndroidKeystore/developer.keystore` and `Assets/DMZ.Legacy.LoginScreen` are present on disk
- [x] 1.2 Switch Android's scripting backend to IL2CPP in `ProjectSettings/ProjectSettings.asset` (`scriptingBackend.Android: 1`) while keeping `AndroidTargetArchitectures: 3` (ARMv7 + ARM64), `AndroidKeystoreName`, `AndroidKeyaliasName`, and `androidUseCustomKeystore: 1` unchanged, and verify the exact diff with `git diff ProjectSettings/ProjectSettings.asset`
- [x] 1.3 Add `[UnityEngine.Scripting.Preserve]` on `GoogleAndroidSignIn.Callback` and its Java-invoked methods (`onSuccess`, `onCanceled`, `onError`) in `Assets/Project/Scripts/Services/Auth/GoogleAndroidSignIn.cs`, and verify clean C# compilation in Unity with zero errors

## 2. Android AAB build, debug symbols, and version code automation

- [x] 2.1 Update `Assets/Project/Scripts/Editor/Build/AndroidBuild.cs` to add **Chang/Build/Android AAB (production)** (`buildAppBundle = true`, `AppEnvironment.Production`, `BuildOptions.None`, `UnityEditor.Android.UserBuildSettings.DebugSymbols` set to `DebugSymbolLevel.SymbolTable` / `DebugSymbolFormat.Zip` for AAB and `DebugSymbolLevel.None` for APK, restoring prior settings in `finally`), add **Chang/Build/Increment Android Version Code** (`ComputeNextVersionCode` + `AssetDatabase.SaveAssets()` + log), extract `internal static` helpers `GetOutputPath` and `ComputeNextVersionCode`, and log both `bundleVersion` and `bundleVersionCode` on every Android build; verify clean compilation on both Android and WebGL active build targets
- [x] 2.2 Add EditMode unit tests in `Assets/Project/Scripts/Editor/Tests/AndroidBuildTests.cs` covering `GetOutputPath` (APK and AAB output paths) and `ComputeNextVersionCode` (positive, zero, and negative inputs), and run EditMode tests (`AndroidBuildTests` and `AndroidKeystorePasswordTests`) confirming all pass
- [x] 2.3 Update `Docs/build-and-deploy.md` (remove the Android store-build TODO, update What exists today, Android and Editor, Android signing, and Not done yet with the AAB command, `Increment Android Version Code`, IL2CPP ARMv7+ARM64, native debug symbols, reusing `developer.keystore` as the Play App Signing upload key, and local AAB verification commands) and `Docs/save-and-auth.md` (clarify in Owner setup step 3 that `developer.keystore` alias `dev` is also the Play upload key while Play App Signing's key gets its own OAuth client in #146); verify all documented menu items, file paths, and CLI commands match the code

## 3. Signed AAB verification and IL2CPP device smoke check

- [x] 3.1 Open the worktree in Unity (`6000.3.12f1`, Android build target) and confirm a local Android Addressables content build exists (if missing, coordinate with the owner to run **Chang/Content/Build & Release to dev** with the Android target and confirm the `ContentRelease: Build & Release Android done` log line)
- [x] 3.2 Run **Chang/Build/Android AAB (production)** (menu or `unity command menu`) with empty Editor keystore passwords, and verify: build succeeds reading `chang-android-keystore` with no secret or length logged; `Builds/Android/Chang-<version>-production.aab` exists; `jarsigner -verify -verbose -certs` passes; `keytool -printcert -jarfile` reports `CN=Roman Kolychev` and SHA-1 `CD:51:C0:00:92:21:0A:13:8B:B2:57:36:D0:71:20:2F:40:5A:31:40`; `bundletool validate` reports no errors; `unzip -l` confirms `base/lib/arm64-v8a/libil2cpp.so`, `base/lib/armeabi-v7a/libil2cpp.so`, and native debug symbols (embedded or adjacent `.symbols.zip`); and `ProjectSettings/ProjectSettings.asset` was not modified by the build
- [x] 3.3 Build **Chang/Build/Android APK (dev)** under IL2CPP, install on the physical Android device (`adb install -r`), and verify with the owner on device: app launches, loads Addressables content, completes one lesson, and signs in with Google (confirming no IL2CPP managed-stripping regression on `GoogleAndroidSignIn.Callback`)
- [x] 3.4 Run **Chang/Build/Increment Android Version Code** once to verify `AndroidBundleVersionCode` increments and saves to `ProjectSettings/ProjectSettings.asset`, then reset `AndroidBundleVersionCode` back to `1` and restore/delete any generated Addressables files (`Assets/AddressableAssetsData/ProfileDataSourceSettings.asset`, `Assets/AddressableAssetsData/link.xml` and `.meta`), verifying `git status -sb` shows only the intended files

## 4. Issue #161 sync

- [x] 4.1 Update GitHub issue #161 (`DeMoZ/Chang`) checkboxes to mark the completed keystore/Keychain, dev APK + Google Sign-In, AAB upload-key build readiness (noting Play Console setup and Play App Signing Android OAuth client are tracked in #146), and `Docs/build-and-deploy.md` items, and verify with `gh issue view 161`

## Workflow follow-up

- Run independent review rounds against the final diff after all tasks pass.
- Archive `161-android-signed-aab` in a separate session (`/opsx:archive`), then commit, push the feature branch, and open a PR referencing #161.

# Design

## Context

See `proposal.md` for motivation and issue #161 background, and `specs/android-build-signing/spec.md` + `specs/android-store-build/spec.md` for the behavioral contract.

Current state observed in the repository (`main` at `bcb8e23e`):
- `Assets/Project/Scripts/Editor/Build/AndroidBuild.cs`: exposes `Chang/Build/Android APK (dev)`, `(staging)`, and `(production)` calling `Build(string environment, BuildOptions options)` with `EditorUserBuildSettings.buildAppBundle = false`, writing `Builds/Android/Chang-<bundleVersion>-<environment>.apk`.
- `Assets/Project/Scripts/Editor/Build/AndroidKeystorePassword.cs`: reads the macOS login Keychain item `chang-android-keystore` when Editor keystore passwords are empty, keeping the value only in memory; tested by `Assets/Project/Scripts/Editor/Tests/AndroidKeystorePasswordTests.cs`.
- `Assets/Project/Scripts/Editor/Build/PlayerBuildEnvironment.cs`: `IPreprocessBuildWithReport` that writes `PlayerBuildEnvironment.Next` (or `dev`) into `Assets/Resources/BuildInfo/AppEnvironment.txt` for every player build.
- `ProjectSettings/ProjectSettings.asset`:
  - `applicationIdentifier.Android`: `com.roman.kolychev.Chang`
  - `bundleVersion`: `0.1.2`, `AndroidBundleVersionCode`: `1`
  - `AndroidMinSdkVersion`: `25`, `AndroidTargetSdkVersion`: `0` (Automatic highest installed — API 36 in Unity 6000.3.12f1's bundled SDK)
  - `AndroidTargetArchitectures`: `3` (ARMv7 | ARM64)
  - `scriptingBackend.Android`: `0` (Mono — ignores ARM64 and emits only 32-bit `armeabi-v7a`)
  - `androidUseCustomKeystore`: `1`, `AndroidKeystoreName`: `{inproject}: Assets/Project/Scripts/Utilities/ChangExternal/AndroidKeystore/developer.keystore`, `AndroidKeyaliasName`: `dev` (SHA-1 `CD:51:C0:00:92:21:0A:13:8B:B2:57:36:D0:71:20:2F:40:5A:31:40`, `CN=Roman Kolychev`)
  - `AndroidValidateAppBundleSize`: `1`, `AndroidAppBundleSizeToValidate`: `150`
- `Assets/Project/Scripts/Services/Auth/GoogleAndroidSignIn.cs`: defines a private `Callback : AndroidJavaProxy` whose `onSuccess`, `onCanceled`, and `onError` methods are invoked from `GoogleSignInBridge.java` via JNI reflection. Under Mono they were never stripped; under IL2CPP (default Minimal managed stripping) they need `[UnityEngine.Scripting.Preserve]`.
- Tools verified on this Mac: Unity `6000.3.12f1` with Android Build Support (NDK/IL2CPP, SDK `platforms/android-34..36`, `build-tools/36.0.0`, OpenJDK `jarsigner`, `Tools/bundletool-all-1.17.2.jar`), `/opt/homebrew/bin/bundletool`, `/usr/bin/keytool`, `/usr/bin/jarsigner`.
- Fresh Orca worktrees start with uninitialized submodules (`Assets/Project/Scripts/Utilities/ChangExternal` and `Assets/DMZ.Legacy.LoginScreen` are empty until `git submodule update --init`).

Architecture note (`Docs/architecture.md`): this change touches no screens, controllers, or Zenject installers; all new code lives in `Assets/Project/Scripts/Editor/Build/` (`Chang.Editor.Build`), `Assets/Project/Scripts/Editor/Tests/` (`Chang.Editor.Tests`), and a `[Preserve]` attribute on `GoogleAndroidSignIn.Callback`.

## Goals / Non-Goals

**Goals:**
- One-command signed production AAB build (`Chang/Build/Android AAB (production)`) runnable from the Editor menu or terminal (`unity command menu`).
- Global Android switch to IL2CPP (`arm64-v8a` + `armeabi-v7a`) verified on both the AAB artifact and a real Android device with Google Sign-In.
- Explicit `Chang/Build/Increment Android Version Code` command and pure EditMode tests for build path and version code logic.
- Updated `Docs/build-and-deploy.md` and `Docs/save-and-auth.md`, plus synced checkboxes on GitHub issue #161.

**Non-Goals:**
- Google Play Console app creation, AAB upload, Play App Signing enrollment, or creating the Play App Signing Android OAuth client (deferred to #146).
- Modifying `DeMoZ/ChangExternal` or `DeMoZ/DMZ.Legacy.LoginScreen` submodules.
- Changing Android minify/ProGuard settings (`AndroidMinifyRelease: 0` stays as is).

## Decisions

### 1. Reuse `developer.keystore` (`alias dev`) as the Google Play upload key
- **Choice:** Sign AABs with the existing keystore and alias (`developer.keystore`, `dev`) and Keychain item `chang-android-keystore`.
- **Rationale:** Under Google Play App Signing (mandatory for new Play apps), Google generates and protects the actual distribution signing key; the local keystore is only the upload key (which can be reset via Play Console if ever compromised). Reusing `developer.keystore` avoids a second keystore, a second Keychain item, a `ChangExternal` PR, and dynamic keystore switching in `AndroidBuild.cs`.
- **Alternative considered:** Separate `upload.keystore` (or second alias `upload`) in `ChangExternal/AndroidKeystore` with its own Keychain service. Rejected by the owner as unnecessary overhead given Play App Signing.

### 2. Switch Android globally to IL2CPP (`scriptingBackend.Android = 1`) and preserve `GoogleAndroidSignIn.Callback`
- **Choice:** Set `scriptingBackend.Android: 1` in `ProjectSettings/ProjectSettings.asset`, keep `AndroidTargetArchitectures: 3` (ARMv7 + ARM64), and add `[UnityEngine.Scripting.Preserve]` to `GoogleAndroidSignIn.Callback` (and its `onSuccess`, `onCanceled`, `onError` methods).
- **Rationale:** Google Play requires 64-bit (`arm64-v8a`), which Unity only supports on IL2CPP. Switching globally ensures dev APKs and production AABs run the same IL2CPP + managed-stripping runtime so stripping/AOT bugs are caught during dev testing rather than in Play releases.
- **Alternative considered:** Switching to IL2CPP temporarily inside `AndroidBuild` only for AAB builds while keeping Mono for dev APKs. Rejected by the owner because it hides IL2CPP-only runtime/stripping issues until release builds.

### 3. Extend `AndroidBuild.cs` for production AAB and native debug symbols
- **Choice:**
  - Add `[MenuItem("Chang/Build/Android AAB (production)")]` calling `Build(AppEnvironment.Production, BuildOptions.None, buildAppBundle: true)` (keeping `public static bool Build(string environment, BuildOptions options, bool buildAppBundle = false)` backwards-compatible with existing two-argument callers).
  - Extract pure internal helpers `GetOutputPath(string version, string environment, bool buildAppBundle)` (returning `Builds/Android/Chang-<version>-<environment>.aab` or `.apk`) and `ComputeNextVersionCode(int current)` (returning `Math.Max(1, current + 1)` or `current < 1 ? 1 : current + 1`) so EditMode unit tests cover them without invoking `BuildPipeline`.
  - Configure Unity 6's non-obsolete `UnityEditor.Android.UserBuildSettings.DebugSymbols` API:
    - AAB (`buildAppBundle == true`): `level = DebugSymbolLevel.SymbolTable`, `format = DebugSymbolFormat.Zip` (generates public symbol tables in ZIP format for Google Play crash symbolication while keeping build size reasonable).
    - APK (`buildAppBundle == false`): `level = DebugSymbolLevel.None` (avoids symbol zipping overhead during dev APK builds).
    - Restore previous `buildAppBundle` and `DebugSymbols.level`/`format` in a `finally` block (or leave explicit on each build) so Editor user build settings are not silently altered for unrelated Build Profiles runs.
  - Log `bundleVersion` and `PlayerSettings.Android.bundleVersionCode` on completion for both APK and AAB builds; for AAB builds print local verification hints (`bundletool validate`, `jarsigner -verify`) instead of `adb install`.
- **Rationale:** Fits the existing `AndroidBuild.cs` class with minimal code, shares `AndroidKeystorePassword.TryFill()` and `PlayerBuildEnvironment.Next`, and avoids speculative dev/staging AAB commands (Play promotes one production AAB across tracks).

### 4. Explicit `Chang/Build/Increment Android Version Code` menu item
- **Choice:** Add `[MenuItem("Chang/Build/Increment Android Version Code")]` in `AndroidBuild.cs` that increments `PlayerSettings.Android.bundleVersionCode` using `ComputeNextVersionCode`, calls `AssetDatabase.SaveAssets()`, and logs `AndroidBuild: AndroidBundleVersionCode incremented from <old> to <new>`.
- **Rationale:** Mirrors **DMZ/Build Data Window** (explicit version bump before a release) without modifying the `DMZ.Legacy.LoginScreen` submodule. Avoids mutating `ProjectSettings.asset` on failed or local test AAB builds, keeping git status clean during normal builds and verification.
- **Alternative considered:** Auto-incrementing `bundleVersionCode` after every successful AAB build. Rejected because test rebuilds before upload would dirty `ProjectSettings.asset` and burn version codes prematurely.

### 5. Local verification strategy without Play Console
- **Unit tests:** New `Assets/Project/Scripts/Editor/Tests/AndroidBuildTests.cs` (in predefined `Assembly-CSharp-Editor`, matching `AndroidKeystorePasswordTests.cs`) covering `GetOutputPath` (APK/AAB) and `ComputeNextVersionCode` (positive, zero, negative inputs).
- **Signed AAB verification:**
  1. `jarsigner -verify -verbose -certs "Builds/Android/Chang-<version>-production.aab"` — confirms valid JAR signature.
  2. `keytool -printcert -jarfile "Builds/Android/Chang-<version>-production.aab"` — confirms signer `CN=Roman Kolychev` and SHA-1 `CD:51:C0:00:92:21:0A:13:8B:B2:57:36:D0:71:20:2F:40:5A:31:40` (no keystore password needed).
  3. `bundletool validate --bundle="Builds/Android/Chang-<version>-production.aab"` — confirms Play bundle validity.
  4. `unzip -l "Builds/Android/Chang-<version>-production.aab"` — confirms both `base/lib/arm64-v8a/libil2cpp.so` and `base/lib/armeabi-v7a/libil2cpp.so`, plus native debug symbols (embedded `BUNDLE-METADATA/com.android.tools.build.debugsymbols/` and/or adjacent `.symbols.zip`).
  5. Confirm `git status --porcelain ProjectSettings/` shows no password leak or unintended mutations after building.
- **IL2CPP real-device verification:** Build `Chang/Build/Android APK (dev)` under IL2CPP, install via `adb install -r`, and verify app launch, Addressables load, one lesson, and Google Sign-In on the physical Android device (`SM-G970F`, Android 12) so any IL2CPP stripping issue in Zenject/Newtonsoft/Addressables/`GoogleAndroidSignIn` is caught before merge.
- **Content prerequisite in fresh worktree:** Initialize submodules (`git submodule update --init`) first. Because a fresh worktree has no local Android Addressables catalog, run **Chang/Content/Build & Release to dev** with the Android target (owner step, same as `google-signin-android`) before the first Android player build, and restore/remove generated `Assets/AddressableAssetsData/ProfileDataSourceSettings.asset` and `Assets/AddressableAssetsData/link.xml` (+ `.meta`) after builds so they are never committed.

### 6. Documentation and issue #161 updates
- **Docs pages that change:**
  - `Docs/build-and-deploy.md`:
    - Remove the `<!-- TODO: Android store build ... -->` comment and update `### Not done yet` (marking AAB build/signing done; leaving Play Console release & Play App Signing OAuth client under #146).
    - Update `## What exists today` and `### Android and Editor` / `#### Android signing` with: `Chang/Build/Android AAB (production)`, `Chang/Build/Increment Android Version Code`, IL2CPP (`arm64-v8a` + `armeabi-v7a`), native debug symbols (`SymbolTable` / `Zip`), reusing `developer.keystore` (`alias dev`) as the Play App Signing upload key, the Android store release flow (bump `bundleVersion` + increment `AndroidBundleVersionCode` → Build & Release Android content → test dev APK → build production AAB from the same content build → Promote Android content to production → upload AAB to Play Console), and local AAB verification commands (`bundletool validate`, `jarsigner -verify`, `keytool -printcert -jarfile`).
  - `Docs/save-and-auth.md`:
    - In `### Owner setup` step 3, clarify that `developer.keystore` (`alias dev`) signs both APKs and Play upload AABs, while Google Play App Signing uses its own app signing key whose SHA-1 is registered as a second Android OAuth client in #146.
- **GitHub issue #161:** Sync checkboxes after verification — check off keystore/Keychain, dev APK + Google Sign-In, docs, and mark the AAB/upload-key build item done with an explicit note that Play Console setup and the Play App Signing Android OAuth client are tracked in #146.

## Risks / Trade-offs

- **[First IL2CPP build exposes managed-stripping errors in Zenject, Newtonsoft, Addressables, or `GoogleAndroidSignIn`]** → Add `[UnityEngine.Scripting.Preserve]` on `GoogleAndroidSignIn.Callback`, verify existing `Assets/Plugins/Zenject/Source/Usage/link.xml`, and smoke-test an IL2CPP dev APK (launch, lesson, Google Sign-In) on a real Android device before finishing.
- **[Longer Android build times under IL2CPP]** → First build compiles C++ for both ARMv7 and ARM64; subsequent builds reuse `Library/Bee` caches, and APK builds keep native debug symbols disabled.
- **[`UnityEditor.Android.UserBuildSettings` compilation when active target is WebGL]** → Verify C# compilation in Unity with both Android and WebGL active targets; `UnityEditor.Android.Extensions.dll` is loaded by the Editor whenever Android Build Support is installed.
- **[Uninitialized submodules in fresh worktree]** → Run `git submodule update --init` as the first execution step so `ChangExternal/AndroidKeystore/developer.keystore` and `DMZ.Legacy.LoginScreen` exist before opening Unity.
- **[Generated Addressables files (`ProfileDataSourceSettings.asset`, `link.xml`) accidentally staged]** → Never stage them; restore/delete after builds and verify with `git status -sb` before committing.

## Migration Plan

No player migration required (no Android store release exists yet). Rollback: revert `scriptingBackend.Android` back to `0` in `ProjectSettings/ProjectSettings.asset` and revert `AndroidBuild.cs` / `GoogleAndroidSignIn.cs` if IL2CPP introduces an unresolvable blocker.

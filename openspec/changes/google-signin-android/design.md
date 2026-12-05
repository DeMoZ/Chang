# Design

## Context

See proposal.md for the why. Findings from reading the code and settings (planning phase, 2026-12-05):

**Android sign-in code is complete (no gaps found):**
- `Assets/Plugins/Android/ChangGoogleSignIn.androidlib`: Android library module (`com.android.library`, namespace `com.roman.kolychev.chang.googlesignin`, compileSdk 35, minSdk 25 = project minSdk, Java 17). Dependencies `androidx.credentials:credentials:1.3.0`, `credentials-play-services-auth:1.3.0` (Credential Manager on Android 13 and older), `googleid:1.1.1`. Empty manifest is enough (no permissions; `INTERNET` comes from Unity). Consumer ProGuard rules keep the bridge and the Play services provider (minify is off anyway: `AndroidMinifyRelease/Debug: 0`).
- `GoogleSignInBridge.java`: `GetSignInWithGoogleOption(serverClientId)` (always shows the account picker), `getCredentialAsync` on the main thread; `GetCredentialCancellationException` → `onCanceled`; any other `GetCredentialException` → logged with tag `ChangGoogleSignIn` and `onError(type: message)`; a non-Google credential or a bad token → `onError`.
- `GoogleAndroidSignIn.cs`: `AndroidJavaProxy` for `GoogleSignInBridge$Callback`; success → token, cancel → `null`, error → `GoogleSignInException`. The callback runs on the Android UI thread; the caller (`LogInController`, `async void` on the Unity thread) awaits it with the Unity synchronization context, so it continues on the Unity thread.
- `GoogleSignInProvider.IsSupported` is true on an Android player when `WebClientId` is set (it is, since #140). The ID token is requested for the **Web** client ID, which is the client ID of the Google provider in Unity Authentication, so the token's audience matches. The Android client is only a registration in Google Cloud; its client ID is not used anywhere.
- `LogInController`: `null` credential → nothing shown (cancel); exception → `ResponseType.Error` → status "Some Error" on the login screen (`_selectStatusLbl`) or the guest card (`_guestStatusLbl`). Signed-out → `SignInAsync`; signed-in guest → `LinkAsync`, on `AccountAlreadyLinked` → switch and merge (`SwitchToAccountAsync`).
- Scripting backend Android = Mono (`scriptingBackend: Android: 0`), so managed stripping cannot remove the proxy's `onSuccess/onCanceled/onError` methods.
- Unity 6000.3.12f1 adds `android.useAndroidX=true` to `gradle.properties` itself (AGP 8.10, Gradle 8.13), so the AndroidX dependencies need no custom Gradle template.
- **Never built:** #126 was checked only by compiling C# in a batch Unity. The first Android build in this change is the first Gradle build of the plugin. The `.androidlib.meta` has only a guid (no `PluginImporter` block); Unity treats a `.androidlib` folder as an Android library by default, and the build check below confirms the bridge class is in the APK.

**Signing:**
- `ProjectSettings/ProjectSettings.asset`: `androidUseCustomKeystore: 1`, `AndroidKeystoreName: '{inproject}: Assets/Project/Scripts/Utilities/ChangExternal/AndroidKeystore/developer.keystore'`, `AndroidKeyaliasName: dev`. Unity's launcher Gradle template puts the same signing config in both the `debug` and `release` build types, so **Chang/Build/Android APK (dev)** (a Development build) is signed with key `dev` of `developer.keystore`, the same as staging and production APKs. The local debug key (`~/.android/debug.keystore`) is not used.
- The keystore and key passwords are **not** stored anywhere in the repo or the submodule: no `keystorePass`/`keyaliasPass` in `ProjectSettings/`, and no build script sets `PlayerSettings.Android.keystorePass`/`keyaliasPass`. Unity keeps them only in memory for the Editor session, so the owner types both in the Editor (Project Settings → Player → Android → Publishing Settings → Project Keystore → Password, Project Key → Password) before each first Android build of a session. Without them the build fails at signing. This also means the APK cannot be built in batch mode without new code.
- `AndroidBuild.cs` (`Chang/Build/Android APK (dev)`) writes `Builds/Android/Chang-<bundleVersion>-dev.apk` (now `Chang-0.1.1-dev.apk`), with `BuildOptions.Development`; `PlayerBuildEnvironment` writes `dev` into the build.

**Tools on this Mac:** Unity 6000.3.12f1 with the Android module (SDK build-tools 36.0.0 with `apksigner`, platform-tools `adb`, OpenJDK 17); `adb` also at `/opt/homebrew/bin/adb`; `keytool` at `/usr/bin/keytool`; system Java (Temurin 25) on `PATH`, which `apksigner` uses. No device was connected during planning.

**Editors:** no Unity Editor has this worktree open, and it has never been opened (no `Library/`: the first open is a full import). Two other Editors are running (`/Users/roman/Git/Chang`, `army-quiz-ui`), and RAM is tight.

## Goals / Non-Goals

**Goals:**
- A dev APK from this branch signs in with Google on a real device in every scenario of the spec delta.
- The Android OAuth client for the `dev` key exists, and the docs say how it was made.

**Non-Goals:**
- Code changes, unless the build or the device check exposes a defect.
- Automated tests: the code path is JNI + Google Play services + a system UI, which EditMode tests cannot reach (the project has only `Assets/Project/Scripts/Tests/Tests.cs`). The device matrix is the test.

## Decisions

- **Read the SHA-1 from the built APK with `apksigner verify --print-certs`**, not from the keystore. It needs no password (the owner types the passwords only once, in the Editor, for the build he needs anyway), and it shows the certificate Google will actually see, which also proves which key signed the dev build. Command (agent):
  `"/Applications/Unity/Hub/Editor/6000.3.12f1/PlaybackEngines/AndroidPlayer/SDK/build-tools/36.0.0/apksigner" verify --print-certs "Builds/Android/Chang-0.1.1-dev.apk"` → the line `Signer #1 certificate SHA-1 digest: <hex>`; the agent converts it to the colon form `AA:BB:…` that the console shows.
  Alternatives: `keytool -printcert -jarfile <apk>` reads only a v1 (JAR) signature, and AGP skips v1 signing when minSdk ≥ 24 (here 25), so it most likely prints "Not a signed jar file"; it is a fallback only. `keytool -list -v -keystore Assets/Project/Scripts/Utilities/ChangExternal/AndroidKeystore/developer.keystore -alias dev` works without a build but the owner has to type the keystore password in his own terminal; it is the fallback if the APK cannot be built. The password is never asked for in chat or passed on a command line.
- **Build the APK before the client exists, and test the "key not registered" scenario first.** The client ID is not compiled into the game, so the same APK works once the client is created: no rebuild. Pressing Google before the client exists gives the error path for free.
- **One Android client, for key `dev` of `developer.keystore`.** It covers dev, staging and production APKs (all signed with it). No client for the local debug key (not used). The Google Play app signing key gets its own client with the store build (out of scope; already noted in the doc).
- **Run the Editor steps from the terminal where possible.** The agent opens the worktree with `unity open /Users/roman/orca/workspaces/Chang/google-signin-android --build-target Android --until-ready` (a normal Editor with a window, never `-batchmode`/`-nographics`: SVG icons import empty in a no-graphics import), then runs `unity command menu --project-path . "Chang/Content/Build & Release to dev"` and `unity command menu --project-path . "Chang/Build/Android APK (dev)"` (long; with a large `--timeout` or `--detach` + `unity job`). Typing the keystore passwords is the owner's step in that Editor window, between the two.
- **Content first:** the player build takes the catalog name from the last local content build of its platform, and a fresh worktree has none, so Build & Release with the Android target to `dev` runs before the APK build (as in `Docs/build-and-deploy.md` → Android and Editor).
- **Device steps:** the agent runs `adb install -r "Builds/Android/Chang-0.1.1-dev.apk"` and reads logcat filtered to `Unity` and `ChangGoogleSignIn` (never dumping ID tokens; the game does not log them); the owner taps on the phone.
- **Free a Google identity for the "new account" scenarios with account deletion** (Profile → delete account, `Docs/save-and-auth.md` → Account deletion) if the owner has only one or two Google accounts on the phone.
- **Docs changed:** `Docs/save-and-auth.md` (Google → Owner setup step 3; the Android row may name the logcat tag) and `Docs/build-and-deploy.md` (Android and Editor: signing key, passwords per Editor session, SHA-1 from an APK).

## Risks / Trade-offs

- [The first Gradle build of the plugin fails (dependency resolution, Kotlin/AndroidX conflicts, compileSdk)] → the Editor console has the Gradle error; stop, update this change's plan with the fix (`/opsx:update`), then the fix goes through the executor with a re-build.
- [The plugin is not packed into the APK (the minimal `.androidlib.meta`)] → check after the build that the dex contains `com/roman/kolychev/chang/googlesignin/GoogleSignInBridge`; at runtime it would be a `ClassNotFoundException` → "Some Error".
- [Google Cloud needs time to apply a new client ("5 minutes to a few hours")] → if sign-in still fails after the client is created, wait and retry before suspecting the SHA-1; compare the console SHA-1 with the `apksigner` output.
- [Typo in the package name: it is case-sensitive, `com.roman.kolychev.Chang` with a capital C] → copy it from this design or from Project Settings → Player → Android → Other Settings → Package Name.
- [Keystore passwords leak into the repo or chat] → the owner types them only in the Editor field; `git diff --stat ProjectSettings/` must be empty before any commit; the agent never prints them.
- [Memory: a third Editor, its first full import and a Gradle build] → ask the owner to close an Editor he does not need before opening this worktree.
- [The Android content release replaces `latest` in the `dev`/`Android` bucket] → acceptable: dev may be broken, there are no Android players.
- [Device-specific Credential Manager behaviour (Android 14+ system sheet vs Play services on 13 and older)] → record the device model and Android version with the results; one device is enough for this change.

## Migration Plan

Nothing to migrate. Rollback: delete the Android client in Google Cloud (Android sign-in fails again as before), or hide the Google button on Android in code if ever needed.

## Open Questions

- Which phone (model, Android version) is used, and how many Google accounts are on it (decides whether account deletion is needed between scenarios). Does not change the plan.

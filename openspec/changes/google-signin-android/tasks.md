# Tasks

Who does what: **Agent** = the executor session (terminal, Unity CLI, adb, files); **Owner** = Roman (Google Cloud console, keystore passwords in the Editor, the phone). Owner steps that need a terminal command get a one-line command block from the agent. No keystore password is ever asked for in chat, typed on a command line or printed.

## 1. Code review findings (resolved in planning)

- [x] 1.1 Read the Android plugin (`Assets/Plugins/Android/ChangGoogleSignIn.androidlib`: Gradle deps, manifest, ProGuard, `GoogleSignInBridge.java`), the C# bridge (`GoogleAndroidSignIn.cs`), `GoogleSignInProvider` (`IsSupported` on Android) and the `LogInController` cancel/error paths; result: no code gaps, see design.md → Context. Signing: custom keystore `developer.keystore`, alias `dev`, used by dev/staging/production APKs; passwords not stored, typed in the Editor per session

## 2. Editor and device setup

- [x] 2.1 **Owner**: close any Unity Editor not needed right now; done 2026-12-05: the idle `/Users/roman/Git/Chang` Editor was closed (no dirty scenes, owner's choice), `army-quiz-ui` stays open
- [x] 2.2 **Agent**: check `git status -sb` (branch `DeMoZ/google-signin-android`, clean except `openspec/`) and `git submodule status` (no leading `-` for `Assets/DMZ.Legacy.LoginScreen` and `Assets/Project/Scripts/Utilities/ChangExternal`); open the worktree with `unity open /Users/roman/orca/workspaces/Chang/google-signin-android --build-target Android --until-ready` (window Editor, never `-batchmode`/`-nographics`); verify `unity status` lists the Editor for this path as ready and the console has no compile errors after the first import
- [ ] 2.3 **Owner**: in that Editor, Edit → Project Settings → Player → Android tab → Publishing Settings: check **Custom Keystore** is on with `developer.keystore` and alias `dev`, type the keystore password into **Project Keystore → Password** and the key password into **Project Key → Password** (Unity keeps them only for this Editor session); verify no warning about missing passwords is shown there
- [ ] 2.4 **Agent**: verify `git status --porcelain ProjectSettings/` is empty after 2.3 (no password or setting written to disk)
- [x] 2.5 **Owner**: the phone is a Samsung Galaxy S10e (SM-G970F), connected by network adb (earlier addresses `192.168.1.107`/`.108:5555`; Wi-Fi IP may change). Owner turns on adb over the network on the phone and tells the address if it changed. **Agent**: `adb connect <address>`, verify `adb devices` shows it as `device`; use `adb -s <address>` in every later command; record the model and Android version (`adb shell getprop ro.product.model`, `adb shell getprop ro.build.version.release`). Result 2026-12-05: Wireless debugging `192.168.1.101:44777` (found via `adb mdns services`), SM-G970F, Android 12, Google Play services installed, Chang not installed yet

## 3. Content, APK and SHA-1

- [ ] 3.1 **Agent**: run `unity command menu --project-path . "Chang/Content/Build & Release to dev"` with the Android build target active; verify the Editor console reports a new CCD release in `dev`/`Android` with no errors
- [ ] 3.2 **Agent**: run `unity command menu --project-path . "Chang/Build/Android APK (dev)"` (long: large `--timeout`, or `--detach` + `unity job`); verify the console logs `Android build 0.1.1 for dev done` and `Builds/Android/Chang-0.1.1-dev.apk` exists. If the Gradle build fails, stop, report the Gradle error and update this change's plan with the fix before going on
- [ ] 3.3 **Agent**: verify the plugin is in the APK: `unzip -p Builds/Android/Chang-0.1.1-dev.apk 'classes*.dex' | LC_ALL=C grep -c "com/roman/kolychev/chang/googlesignin/GoogleSignInBridge"` prints a number above 0
- [ ] 3.4 **Agent**: read the signing certificate with `"/Applications/Unity/Hub/Editor/6000.3.12f1/PlaybackEngines/AndroidPlayer/SDK/build-tools/36.0.0/apksigner" verify --print-certs Builds/Android/Chang-0.1.1-dev.apk`; verify there is exactly one signer, and write its SHA-1 in the colon form (`AA:BB:…`, 20 bytes) into the PR description and the report for the owner. Fallback only if no APK can be built: the owner runs `keytool -list -v -keystore Assets/Project/Scripts/Utilities/ChangExternal/AndroidKeystore/developer.keystore -alias dev` in his own terminal (it asks for the password) and copies the `SHA1:` line

## 4. Device check before the Android client exists

- [ ] 4.1 **Agent**: `adb install -r Builds/Android/Chang-0.1.1-dev.apk`, then `adb shell pm clear com.roman.kolychev.Chang` (signed-out start) and start logcat filtered to `Unity` and `ChangGoogleSignIn` into a scratch file; **Owner**: open the app, press **Play**, reach the login screen. Verify logcat has `AppEnvironment: dev, bucket Android <id>, badge latest` and the login screen shows **Continue with Google**
- [ ] 4.2 **Owner**: press **Continue with Google** (before task 5). Verify (spec: "The signing key is not registered"): the login screen shows the error status ("Some Error"), the game stays signed out, the button can be pressed again; the agent finds the `ChangGoogleSignIn` `getCredential failed` warning and the `LogInController` `TryRequestCredentialAsync: google failed` error in logcat and records the exception type and message (no token is logged). If the owner already created the client before this task, mark it skipped with a note

## 5. Android OAuth client (owner, Google Cloud)

- [ ] 5.1 **Owner**: console.cloud.google.com → project picker in the top bar → **Chang** → ☰ menu → **Google Auth Platform** → **Clients** → **+ Create client**:
  - **Application type**: `Android`
  - **Name**: `KruChaang Android` (only a label in the console)
  - **Package name**: `com.roman.kolychev.Chang` (case-sensitive, capital C)
  - **SHA-1 certificate fingerprint**: `<copy the SHA-1 from task 3.4>`
  - leave everything else (advanced settings, custom URI scheme) as it is → **Create**. The dialog shows a client ID: close it, it is not needed anywhere.
  Verify: Clients lists `KruChaang Android` with type Android next to `KruChaang Web`; nothing changes in Branding, Audience, Data access, the Web client or Unity Dashboard

## 6. Device test matrix (after the client exists)

Use the same installed APK (no rebuild: the Android client ID is not in the game). If sign-in still fails right after 5.1, wait (Google may take from minutes to a few hours) and retry before suspecting the SHA-1. The agent keeps logcat running and records each result; the owner taps.

- [ ] 6.1 Signed out, new Google account: `adb shell pm clear com.roman.kolychev.Chang`; **Play** → **Continue with Google** → pick a Google account that has no player yet (or free one with Profile → delete account first). Verify the picker closes, the game is signed in, and the profile shows Google, not the guest card (spec: "A signed-out player signs in with a new Google account")
- [ ] 6.2 Signed out, known Google account: Log out (or clear data) → **Continue with Google** → pick the account used on `dev.kruchaang.win` in #140 (or the one from 6.1). Verify the same player and progress as on dev web (dev data is shared) (spec: "… known Google account")
- [ ] 6.3 Cancel on the login screen: signed out → **Continue with Google** → close the picker with back or a tap outside. Verify no error status, still signed out, the button opens the picker again; logcat shows `sign-in is cancelled` (spec: "The player cancels the account picker")
- [ ] 6.4 Guest link: signed out → **Continue as guest** → answer a few words → Profile → guest card → **Continue with Google** → pick a Google account with no player (free one with account deletion if needed). Verify the guest card is gone, the profile shows Google, and logcat shows `LinkProviderToGuestAsync: google is linked to the guest <id>` with the same player id the guest had (spec: "A guest links a new Google account")
- [ ] 6.5 Guest switch and merge: Log out → **Continue as guest** → learn at least one word the Google player does not have → guest card → **Continue with Google** → pick the account of 6.1/6.2. Verify logcat shows `another player has this google identity, switching to it`, the game reboots into that player, and the guest's word is in that player's data (spec: "A guest picks a Google account of another player")
- [ ] 6.6 Cancel from the guest card: as a guest, guest card → **Continue with Google** → close the picker. Verify still the same guest, no error status, button works again
- [ ] 6.7 Record the results (device model + Android version, each of 4.2 and 6.1–6.6: pass/fail, any error text from logcat) in the PR description

## 7. Docs

- [ ] 7.1 Update `Docs/save-and-auth.md` → Google → Owner setup step 3 in the style of steps 1, 2 and 4: "(done)", the Android client `KruChaang Android` for package `com.roman.kolychev.Chang` and key `dev` of `ChangExternal/AndroidKeystore/developer.keystore` (signs dev, staging and production APKs), its SHA-1 (not a secret), how it was read (`apksigner verify --print-certs` on the APK; `keytool -list` as the alternative), "State (<date>): checked on <device, Android version> with the dev APK"; keep the note that the Google Play app signing key needs its own client later. Remove "the Google buttons are visible … sign-in fails" wording. Verify the page renders and its section links still work
- [ ] 7.2 Update `Docs/build-and-deploy.md` → Android and Editor: APKs are signed with the custom keystore (`developer.keystore`, alias `dev`) in every build type; Unity does not save the keystore passwords, so type them in Project Settings → Player → Android → Publishing Settings once per Editor session before the first Android build (the build fails at signing otherwise); read an APK's signing SHA-1 with `apksigner verify --print-certs` (build-tools of Unity's Android SDK). Verify no password, alias password or other secret value is in the diff
- [ ] 7.3 Verify `git diff --stat` touches only `Docs/` and `openspec/` (no `ProjectSettings/`, no `Assets/` unless a fix was added by a plan update)

## 8. Promote the Android content (after the dev check passes)

Owner approved on 2026-12-05: after 6.1–6.6 pass on dev, the Android content of 3.1 goes on to staging and production. Chang/Content follows the active build target, so the Editor must still be on Android.

- [ ] 8.1 **Agent**: run `unity command menu --project-path . "Chang/Content/Promote dev to staging"` (Android target); verify the console reports the `staging` badge of bucket `Android` moved to the release of 3.1 with no errors
- [ ] 8.2 **Owner**: promotion to production is the owner's own step (production deploy): the agent gives the one-line command block `unity command menu --project-path /Users/roman/orca/workspaces/Chang/google-signin-android "Chang/Content/Promote staging to production (live)"`; the owner runs it. **Agent**: verify the console reports the `production` badge of bucket `Android` moved, and record both promotions (release id/number) in the PR description

## Workflow follow-up

- Review: a fresh review agent audits the diff (docs, any fix) against this change's spec delta.
- Commit, push the feature branch and open the PR (results of 6.7 in its description); merging into `main` is the owner's step.
- Archive the change after the device matrix passes and the PR is reviewed; `google-sign-in` gets the Android requirement.
- Later, outside this change: the Google Play store build (AAB) and an Android client for the Play app signing key; staging/production APK checks with the normal Android release flow (the content itself is promoted in group 8).

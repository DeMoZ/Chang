# Design

## Context

See proposal.md (Why) for the symptom. What the repository has today:

| `m_configObjects` key in `ProjectSettings/EditorBuildSettings.asset` | guid | Tracked asset |
|---|---|---|
| `com.unity.adaptivePerformance.basic.provider_settings` | `5ddd1e47c67e14d84b0411595242fa8f` | **none** (added by `e23bf123` "Unity6 3.12f1", asset never committed) |
| `com.unity.adaptiveperformance.loader_settings` | `4d5b8b6c12c214ebaa5d1279f554ce5b` | `Assets/Adaptive Performance/AdaptivePerformanceGeneralSettings.asset` (from `399e73aa`) |
| `com.unity.adaptiveperformance.simulator.provider_settings` | `efc8f291dcec74009b0fa94d349b55d1` | `Assets/Adaptive Performance/Settings/Simulator Provider Settings.asset` (from `880f8187`) |
| `com.unity.addressableassets` | `50dd67525ecf84da0b2d49fe485eab9b` | `Assets/AddressableAssetsData/DefaultObject.asset` |
| `com.unity.dt.app-ui` | `1b1c20d82303e4b5781c3ef50ac1449f` | not in the repository; a package asset: `Library/PackageCache/com.unity.ai.inference@e760aa121ec7/Editor/Visualizer/App UI Settings.asset` (`com.unity.ai.inference` 2.5.0 is a direct dependency and depends on `com.unity.dt.app-ui`) |

`AdaptivePerformanceGeneralSettings.asset` has a single per-platform entry, `Keys: 0d000000` (13 = WebGL), with `m_Loaders: []` and `m_AutomaticLoading: 0`. No project script references Adaptive Performance: `git grep` for `AdaptivePerformance`, `Unity.Notifications`, `Unity.Mobile`, `AndroidLogcat` over `*.cs` / `*.asmdef` / `*.asmref` is empty in this worktree and in both submodules (checked in the main checkout `/Users/roman/Git/Chang`, where they are initialized). Nothing in `ProjectSettings/` besides `EditorBuildSettings.asset` mentions Adaptive Performance (`ProjectSettings.asset` has `preloadedAssets: []`).

### What pulls Adaptive Performance in (Unity 6000.3.12f1)

From `Packages/manifest.json`, `Packages/packages-lock.json` and the package definitions in `/Applications/Unity/Hub/Editor/6000.3.12f1/Unity.app/Contents/Resources/PackageManager/BuiltInPackages/`:

| Package | In manifest | Depends on | Depended on by |
|---|---|---|---|
| `com.unity.feature.mobile` 1.0.0 (feature) | yes | `com.unity.mobile.android-logcat` 1.4.7, `com.unity.adaptiveperformance` 6.0.0, `com.unity.mobile.notifications` 2.4.3 | nothing |
| `com.unity.adaptiveperformance` 6.0.0 (builtin) | no (depth 1) | `com.unity.modules.adaptiveperformance` 1.0.0 | only `com.unity.feature.mobile` |
| `com.unity.modules.adaptiveperformance` 1.0.0 (module) | yes | `com.unity.modules.subsystems` 1.0.0 | only `com.unity.adaptiveperformance` |
| `com.unity.mobile.android-logcat` 1.4.7 (registry) | no (depth 1) | nothing | only `com.unity.feature.mobile` |
| `com.unity.mobile.notifications` 2.4.3 (registry) | no (depth 1) | `com.unity.modules.androidjni` 1.0.0 (direct anyway) | only `com.unity.feature.mobile` |
| `com.unity.modules.subsystems` 1.0.0 | no (depth 1) | `com.unity.modules.jsonserialize` | `com.unity.modules.adaptiveperformance` **and** `com.unity.modules.xr` (direct) |

So no other package or module needs Adaptive Performance. A feature set cannot drop one of its packages, so `com.unity.feature.mobile` has to go; replacing it with its two other packages at the versions already resolved keeps Mobile Notifications and Android Logcat exactly as they are. `com.unity.modules.subsystems` stays in the lock (still needed by `com.unity.modules.xr`) at depth 1. Since Unity 6.3 `com.unity.adaptiveperformance` holds only samples and Visual Scripting units (its `package.json` says so); the code lives in the Editor's `UnityEngine.AdaptivePerformanceModule.dll` and `UnityEditor.AdaptivePerformanceModule.dll`.

### Why the Editor creates the file, and why removal stops it

Disassembled read-only with `monodis` from `/Applications/Unity/Hub/Editor/6000.3.12f1/Unity.app/Contents/Resources/Scripting/Managed/UnityEngine/UnityEditor.AdaptivePerformanceModule.dll`:

1. `AdaptivePerformanceGeneralSettingsPerBuildTarget.OnValidate()`: if `m_Version != "6000.3"`, it sets `m_Version = "6000.3"` and `m_EnableAdaptivePerformance = true`. The tracked loader asset has neither field, so on every load Adaptive Performance becomes enabled in memory.
2. `AdaptivePerformanceSettingsManager.CreateAllChildSettingsProviders()` is a `[SettingsProviderGroup]`, called whenever the Editor collects settings providers. It reads `currentSettings` (the loader asset, found through `EditorBuildSettings.TryGetConfigObject("com.unity.adaptiveperformance.loader_settings")`); only if that asset exists and `EnableAdaptivePerformance` is true does it create an `AdaptivePerformanceConfigurationProvider` for `BasicProviderSettings` and `SimulatorProviderSettings`.
3. The `AdaptivePerformanceConfigurationProvider` constructor calls `Create()` when its own config object is missing: `ScriptableObject.CreateInstance`, `AssetDatabase.CreateAsset` at `Assets/Adaptive Performance/Settings/Basic Provider Settings.asset`, `EditorBuildSettings.AddConfigObject(key, asset, true)`. A new asset gets a new random guid.

After the removal there is no loader asset and no config object:
- `AdaptivePerformanceSettingsManager.currentSettings`: when `TryGetConfigObject` fails it only searches for or creates a loader asset if the static `s_EnableAdaptivePerformance` is true. That field starts `false` (static constructor) and becomes true only from the loader asset or when someone clicks **Enable Adaptive Performance** in Project Settings. So `currentSettings` returns null and creates nothing, and step 2 creates no child providers, so step 3 never runs.
- `InitEditorData(null)` is null-safe; the Project Settings page still shows **Adaptive Performance** with the toggle off and nothing else.
- Clicking that toggle calls `EditorUtilities.EnableAPModule(true)`, which runs `PackageManager.Client.Add("com.unity.modules.adaptiveperformance")` and recreates the settings. This is a manual action; Docs warn against it.
- The other asset-creating paths are UI-driven only: `AdaptivePerformancePackageInitializationBootstrap` (called from the loader settings inspector's `OnEnable`), the Build Profile Adaptive Performance toggle/provider UI (on a change event), and `AdaptivePerformancePackageMetadataStore.AssignLoader`. `SimulatorProviderSettings.GetSettings()` creates an in-memory instance only. The build processors (`AdaptivePerformanceGeneralBuildProcessor`, `BasicProviderBuildProcess`) read settings and return when there are none; they create no assets. The module has no `[InitializeOnLoad]` type; its only `AssetPostprocessor` (`AdaptivePerformanceLoaderInfoManager.AssetCallbacks`) just invokes a refresh callback.
- The Editor module DLL is part of the Editor and stays loaded whether the built-in module is enabled or not (the toggle above exists to re-add the module; the Inspector has a "built-in package … has been disabled" warning for components of disabled modules). The analysis above therefore does not rely on the DLL being unloaded.

### Why the App UI line stays

The plan first treated the `com.unity.dt.app-ui` line as dangling, because no `.meta` with guid `1b1c20d82303e4b5781c3ef50ac1449f` exists in the repository. That search missed packages. The first windowed-Editor open of this branch (task 4.1–4.3) re-added exactly the line from `main`, `    com.unity.dt.app-ui: {fileID: 11400000, guid: 1b1c20d82303e4b5781c3ef50ac1449f, type: 2}`, right after the `com.unity.addressableassets` line. The guid is `Library/PackageCache/com.unity.ai.inference@e760aa121ec7/Editor/Visualizer/App UI Settings.asset.meta`, a settings asset shipped in `com.unity.ai.inference` (which pulls in `com.unity.dt.app-ui`; `com.unity.ai.assistant` is in the manifest too). This matches the App UI code read earlier: `AppUIManager` finds a settings asset through `AssetDatabase.FindAssets("t:AppUISettings a:all")` (`a:all` includes packages), the asset is persistent, so `ApplySettings()` calls `EditorBuildSettings.AddConfigObject` and writes the line back. The line is therefore valid and stable, and removing it only makes every open rewrite `EditorBuildSettings.asset`.

### Evidence in other checkouts

- Main checkout `/Users/roman/Git/Chang`: untracked `Assets/Adaptive Performance/Settings/Basic Provider Settings.asset` (+ `.meta`) with the original guid `5ddd1e47…` (copied into this change's `reference/`, md5 `db2ee3c18c83f2a91c187b01db12aa7a` / `.meta` `18e7e215dc7d865e60be5da2ff5407cb`), and untracked `Chang.slnx`.
- Worktrees `fix-account-card-close`, `google-signin-android`: untracked Basic Provider copies with new guids, and untracked `<worktree>.slnx`. `.gitignore` already ignores `*.sln` and `*.csproj`, but not `*.slnx`, so this generated file shows up in `git status` of every opened checkout.

## Goals / Non-Goals

**Goals:**
- Adaptive Performance is not installed and has no settings in the repository.
- Every config object in `ProjectSettings/EditorBuildSettings.asset` resolves to an existing asset: tracked in the repository (`com.unity.addressableassets`) or shipped in a resolved package (`com.unity.dt.app-ui`).
- A fresh checkout opened in the windowed Editor (import finished, Project Settings opened) and quit leaves `git status --porcelain` empty, on the first and on the second open, apart from the known TextMesh Pro font rewrites (see Risks), and the Editor log has no `error CS`.

**Non-Goals:**
- Removing Mobile Notifications, Android Logcat or App UI.
- Fixing other Editor rewrites (TextMesh Pro dynamic fonts, Addressables settings) if they appear; they are reported, not fixed or committed (see Risks).

## Decisions

### Decision 1: Remove Adaptive Performance completely

Remove `com.unity.modules.adaptiveperformance` and `com.unity.feature.mobile` from `Packages/manifest.json`, add `"com.unity.mobile.android-logcat": "1.4.7"` and `"com.unity.mobile.notifications": "2.4.3"` (alphabetical position: after `com.unity.ide.visualstudio`, before `com.unity.multiplayer.center`). Delete `Assets/Adaptive Performance/` and `Assets/Adaptive Performance.meta`, and the three Adaptive Performance lines in `EditorBuildSettings.asset`.

Why: Roman's decision; nothing uses it; it removes the cause (the Editor code only creates assets while a loader asset with Adaptive Performance enabled exists) instead of feeding it the missing asset. Removal is not blocked: no package or module depends on `com.unity.modules.adaptiveperformance` other than `com.unity.adaptiveperformance`, and nothing depends on that other than the feature set.

Alternatives considered:
- **Commit the original Basic Provider asset (the previous plan).** Works (proven in the main checkout for months) but keeps an unused system and its settings. Kept only as the fallback (Decision 4).
- **Keep the module, delete only the settings.** Rejected: `com.unity.feature.mobile` would still install the samples package, and the loader asset absence alone would be enough, but leaving a half-installed system invites someone to click the toggle; Roman asked for full removal.
- **Remove Mobile Notifications and Android Logcat too.** Out of scope (not requested; Notifications has tracked settings files).

### Decision 2: Edit `packages-lock.json` by hand, consistently

Unity regenerates the lock on open, but a committed lock that already matches what Unity writes keeps the acceptance check clean. Edits:
- delete the entries `com.unity.adaptiveperformance`, `com.unity.feature.mobile`, `com.unity.modules.adaptiveperformance`;
- in `com.unity.mobile.android-logcat` and `com.unity.mobile.notifications` change `"depth": 1` to `"depth": 0` (everything else unchanged, entries stay where they are: the lock is sorted by name with the `com.unity.modules.*` block last);
- leave `com.unity.modules.subsystems` (still required by `com.unity.modules.xr`, depth stays 1).

A small read-only check (task 2.3) confirms the result: the JSON parses, every manifest dependency is a depth-0 lock entry with the same version, and every lock entry is either in the manifest or a dependency of another lock entry (no orphans). If the first Editor open still rewrites the lock, the rewrite is committed once and the check is repeated (task 6.1).

### Decision 3: Keep the App UI line (reversed)

First decided: drop `com.unity.dt.app-ui: {… guid: 1b1c20d8…}` as dangling; done in commit `f314e20b` (task 3.2). Reversed after the first acceptance open: the guid is a package asset and Unity writes the line back (see Context, "Why the App UI line stays"). The line stays exactly as on `main`, so `m_configObjects` holds `com.unity.addressableassets` and `com.unity.dt.app-ui`, and `git diff origin/main -- ProjectSettings/EditorBuildSettings.asset` shows only the three Adaptive Performance lines removed. The fix commits `EditorBuildSettings.asset` as Unity wrote it on that open (the working tree already has the line back).

### Decision 4: Fallback if the removal does not hold

If the acceptance open recreates anything under `Assets/Adaptive Performance/`, re-adds an Adaptive Performance config object, or re-adds `com.unity.modules.adaptiveperformance` to the manifest, the analysis above is wrong. Then stop and report to Roman with the `git status` and diff; do not improvise. The fallback Roman can pick is the previous plan: restore the packages and the deleted files from `main`, commit `reference/Basic Provider Settings.asset` (+ `.meta`, guid `5ddd1e47c67e14d84b0411595242fa8f`) at `Assets/Adaptive Performance/Settings/` (the original, never a fresh Unity copy), keep the App UI line (Decision 3). That is why `reference/` stays in the change until the acceptance check passes; it is deleted from the change before archive (task 7.2).

### Decision 5: Ignore `*.slnx`

`com.unity.ide.rider` / `com.unity.ide.visualstudio` generate `<checkout>.slnx` on Editor open, like the already-ignored `*.sln` and `*.csproj`. Without the ignore rule the required clean `git status --porcelain` is impossible. One line in `.gitignore` after `*.sln`.

### Decision 6: Build check, no staging deploy

No Adaptive Performance loader was enabled, no runtime code reads it, and the settings had no effect on the player. Because the package and module set changes, one local WebGL build in the windowed Editor checks that the build pipeline still succeeds and the page loads, and that the build recreates nothing under `Assets/Adaptive Performance/`. A staging deploy is not planned (no runtime change); Roman can ask for one (Open Questions).

Docs: `Docs/build-and-deploy.md` (package note after the "Main dependencies" table) and `Docs/known-issues.md` (unused packages line). `Docs/architecture.md` does not apply (no code).

## Risks / Trade-offs

- [Unity rewrites `Packages/packages-lock.json` on the first open anyway (format or depth details)] → Commit Unity's rewrite once (it is the canonical form), then repeat the open/quit check (task 6.1).
- [Other files change on open: TextMesh Pro dynamic font assets, Addressables settings, `ProjectSettings/*` reserialized] → Seen in other checkouts, not caused by this change. If such files appear, record them and report to Roman instead of committing them here.
- [Observed on the first acceptance open: Unity rewrote the 9 TextMesh Pro SDF font assets in `Assets/Project/Fonts/Resources/Fonts & Materials/` (`Charmonman-Bold SDF.asset`, `NotoSansThaiLooped-Bold/Medium/Regular/SemiBold SDF.asset`, `Prompt-Bold/Medium/Regular/SemiBold SDF.asset`), about 9900 deleted lines: the dynamic atlas data is cleared] → Pre-existing Editor behavior, out of scope. Not fixed or committed here; reported to Roman as a separate issue. The agent restores them with `git restore` before the second open so that check has a clean baseline; if the second open rewrites them again, they are the only allowed entries in `git status --porcelain`, listed in the report and restored afterwards.
- [Someone clicks **Enable Adaptive Performance** in Project Settings] → It re-adds the module and creates settings. Docs warn against it; the change would show in `git status` and review.
- [Other checkouts have untracked Adaptive Performance files] → After merging `main` the tracked files are deleted but the untracked Basic Provider copy stays in `Assets/Adaptive Performance/Settings/`. Owners delete the folder with Unity closed (Migration Plan). Nothing is lost: all of it is generated defaults.
- [A checkout with Unity open during the merge] → Unity may write the old settings back. Close Unity before merging `main`.
- [WebGL build differs slightly] → The Adaptive Performance module and its empty general settings are no longer part of the build. No behavior change; checked by the local WebGL build.

## Migration Plan

1. Land the change on `main` through the PR (merging is Roman's step).
2. Main checkout `/Users/roman/Git/Chang`, worktrees `fix-account-card-close`, `google-signin-android` and any other checkout with an untracked `Assets/Adaptive Performance/Settings/Basic Provider Settings.asset`: close Unity; if `ProjectSettings/EditorBuildSettings.asset` is modified, `git restore` it; merge or pull `main`; then delete the leftover `Assets/Adaptive Performance/` folder and `Assets/Adaptive Performance.meta` if they are still there (only untracked generated files remain). Done by the agent or owner of each checkout, not by this change.
3. Rollback: revert the commit. Unity reinstalls the packages on the next open and the old behavior (stray Basic Provider file on first open) comes back; no data is affected.

## Open Questions

- Should Mobile Notifications and Android Logcat (unused in code) be removed too? Separate change if yes.
- Staging deploy check: not planned since nothing changes at runtime. Roman can ask for one.
- `*.slnx` in `.gitignore` is added here because the clean `git status` check needs it; Roman can veto it, and then the check excludes `<worktree>.slnx`.

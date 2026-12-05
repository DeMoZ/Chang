# Proposal

## Why

Since the Unity 6.3.12f1 upgrade (commit `e23bf123`), `ProjectSettings/EditorBuildSettings.asset` points the config object `com.unity.adaptivePerformance.basic.provider_settings` at guid `5ddd1e47c67e14d84b0411595242fa8f`, but the asset with that guid was never committed. On every first Editor open of a checkout, the Adaptive Performance Editor code creates an untracked `Assets/Adaptive Performance/Settings/Basic Provider Settings.asset` (+ `.meta`) with a new random guid and, when the project is saved, rewrites `EditorBuildSettings.asset` to that guid. Every Orca worktree ends up with stray files that agents must avoid committing, and each worktree's rewrite is different, so they conflict. There is no GitHub issue for it.

Adaptive Performance itself is unused: no script references it, no loader is enabled for any platform, and Docs already list it as "installed but unused". Roman decided (2026-12-05) to remove it from the project instead of committing the missing asset. The plan first also dropped the `com.unity.dt.app-ui` config object as dangling; the first windowed-Editor open showed that premise was wrong (its guid is a package asset, see design.md Decision 3), so that line stays as on `main`.

## What Changes

- **Remove Adaptive Performance from the packages.** In `Packages/manifest.json`, remove `com.unity.modules.adaptiveperformance` and replace the feature set `com.unity.feature.mobile` (which pulls in `com.unity.adaptiveperformance` 6.0.0) with the two other packages it brings: `com.unity.mobile.android-logcat` 1.4.7 and `com.unity.mobile.notifications` 2.4.3, the exact versions already in `Packages/packages-lock.json`. Edit `Packages/packages-lock.json` by hand to match (drop the three orphaned entries, make the two mobile packages direct).
- **Remove the Adaptive Performance settings.** Delete `Assets/Adaptive Performance/` with all its files and `.meta` files (`AdaptivePerformanceGeneralSettings.asset`, `Settings/Simulator Provider Settings.asset`) and the folder `.meta` `Assets/Adaptive Performance.meta`. In `ProjectSettings/EditorBuildSettings.asset`, remove the three `com.unity.adaptiveperformance*` / `com.unity.adaptivePerformance*` config objects.
- **Keep the App UI config object.** The `com.unity.dt.app-ui` line (guid `1b1c20d82303e4b5781c3ef50ac1449f`) stays in `ProjectSettings/EditorBuildSettings.asset` exactly as on `main`: the guid belongs to `App UI Settings.asset` shipped inside the `com.unity.ai.inference` package (`Editor/Visualizer/`), and Unity writes the line back on open when it is missing. The first commit of this branch removed it; a follow-up commit restores it.
- **Ignore the generated `.slnx` solution file.** Add `*.slnx` to `.gitignore` next to `*.sln`: the IDE packages generate `<checkout>.slnx` on every Editor open (seen in the main checkout and in the `fix-account-card-close` and `google-signin-android` worktrees), and the acceptance check requires a clean `git status`.
- **Docs:** `Docs/build-and-deploy.md` and `Docs/known-issues.md` no longer list Adaptive Performance as an installed package; `build-and-deploy.md` says it was removed and must not be turned back on from Project Settings.
- The Basic Provider Settings asset is **not** committed. Decision 3 from Roman ("use the original asset, guid `5ddd1e47…`, where one is still needed") is moot because no Adaptive Performance asset is needed after the removal. The original asset stays in this change's `reference/` folder only for the fallback in design.md (Decision 4) and is deleted from the change before archive.

Out of scope:
- Removing Mobile Notifications or Android Logcat (also unused in code). They stay as direct packages with unchanged versions; removing them, together with their tracked settings `ProjectSettings/NotificationsSettings.asset` and `Assets/Editor/com.unity.mobile.notifications/`, would be a separate change.
- Removing `com.unity.dt.app-ui` (it comes in through `com.unity.ai.inference`) or creating App UI settings.
- Other files the Editor may rewrite on open (for example TextMesh Pro dynamic font assets or Addressables settings, seen modified in other checkouts). If the acceptance check shows them, they are reported to Roman, not fixed or committed here. The first acceptance open did rewrite the 9 TextMesh Pro SDF font assets in `Assets/Project/Fonts/Resources/Fonts & Materials/` (Charmonman-Bold, NotoSansThaiLooped-Bold/Medium/Regular/SemiBold, Prompt-Bold/Medium/Regular/SemiBold; dynamic atlas data cleared, about 9900 lines deleted). That is a separate issue for Roman; the acceptance restores them with `git restore` and treats them as known.
- Cleaning the stray untracked copies in other worktrees and in the main checkout. Their owners do that when they merge `main` (see design.md, Migration Plan).
- Any runtime behavior. No Adaptive Performance loader was enabled for any platform, so the built game does not change.

## Capabilities

### New Capabilities
- `editor-settings-assets`: the project does not install Adaptive Performance, every config object that `ProjectSettings/EditorBuildSettings.asset` references resolves to an existing asset (tracked in the repository or shipped in a resolved package), and opening a fresh checkout in the Unity Editor and quitting leaves `git status` clean.

### Modified Capabilities
- None.

## Impact

- `Packages/manifest.json`, `Packages/packages-lock.json`: package set changes as above.
- Deleted: `Assets/Adaptive Performance.meta`, `Assets/Adaptive Performance/AdaptivePerformanceGeneralSettings.asset` (+ `.meta`), `Assets/Adaptive Performance/Settings.meta`, `Assets/Adaptive Performance/Settings/Simulator Provider Settings.asset` (+ `.meta`).
- `ProjectSettings/EditorBuildSettings.asset`: the three Adaptive Performance `m_configObjects` lines removed; `com.unity.addressableassets` and `com.unity.dt.app-ui` stay unchanged from `main`.
- `.gitignore`: `*.slnx` added.
- Docs: `Docs/build-and-deploy.md` (package note), `Docs/known-issues.md` (unused packages line).
- Other checkouts: those with an untracked `Assets/Adaptive Performance/Settings/Basic Provider Settings.asset` (main checkout, `fix-account-card-close`, `google-signin-android`) must delete the leftover `Assets/Adaptive Performance/` folder with Unity closed after merging `main`.
- No code, scenes, Addressables content or runtime behavior change. WebGL builds no longer include the Adaptive Performance module or its (empty) settings.

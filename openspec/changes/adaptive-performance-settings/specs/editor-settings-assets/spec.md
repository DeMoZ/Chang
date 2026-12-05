# Spec Delta

## Purpose

Keeps the repository stable when the project is opened in the Unity Editor: the unused Adaptive Performance system is not installed, every config object the Editor configuration points to is committed, and opening any checkout does not create or rewrite project files.

## ADDED Requirements

### Requirement: Adaptive Performance is not installed
`Packages/manifest.json` SHALL NOT list `com.unity.modules.adaptiveperformance` or `com.unity.feature.mobile`, and `Packages/packages-lock.json` SHALL NOT contain `com.unity.adaptiveperformance`, `com.unity.modules.adaptiveperformance` or `com.unity.feature.mobile`. The other packages of the former feature set SHALL stay installed as direct dependencies at their previously resolved versions.

#### Scenario: Manifest has no Adaptive Performance
- **WHEN** `Packages/manifest.json` and `Packages/packages-lock.json` are searched for `adaptiveperformance` and `com.unity.feature.mobile` (case-insensitive)
- **THEN** there is no match

#### Scenario: Mobile packages stay
- **WHEN** `Packages/manifest.json` is read
- **THEN** it lists `"com.unity.mobile.android-logcat": "1.4.7"` and `"com.unity.mobile.notifications": "2.4.3"`, and `Packages/packages-lock.json` has both entries with `"depth": 0` and the same versions

#### Scenario: Lock file is consistent with the manifest
- **WHEN** the lock is checked against the manifest
- **THEN** every manifest dependency is a lock entry with `"depth": 0` and the same version, and every other lock entry is a dependency of at least one lock entry

### Requirement: No Adaptive Performance settings in the repository
The repository SHALL NOT contain `Assets/Adaptive Performance/` or `Assets/Adaptive Performance.meta`, and `ProjectSettings/EditorBuildSettings.asset` SHALL NOT contain a config object whose key starts with `com.unity.adaptiveperformance` or `com.unity.adaptivePerformance`.

#### Scenario: Settings folder is gone
- **WHEN** `git ls-files "Assets/Adaptive Performance" "Assets/Adaptive Performance.meta"` runs on the branch
- **THEN** it prints nothing

#### Scenario: No Adaptive Performance config objects
- **WHEN** `ProjectSettings/EditorBuildSettings.asset` is searched for `adaptiveperformance` (case-insensitive)
- **THEN** there is no match

### Requirement: Every Editor config object resolves to a tracked asset
Every entry under `m_configObjects` in `ProjectSettings/EditorBuildSettings.asset` SHALL reference a guid held by exactly one tracked `.meta` file.

#### Scenario: Dangling App UI entry is removed
- **WHEN** `ProjectSettings/EditorBuildSettings.asset` is read
- **THEN** `m_configObjects` contains only `com.unity.addressableassets`, and `com.unity.dt.app-ui` and guid `1b1c20d82303e4b5781c3ef50ac1449f` do not appear

#### Scenario: Remaining config object guids are tracked
- **WHEN** each guid under `m_configObjects` is searched for with `git grep -l "guid: <guid>" -- '*.meta'`
- **THEN** each guid is found in exactly one tracked `.meta` file

### Requirement: Opening a fresh checkout leaves the working tree clean
Opening a fresh checkout (no `Library/` folder) in the windowed Unity Editor 6000.3.12f1, letting the import finish, opening Project Settings, and quitting SHALL leave `git status --porcelain` empty, and the project SHALL compile without errors.

#### Scenario: First open of a fresh worktree
- **WHEN** a fresh worktree of the branch, with no `Library/` folder and initialized submodules, is opened in the windowed Unity Editor (never batch mode, never `-nographics`), the import finishes, Edit > Project Settings is opened including its Adaptive Performance page, and the Editor is quit
- **THEN** `git status --porcelain` prints nothing, no `Assets/Adaptive Performance/` folder exists on disk, and the Editor log of that session has no line containing `error CS`

#### Scenario: Second open of the same worktree
- **WHEN** the same worktree is opened again in the windowed Editor, Project Settings is opened, and the Editor is quit
- **THEN** `git status --porcelain` still prints nothing and the Editor log of that session has no line containing `error CS`

### Requirement: The built game does not change
Removing Adaptive Performance SHALL NOT change runtime behavior: no Adaptive Performance loader was enabled for any platform before the change, and the WebGL build SHALL still succeed.

#### Scenario: Local WebGL build succeeds
- **WHEN** a WebGL build is made in the windowed Editor to a folder outside the repository
- **THEN** the build succeeds, the page loads in a local browser to the first game screen, and `Assets/Adaptive Performance/` is not recreated

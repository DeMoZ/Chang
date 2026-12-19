# editor-settings-assets Specification

## Purpose
Keeps the repository stable when the project is opened in the Unity Editor: the unused Adaptive Performance system is not installed, every config object the Editor configuration points to resolves to an existing asset, and opening any checkout does not create or rewrite project files that this change owns.

## Requirements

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

### Requirement: Every Editor config object resolves to an existing asset
Every entry under `m_configObjects` in `ProjectSettings/EditorBuildSettings.asset` SHALL reference a guid held by exactly one `.meta` file that is either tracked in the repository or part of a package resolved in `Packages/packages-lock.json`. Apart from the removed Adaptive Performance entries, `m_configObjects` SHALL stay as on `main`: `com.unity.addressableassets` and `com.unity.dt.app-ui`.

#### Scenario: Config objects are main's minus Adaptive Performance
- **WHEN** `ProjectSettings/EditorBuildSettings.asset` is read
- **THEN** `m_configObjects` contains exactly `com.unity.addressableassets: {fileID: 11400000, guid: 50dd67525ecf84da0b2d49fe485eab9b, type: 2}` followed by `com.unity.dt.app-ui: {fileID: 11400000, guid: 1b1c20d82303e4b5781c3ef50ac1449f, type: 2}`, no key containing `adaptiveperformance` (case-insensitive), and `git diff origin/main -- ProjectSettings/EditorBuildSettings.asset` shows only the three Adaptive Performance lines removed and no added line

#### Scenario: Addressables config object is tracked
- **WHEN** `git grep -l "guid: 50dd67525ecf84da0b2d49fe485eab9b" -- '*.meta'` runs
- **THEN** it prints exactly `Assets/AddressableAssetsData/DefaultObject.asset.meta`

#### Scenario: App UI config object is a package asset
- **WHEN** the `.meta` files under `Library/PackageCache` of an opened checkout are searched for `1b1c20d82303e4b5781c3ef50ac1449f`
- **THEN** exactly one matches, `com.unity.ai.inference@<hash>/Editor/Visualizer/App UI Settings.asset.meta`, and `Packages/packages-lock.json` lists `com.unity.ai.inference` with `"depth": 0`

### Requirement: Opening a fresh checkout leaves the working tree clean
Opening a fresh checkout (no `Library/` folder) in the windowed Unity Editor 6000.3.12f1, letting the import finish, opening Project Settings, and quitting SHALL leave `git status --porcelain` empty, and the project SHALL compile without errors. There is no exception for TextMesh Pro font assets: the dynamic font assets are stored fully cleared and the Editor leaves them unchanged (see the `dynamic-font-assets` capability).

#### Scenario: First open of a fresh worktree
- **WHEN** a fresh worktree of the branch, with no `Library/` folder and initialized submodules, is opened in the windowed Unity Editor (never batch mode, never `-nographics`), the import finishes, Edit > Project Settings is opened including its Adaptive Performance page, and the Editor is quit
- **THEN** `git status --porcelain` prints nothing, `ProjectSettings/EditorBuildSettings.asset`, `Packages/manifest.json` and `Packages/packages-lock.json` are unchanged, no `Assets/Adaptive Performance/` folder exists on disk, and the Editor log of that session has no line containing `error CS`

#### Scenario: Second open of the same worktree
- **WHEN** the same worktree is opened again in the windowed Editor, Project Settings is opened, and the Editor is quit
- **THEN** `git status --porcelain` still prints nothing, and the Editor log of that session has no line containing `error CS`

#### Scenario: Known font rewrites are reported, not committed
- **WHEN** an open and quit of the Editor is checked for the 9 TextMesh Pro SDF font assets in `Assets/Project/Fonts/Resources/Fonts & Materials/` (`Charmonman-Bold`, `NotoSansThaiLooped-Bold`, `-Medium`, `-Regular`, `-SemiBold`, `Prompt-Bold`, `-Medium`, `-Regular`, `-SemiBold` `SDF.asset`) and `Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF - Fallback.asset`
- **THEN** none of them is modified; a modified one is a regression of the `dynamic-font-assets` capability, which is reported and never committed as is

### Requirement: The built game does not change
Removing Adaptive Performance SHALL NOT change runtime behavior: no Adaptive Performance loader was enabled for any platform before the change, and the WebGL build SHALL still succeed.

#### Scenario: Local WebGL build succeeds
- **WHEN** a WebGL build is made in the windowed Editor to a folder outside the repository
- **THEN** the build succeeds, the page loads in a local browser to the first game screen, and `Assets/Adaptive Performance/` is not recreated

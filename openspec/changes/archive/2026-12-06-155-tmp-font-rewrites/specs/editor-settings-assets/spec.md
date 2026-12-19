# Spec Delta

## MODIFIED Requirements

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

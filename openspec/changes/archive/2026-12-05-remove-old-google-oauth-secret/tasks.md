# Tasks

Notes for the executor:

- Never open or print any file under `Assets/Project/Scripts/Utilities/ChangExternal/` except `.meta` files and `README.md`; check secret files by name and size only.
- One git command per call; check the branch (`git status -sb`) before every git command that changes anything. Never push or merge to `main` in either repo; PR merges are Roman's command blocks.
- No automated tests: the change only deletes data files that no code reads, so there is no behavior to assert. Verification is the `git ls-files` / `grep` checks, the Unity compile check and the Google Sheets import run below.
- ChangExternal has no `openspec/`, so the global `pre-commit` hook refuses an agent commit there (design.md → Risks). Who runs task 2.4 (and therefore 2.1–2.3) is Roman's choice: (a) Roman runs them from command blocks, or (b) a separate session after `openspec init` in ChangExternal.

## 1. Owner: old OAuth client

- [x] 1.1 Roman deletes the OAuth client of type **Desktop** named "Chang" in Google Cloud Console (project "Chang") → APIs & Services → Credentials, after checking it is not the Web client "KruChaang Web" used by Google sign-in; verify the Credentials list no longer shows the Desktop client "Chang" and "KruChaang Web" is still there

## 2. ChangExternal: remove `Depricated/`

- [x] 2.1 In the submodule (`Assets/Project/Scripts/Utilities/ChangExternal`): `git fetch origin`, then create branch `DeMoZ/remove-depricated` from `origin/main`; verify `git status -sb` shows the new branch at `origin/main` with a clean tree
- [x] 2.2 First save the 9 GUIDs of the removed `.meta` files for check 3.2 (`grep -rh '^guid:' --include='*.meta' Depricated Depricated.meta` in the submodule, `.meta` files only, saved to the scratchpad), then `git rm -r Depricated Depricated.meta`; verify `git status -sb` lists exactly 15 staged deletions (14 under `Depricated/` + `Depricated.meta`) and nothing else
- [x] 2.3 Verify the files that stay: `git ls-files` in the submodule shows no `Depricated` path and still lists `chang_gcloudconsole_credentials.json`, `ThaiVocabularyAndSentences_ids.json`, `api_textToSpeech.json`, `AndroidKeystore/developer.keystore`, `README.md` and their `.meta` files; `ls Depricated` reports no such directory
- [x] 2.4 Commit in the submodule with message `Remove deprecated Google OAuth client files and old spreadsheet ids` (English, no AI attribution); verify `git diff --cached --stat` before the commit shows only the 15 deletions and `git log --oneline -1` shows the commit
  - Agent commit refused by the global pre-commit hook (no OpenSpec root in ChangExternal); Roman chose option (a) and made the commit himself from a command block (3b9257c).
- [x] 2.5 Push `DeMoZ/remove-depricated` to `origin` and open a PR to ChangExternal `main` (`gh pr create` in the submodule); verify `gh pr view` shows the PR open against `main` with 15 deleted files
- [x] 2.6 Roman merges the ChangExternal PR (his command block, merge commit); verify `gh pr view` reports it merged and `git fetch origin` then `git ls-tree -r --name-only origin/main` in the submodule shows no `Depricated` path

## 3. Chang: submodule pointer and dead line

- [x] 3.1 Start only after 2.6. In the submodule: `git checkout --detach origin/main` (the merged commit); verify `git status -sb` in Chang (worktree root, branch `DeMoZ/changexternal-remove-old-secret`) shows `Assets/Project/Scripts/Utilities/ChangExternal` as modified (new commits) and `git submodule status` shows the new hash, which `git branch -r --contains <hash>` in the submodule lists under `origin/main`
- [x] 3.2 Verify no references remain in Chang: `grep -rIl -i -e depricated/ -e gcloud_client -e client_secret -e TokenResponse -e ThaiVocabularyFood -e Joyful Assets Docs ProjectSettings` (excluding `ChangExternal/` and `Assets/Packages/`) finds at most `UtilitiesConstants.cs` (until 3.3); the 9 GUIDs saved in 2.2 are not found by `grep -r` in `Assets/` and `ProjectSettings/`
- [x] 3.3 Optional, only if Roman agreed: remove the line `// public static string SecretFileName = "gcloud_client_secret.json";` from `Assets/Project/Scripts/Utilities/UtilitiesConstants.cs`; verify `git diff` shows exactly one removed line and no whitespace noise. If Roman declined, tick it with the note "skipped by owner"
- [x] 3.4 Docs: confirm no `Docs/` page needs a change (`Docs/getting-started.md` ChangExternal row and `Docs/content-pipeline.md` still accurate); verify `grep -rn -i depricated Docs` finds only the unrelated `ConfigsDepricated` lines in `Docs/known-issues.md`

## 4. Integration checks (Unity)

- [x] 4.1 Roman opens the project from this worktree in Unity; verify the Console shows no compile errors and no missing-asset or orphan `.meta` warnings for `ChangExternal`, and the `Depricated` folder is gone from the Project window
- [x] 4.2 Roman runs one Google Sheets import (Chang import menu, `SheetsToConfigMenu`; a TTS run is optional, its key file is untouched); verify the import finds `chang_gcloudconsole_credentials.json` and `ThaiVocabularyAndSentences_ids.json` (no "Error loading credentials" / "Error loading spreadsheet ID" in the Console). Do not commit any re-imported content assets from this run
  - Done by the agent on 2026-12-05 at Roman's request (window Editor, WebGL target, Library cloned from another worktree). 4.1: recompile clean (`compilationFailed: false`), no `ChangExternal` or orphan `.meta` warnings, `AssetDatabase.IsValidFolder(".../ChangExternal/Depricated")` is false, ChangExternal lists only AndroidKeystore, `developer.keystore`, `api_textToSpeech.json`, `chang_gcloudconsole_credentials.json`, `README.md`, `ThaiVocabularyAndSentences_ids.json`. 4.2: `SpreadSheetInfoProvider` (the loader behind every Sheets import) with `ThaiVocabularyAndSentences_ids.json` and `chang_gcloudconsole_credentials.json` ran `InitAsync` + `GetBookAsync`: 24 sheets read, no "Error loading" lines; no content asset changed (Unity font/settings noise reverted).

## 5. Chang commit and PR

- [x] 5.1 While this change is still active (the `pre-commit` hook needs it), stage only `Assets/Project/Scripts/Utilities/ChangExternal` (and `UtilitiesConstants.cs` if 3.3 was done) plus this change's `tasks.md`, and commit with message `Bump ChangExternal: remove deprecated Google OAuth files`; verify `git diff --cached --stat` lists only those paths before the commit

## Workflow follow-up

- After the review is clean: `/opsx:archive` this change (no spec sync: `skip_specs: true`), commit the archive (only `openspec/` paths), push the branch and open the Chang PR to `main` with `gh pr create`.
- Roman merges the Chang PR (his command block). Other local clones drop the files on their next `git submodule update`.

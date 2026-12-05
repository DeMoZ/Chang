# Design

## Context

See proposal.md for the motivation. Current state (checked by file names and `grep` only; no secret file was opened):

- ChangExternal is a private submodule at `Assets/Project/Scripts/Utilities/ChangExternal` (`git@github.com:DeMoZ/ChangExternal.git`, default branch `main`). Chang `main` points at `6dc2591` (= `origin/main`).
- Tracked files under `Depricated/` (14) plus `Depricated.meta` at the submodule root:
  - `gcloud_client_secret.json` — secret of the old Desktop OAuth client "Chang";
  - `gcloud_client_token.json/Google.Apis.Auth.OAuth2.Responses.TokenResponse-user` and `ThaiVocabularyAndSentences_gcloud_client_token.json/Google.Apis.Auth.OAuth2.Responses.TokenResponse-user` — OAuth tokens issued to that client;
  - `ThaiVocabularyFood_ids.json`, `ids_ThaiVocabularyFood.json`, `ids_Level 1-2 Vocabulary by Joyful Thai.json` — old spreadsheet ids;
  - the `.meta` file of each of the above (incl. the two token folders).
- Files that stay at the submodule root: `chang_gcloudconsole_credentials.json` (service account, Google Sheets import), `ThaiVocabularyAndSentences_ids.json` (spreadsheet id), `api_textToSpeech.json` (TTS), `AndroidKeystore/`, `README.md`, and their `.meta` files.
- Code that reads ChangExternal (all Editor-only):
  - `Utilities/Editor/GoogleSheets/{Vocabulary,Sentences,VocabularyBook,SentencesBook}SheetsProcess.cs` → `chang_gcloudconsole_credentials.json` and `{_language}VocabularyAndSentences_ids.json`, resolved in `SpreadSheetInfoProvider.cs` via `Path.Combine(Application.dataPath, UtilitiesConstants.RelativePath, <file>)`;
  - `Utilities/Editor/TextToSpeechService.cs` → `api_textToSpeech.json`.
  - `UtilitiesConstants.RelativePath = "Project/Scripts/Utilities/ChangExternal"` stays.
- References to the removed files outside ChangExternal: only the commented-out line in `Assets/Project/Scripts/Utilities/UtilitiesConstants.cs` and mentions in the archived change `2026-12-05-google-signin-client-id` (history, left as is). A match of `TokenResponse` in `Assets/Packages/Google.Apis.Auth.1.68.0/.../Google.Apis.Auth.xml` is the library's API docs, unrelated.
- The 9 Unity GUIDs from the `Depricated` `.meta` files are not referenced in `Assets/` or `ProjectSettings/` outside ChangExternal. The files are outside `Resources/` and not Addressables, so they never shipped in a build.
- The architecture rules of `Docs/architecture.md` (screens, installers) are not touched: no runtime code changes.

## Goals / Non-Goals

**Goals:**
- The ChangExternal `main` tree and Chang's submodule pointer no longer contain the old OAuth secret, its tokens or the dead id files.
- Chang keeps importing Google Sheets and generating TTS exactly as before.

**Non-Goals:**
- Removing the secret from ChangExternal git history (no `filter-repo`, no force push).
- Any change to the files that stay or to the Google sign-in Web client.

## Decisions

1. **Neutralize the secret by deleting the OAuth client, not by rewriting history.** The repo is private and the client is unused; once Roman deletes the Desktop client "Chang" in Google Cloud, the secret and the refresh tokens in history are dead. Alternative — `git filter-repo` plus force push of ChangExternal and re-pinning every Chang commit's submodule pointer: breaks old Chang commits' pointers and needs a force push (owner-only, forbidden for agents). Rejected.
2. **Remove the whole `Depricated/` folder with its `.meta` files** (`git rm -r Depricated Depricated.meta`). Deleting only the secret would leave the tokens and an orphan folder `.meta`. Alternative — keep the id files: they point to old sheets no code reads. Rejected.
3. **Two PRs, ChangExternal first.** ChangExternal PR `DeMoZ/remove-depricated` → `main`; after Roman merges it, Chang moves the pointer to the resulting `origin/main` commit. A pointer to an unmerged feature-branch commit is avoided because it can disappear if that branch is deleted. Alternative — one Chang PR pointing at the feature branch: rejected for that reason.
4. **The commented-out `SecretFileName` line is an optional task.** It is dead code naming the removed file; removing it is a one-line diff in `UtilitiesConstants.cs`. Kept optional because Roman has not agreed yet; with or without it the change is complete.
5. **No automated tests.** The change deletes data files no code reads; there is no behavior to assert. Verification is by `git ls-files`, `grep`, a Unity compile check and one Google Sheets import run (see tasks.md).
6. **Docs pages:** none change. `Docs/getting-started.md` ("Google API keys, spreadsheet ids, Android keystore") and `Docs/content-pipeline.md` stay accurate.

## Risks / Trade-offs

- [The global git `pre-commit` hook refuses an agent commit outside `openspec/` unless the repo's OpenSpec root has an active change with `tasks.md`; ChangExternal has no `openspec/`] → Roman chooses: (a) Roman runs the ChangExternal branch/rm/commit/push himself from command blocks (recommended: 4 short commands, nothing added to the private repo); (b) the ChangExternal part runs in a separate session after `openspec init` in ChangExternal (adds an `openspec/` folder to the private repo; not recommended). The Chang commits are covered by this change.
- [Deleting the wrong OAuth client in Google Cloud would break Google sign-in] → delete only the client of type **Desktop** named "Chang"; the sign-in client is the Web client "KruChaang Web". Check the type and name in Google Cloud Console → APIs & Services → Credentials before deleting.
- [The secret and tokens remain in ChangExternal history and in other local clones until they update] → harmless once the OAuth client is deleted; other clones drop the files on `git submodule update`.
- [Unity reports missing assets after the removal] → not expected: no GUID references; the folder `.meta` is removed together with the folder, so no orphan meta warning.
- [Chang pointer moved before the ChangExternal PR is merged] → tasks order: the pointer task starts only after `origin/main` of ChangExternal contains the removal commit.

## Migration Plan

1. Roman deletes the Desktop OAuth client "Chang" in Google Cloud (any time; independent of git).
2. ChangExternal PR (branch from `origin/main`, remove, commit, push, PR) → Roman merges.
3. Chang: fetch the submodule, check out the merged `origin/main` commit, stage the pointer (and optionally `UtilitiesConstants.cs`), verify, archive the change, commit, push, PR → Roman merges.

Rollback: revert the ChangExternal merge commit and move Chang's pointer back to `6dc2591`. The deleted OAuth client can be restored in Google Cloud within its deletion grace period (about 30 days), if ever needed.

## Open Questions

- Who makes the ChangExternal commit: Roman (option a) or a separate session with OpenSpec in ChangExternal (option b)? Does not change the task list, only who runs tasks 2.x.
- Remove the commented-out `SecretFileName` line from `UtilitiesConstants.cs` (task 3.3)? Yes/no only toggles that task.

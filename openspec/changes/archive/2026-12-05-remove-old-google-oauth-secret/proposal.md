# Proposal

## Why

The private `ChangExternal` submodule still tracks a `Depricated/` folder with the client secret of the old Desktop OAuth client "Chang" (Google Cloud project "Chang", created 2024), two OAuth token files issued to it, and old spreadsheet-id files. Nothing in Chang uses them. The follow-up listed in the archived change `2026-12-05-google-signin-client-id` asks to remove them now that Google sign-in uses its own Web client.

No GitHub issue; the follow-up comes from `openspec/changes/archive/2026-12-05-google-signin-client-id/` (tasks.md "Workflow follow-up", design.md Risks).

## What Changes

- **ChangExternal** (private repo `DeMoZ/ChangExternal`, branch `main`): remove `Depricated/` (14 tracked files: secret, 2 token files, 3 old spreadsheet-id JSONs, their `.meta` files) and `Depricated.meta`, on a feature branch with a PR to `main`.
- **Chang**: move the submodule pointer `Assets/Project/Scripts/Utilities/ChangExternal` to the ChangExternal `main` commit that contains the removal.
- **Chang (optional, owner decides)**: drop the dead commented-out line `// public static string SecretFileName = "gcloud_client_secret.json";` from `Assets/Project/Scripts/Utilities/UtilitiesConstants.cs`.
- **Owner, outside git**: delete the old OAuth client "Chang" in Google Cloud. This is what makes the secret left in ChangExternal history harmless.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

None. No app or editor behavior changes; the change sets `skip_specs: true`.

## Impact

- Files: ChangExternal `Depricated/**`, `Depricated.meta`; Chang submodule pointer; optionally `UtilitiesConstants.cs`.
- Runtime and builds: none — the removed files are not loaded by any code, not under `Resources/`, not Addressables, and their GUIDs are not referenced.
- Editor tools: Google Sheets import and text-to-speech keep their files at the ChangExternal root (unchanged).
- Docs: no page changes (`Docs/getting-started.md` still describes ChangExternal correctly).

## Out of scope

- Rewriting ChangExternal git history or any force push: the secret stays in history and is neutralized by deleting the OAuth client.
- Rotating the service account key `chang_gcloudconsole_credentials.json`, `api_textToSpeech.json` or the Android keystore.
- Renaming the misspelled `Depricated` folders elsewhere in Chang (e.g. `ConfigsDepricated`, see `Docs/known-issues.md`).
- The Android OAuth client follow-up of Google sign-in.

# Design

## Context

### Version and build date

- **Version** = `PlayerSettings.bundleVersion`, stored in `ProjectSettings/ProjectSettings.asset` line `bundleVersion: 0.1.1` (unchanged across all dev deploys so far). It is `Application.version` in the player.
- **DMZ/Build Data Window** (`BuildWindow`, submodule `Assets/DMZ.Legacy.LoginScreen` → `BuildConfig/Editor/BuildWindow.cs`) shows the version and the last build date; **Increment version** adds 1 to the last dot-separated number (`0.1.1` → `0.1.2`) and saves the project settings. Nothing else.
- **Build date**: `OnBuildPreprocesses` (same submodule, `BuildConfig/Editor/`) runs before every player build and writes `BundleVersion` and `BuildDate = DateTime.Now` (format `yyyy-MM-dd HH:mm:ss`, local time of the build machine) into `Assets/Resources/BuildInfo/BuildInfo.asset` (generated, git-ignored). It logs `Set build version to <v>, build date to <date>` in the Editor console.
- **Where it is shown**: `ShowBuildVersion` (prefab `Assets/Project/Prefabs/Ui/BuildVersionData.prefab`, placed in the Bootstrap and Reboot scenes and in `ProfileView`) shows `build: <Application.version>` and `date: <BuildDate>` at the bottom of the login screen. It is drawn on the Unity canvas, so in the browser it is read from a screenshot, not from the DOM.
- **Build number check** (#104): `WebGLBuildVersion` (`Assets/Project/Scripts/Editor/Build/`) writes `version.json` = `{"version":"<bundleVersion>"}` next to `index.html`. The page (`Assets/WebGLTemplates/ChangPWA/index.html`, `checkBuildVersion`) has its own version baked in (`PRODUCT_VERSION`); on load and when the tab becomes visible it fetches `version.json` with `no-store`, and only if the versions **differ** it clears Cache Storage and reloads (once per deployed version per tab).
- **Catalog name**: Addressables `m_overridePlayerVersion: '[UnityEditor.PlayerSettings.bundleVersion]'`, so the remote catalog is `catalog_<bundleVersion>.json`, and the player build takes the catalog name from the last content build of the platform. The content must be built (Build & Release) **after** any version change and before the player build.
- **What production serves now (as of planning)** (checked 2026-12-05 with `curl`): `https://kruchaang.win/version.json` and `www.` → `{"version":"0.1.1"}`; `/privacy/` (the policy) and `/google-auth/` already return 200 and the start page has the privacy link. So an earlier 0.1.1 build with #131 is already on production; whether it has the Google client ID is not known. `dev.` and `staging.` answer 302 to Cloudflare Access.

### Environments (from `Docs/build-and-deploy.md` → Environments)

| Env | URL | CCD environment / badge | Access |
|---|---|---|---|
| dev | `https://dev.kruchaang.win/` | `dev` / `latest` | Cloudflare Access (Roman signs in) |
| staging | `https://staging.kruchaang.win/` | `staging` / `latest` (promotion only) | Cloudflare Access (Roman signs in) |
| prod | `https://kruchaang.win/` and `https://www.kruchaang.win/` | `production` / `live` (promotion only) | public |

- Privacy page: `https://<host>/privacy/` (`/privacy` and `/privacy/index.html` redirect there), deletion section `/privacy/#delete`; the start screen's **Privacy policy** link (`#unity-privacy`, `href="privacy/"`) is in the DOM before **Play**.
- Google popup returns to `https://<host>/google-auth/`.
- The client picks the environment by hostname (`AppEnvironment.cs`, `ProductionHosts` = `kruchaang.win`, `www.kruchaang.win`).

### Google sign-in on production: what is already confirmed

- Web client "KruChaang Web": JavaScript origins and redirect URIs for `kruchaang.win`, `www.kruchaang.win`, `staging.`, `dev.` (`Docs/save-and-auth.md` → Google → Owner setup step 2, done).
- One Web client ID for all environments, in `Assets/Project/Resources/GoogleSignInConfig.asset`; there is no per-environment client config (archived change `google-signin-client-id`, Decisions).
- Unity Authentication Google provider: set once; player accounts are shared by all Unity environments, so no production-specific setting.
- Consent screen published (In production) on 2026-12-05, Branding has the privacy link.
- Remote Config is not used by the code; Cloud Save data is per environment, so a Google account used on dev starts with empty progress on production (expected).
- **Not yet confirmed**: a sign-in by a Google account that is not a test user on `kruchaang.win` (privacy change task 9.3 note), and anything at all on staging and production with this build. These become checks in tasks.md, not open questions.

### Other

- This worktree's submodules (`Assets/DMZ.Legacy.LoginScreen` at d999d5f, `ChangExternal`) are not initialized yet (as of planning).
- Other sessions can run Build & Release to CCD `dev` and deploy to `dev` at any time.

## Goals / Non-Goals

**Goals:**
- The build of `main` 8ae9c1a5 (or 8ae9c1a5 + the version bump) runs on staging and production with Google sign-in and the privacy page, each environment checked on that exact build.

**Non-Goals:**
- Code or template changes, settings changes in Google Cloud, Unity Dashboard or Cloudflare (a failed check stops the release and goes to Roman).

## Decisions

1. **Follow the documented Release flow without shortcuts**: content Build & Release to dev → WebGL Release → deploy dev and check → promote to staging → deploy the same folder → check → Roman's OK → promote to production → deploy the same folder → check. Deploying to dev is part of that flow, and it is needed anyway: Build & Release moves dev's `latest` content to this build's catalog, so the client on dev should be this build (with a version bump, an older dev client would look for `catalog_0.1.1.json` and fail to load content).
2. **Version bump: decided by Roman on 2026-12-05 — bump `0.1.1` → `0.1.2`** (the options he chose from are kept below for the record).
   - Bump: matches the docs ("increment it for every release"); open production tabs and installed PWAs reload into the new build; `version.json` shows `0.1.2`, so each environment can be told apart from older 0.1.1 builds that other sessions deploy to dev; the catalog becomes `catalog_0.1.2.json`. Cost: one-line commit of `ProjectSettings.asset` plus the docs table; an open 0.1.1 tab that is not reloaded (hidden tab, until it becomes visible) cannot find `catalog_0.1.1.json` in the new `live` release and fails to load remote content until it reloads.
   - No bump: no repo change; but a player's open tab or installed PWA on `kruchaang.win` keeps the old 0.1.1 page (possibly without Google buttons) until a manual reload, and it loads the new `catalog_0.1.1.json` from the new `live` release. The build date is then the only way to tell builds apart.
   - There are no production players yet, so both are low risk; the bump gives the cleaner signal.
   - How: the same two calls as the **Increment version** button of DMZ/Build Data Window (`PlayerSettings.bundleVersion = "0.1.2"; AssetDatabase.SaveAssets();`), run by the agent through the Unity CLI (Decision 7), because the button is not a menu item.
3. **Identify the build by its build date, and by version when bumped.** The date is recorded from the Editor console line of `OnBuildPreprocesses` (or DMZ/Build Data Window → Last build date) right after the build, and compared with the screenshot of the login screen before every check. If it differs, the check stops (someone else deployed) and Roman is told.
4. **Promote only the content this release made.** `Chang/Content/Promote dev to staging` promotes whatever release dev's `latest` badge points to. Promote right after the dev check and first confirm that dev's `latest` is still this release (the Build & Release time in the console vs. Unity Cloud → CCD → dev → WebGL → Releases, or ask Roman). The promote log line (`release latest <id> (#n) → <id> (#m)`) is recorded so staging → production can be compared.
5. **The agent never runs wrangler deploys or the production promotion on its own**: deploys are Roman's command blocks; the production promotion (a menu item the agent runs through the Unity CLI, Decision 7) runs only after Roman's explicit OK.
6. **Browser checks in Orca's browser** (`orca tab create`, `orca screenshot`, `orca eval`, `orca click`/`mouse`): the game UI is a canvas, so buttons are found from screenshots and clicked by coordinates, or Roman clicks. The Google account choice in Google's popup is Roman's (the agent never types credentials). Production is checked from a fresh session (a new browser profile or after signing out) so the login screen shows.

7. **The agent runs the Unity Editor and its menu items itself** (Roman's decision, 2026-12-05) with the `unity` CLI (checked with `unity --help`, `unity command <name> --help`). Another Editor may be running for another worktree (seen: `army-quiz-ui`), so every call names this project with `--project-path /Users/roman/orca/workspaces/Chang/release-google-signin-prod` (written `--project-path <wt>` below); nothing is sent to another project's Editor.
   - Open: `unity open <wt> --build-target WebGL --until-ready` (after the submodules are initialized; the first open of a fresh worktree imports the whole Library and can take long). Then `unity status --project-path <wt> --until-ready --timeout 3600` shows `ready`.
   - Compile check: `unity recompile --project-path <wt> --timeout 600` reports no errors; `unity command --project-path <wt> console_status` has no compile-failure flag.
   - Build target: `unity command --project-path <wt> list_build_targets` / `get_player_settings` to read; if not WebGL, `unity command --project-path <wt> switch_build_target --target WebGL --confirm true`, then poll `switch_build_target_status` until `completed`.
   - Version: `unity command --project-path <wt> eval --code 'UnityEditor.PlayerSettings.bundleVersion = "0.1.2"; UnityEditor.AssetDatabase.SaveAssets(); return UnityEditor.PlayerSettings.bundleVersion;'`.
   - Menu items: `unity command --project-path <wt> --detach menu --path "<menu path>"`, then `unity job wait <job-id>`; the menu paths are `Chang/Content/Build & Release to dev`, `Chang/Build/WebGL Release`, `Chang/Content/Promote dev to staging`, `Chang/Content/Promote staging to production (live)`. The content items are `async void`, so the job ends before the work does: the result is read from the console.
   - Console: `unity command --project-path <wt> clear_console` before a step, then `unity command --project-path <wt> console --tail 200` (follow with `--since <cursor> --since_session <session>`) until the step's final line (`… done` or an error); `--level error` for errors only.
   - If the Editor cannot open (a dialog, licence, import error) or a command fails for a reason the agent cannot fix, the agent stops and asks Roman. RAM is tight with two Editors open: close this Editor (`unity close <wt>`) after task 4.2.
8. **Production waits for the #136 fix; rebuild without a new version** (Roman at task 4.1, 2026-12-05). Roman gave the production OK on condition that #136 (the Account card's X button does nothing) is fixed first; #135 may ship as is. The fix is a separate OpsX change on `DeMoZ/fix-account-card-close`, merged into `main` by Roman. This branch then merges `origin/main` (normal merge, no force), rebuilds the client, and repeats dev → staging before production (tasks.md → group 3b).
   - Content: re-run Build & Release and re-promote dev → staging only if the merged fix (or anything else that came with `main`) changes Addressables content; otherwise dev/staging keep CCD release #36 / #2 and production gets #2 promoted from staging.
   - Version stays `0.1.2`: no production player has 0.1.2 yet (production still serves 0.1.1, so production tabs are reloaded by the version check anyway), and the catalog name `catalog_0.1.2.json` stays valid for the unchanged content. Only dev/staging testers who still have the first 0.1.2 build open are not auto-reloaded; they reload by hand. The rebuild is told apart by its build date (first build 2026-12-05 15:46:58, the rebuild later), which every check compares.
   - Alternative considered: 0.1.3 for the rebuild. Rejected: it would force a content re-release and re-promotion only to rename the catalog, for no player benefit.

## Risks / Trade-offs

- [Another session releases content to dev or deploys to dev during this release] → Decision 3 and 4: compare build date and dev's `latest` release before each step; if they differ, redo Build & Release / build / deploy for dev before promoting.
- [Production is public; a broken build reaches players] → Roman's explicit OK after the staging checks; rollback is ready (Migration Plan).
- [Unity menu commands from a terminal need the Editor open on this worktree] → the agent opens it (Decision 7); a menu item sent without `--project-path` could reach another worktree's Editor, so the flag is always given.
- [The menu job returns before the async content release or promotion ends] → the console line is the result; never go on to the next step without it.
- [`ProjectSettings.asset` gets unrelated changes when Unity saves it] → the bump task checks the diff is exactly the `bundleVersion` line.
- [Google sign-in on production fails with `redirect_uri_mismatch` / origin error] → compare with `Docs/save-and-auth.md` → Owner setup step 2; Roman fixes the client in Google Cloud; no rebuild is needed.
- [Old open production tabs (no bump) keep the old page] → accepted when Roman chooses no bump; a reload fixes it.
- [Known issue #135 (no error text on a failed deletion) ships to production] → accepted by Roman at 4.1; noted in the PR. #136 is fixed before production (Decision 8).
- [Merging `origin/main` brings more than the #136 fix] → task 3.6 lists the incoming commits; anything that changes content forces the content re-release of 3.8.
- [Local files Unity rewrote (fonts, settings) get committed by mistake with the merge] → they are never staged; the merge is stopped and Roman asked if they block it.
- [The first 0.1.2 build stays open in a dev/staging tab] → same version, no auto-reload; checks use a fresh profile or reload and compare the build date.

## Migration Plan

- Rollback content: Unity Cloud → CCD → `production` → `WebGL` → move the `live` badge back to the previous release.
- Rollback client: Cloudflare → Workers & Pages → kruchaang → Deployments → **Rollback** on the previous production deployment. No rebuild. Same for staging/dev if needed.
- Keep `Builds/WebGL/Chang` (or a zip of it) until production is checked.

## Open Questions

- Resolved at 4.1 (2026-12-05): task 4.6 uses Roman's own Google account outside the test user list (its address is not written into the repo); #135 may ship; #136 must be fixed first (Decision 8).
- Resolved (2026-12-05): the #136 fix (PR #142) changes no Addressables content — `LoginView.prefab` is built into the player through `Bootstrap.unity` — so 3.8's content release and 3.12's promotion are skipped, unless the merge brings other content changes or 3.9 finds `StreamingAssets/aa` missing in the build output (then content is re-released and promoted).

## Docs

- `Docs/build-and-deploy.md`: the current version in Project settings (0.1.2, task 1.4); any correction to Release flow found during the release (for example, confirming that dev's `latest` is still this release before promoting).

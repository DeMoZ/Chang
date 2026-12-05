# Design

## Context

Motivation: proposal.md → Why. Requirements: `specs/content-release/spec.md`, `specs/build-info/spec.md`.

How content is found today (observed in code):

- `AppEnvironment` (`Assets/Project/Scripts/Game/Resources/AppEnvironment.cs`, game code, Assembly-CSharp) maps each environment to a badge and to bucket ids per platform: dev `latest`, staging `latest`, production `live`. Before the first scene it sets `CcdManager.EnvironmentName / BucketId / Badge`; the Addressables `Remote.LoadPath` is `https://<project-id>.client-api.unity3dusercontent.com/client_api/v1/environments/{CcdManager.EnvironmentName}/buckets/{CcdManager.BucketId}/release_by_badge/{CcdManager.Badge}/entry_by_path/content/?path=`. The badge is compiled into the client, not into the content catalog, so changing it needs a client rebuild but no content rebuild.
- `ContentRelease` (`Assets/Project/Scripts/Editor/Build/ContentRelease.cs`, Editor code):
  - **Build & Release to dev** calls `AddressableAssetSettings.BuildAndReleasePlayerContent()`. The profile is CCD **Automatic**, whose managed badge folder is mapped to `latest` in `CcdBuildEvents.UploadAndRelease` (Addressables 2.9.1); the package creates a release and skips the badge assignment for `latest` ("it always updates"). So the upload never assigns any other badge. The upload runs inside the awaited post-build event; a pre/post-build failure throws.
  - Menu items: **Build & Release to dev**, **Promote dev to staging**, **Promote staging to production (live)**; the two promote items call one generic `Promote(from, to)`.
  - **Promote** reads the source badge through the management API (`GET .../buckets/{bucket}/badges/{badge}`), posts `.../promote` with `from_release`, and assigns the target badge with `PUT .../badges` only when `toBadge != "latest"`.
- Tests: `Assets/Project/Tests/EditMode` (`Chang.Tests.EditMode`, `overrideReferences`, nunit only). The game and Editor code have no asmdef, so a test assembly cannot reference them directly; the existing test reaches game types by name (reflection / `SerializedObject`). Run with `unity test <project> --mode EditMode`.

Why `latest` stops resolving (evidence, history of change `2026-12-05-release-google-signin-prod`, tasks 3.11 and 4.2, and issue #152):

| Step | Effect seen through the client API |
|---|---|
| Promote dev #36 → staging #2 | dev `latest` (#36, the **source**) → 404; staging `latest` #2 → 307 |
| Build & Release to dev → #37 | dev `latest` → 307 (healed by upload) |
| Promote staging #2 → production #2, badge `live` (PUT) | staging `latest` (#2, the **source**) → 404; production `live` → 307 |
| Promote dev #37 → staging #3 | dev `latest` (#37, source) → 404 again; staging `latest` on #3 (the new **target**) still 404, although #3 → 307 by release id |
| `PUT` badge `latest` on staging #3 | refused: reserved badge name |
| Build & Release to dev → #38 | dev `latest` → 307 |

Unity Cloud shows `latest` on the right release in every case, and the management API reads it correctly (every promote read the right source release by `latest`). Only the client API's `release_by_badge/latest` lookup goes wrong. The root cause is inside CCD and cannot be confirmed from outside; the pattern is consistent with the client API caching or computing the `latest` lookup per bucket and invalidating it only on an upload: a promote breaks the source bucket's lookup, and in a bucket whose lookup is already broken a promote does not fix it, while an upload (dev) does. The hand-assigned `live` badge (production) was never affected. Whether a hand-assigned badge in a promote **source** bucket survives is not proven yet: production has never been a source. With the dev → production flow, dev becomes such a source on every release; task 4.3 checks it on the first dev → production promote (gated by Roman's OK).

Current state (end of the 0.1.2 release): dev `latest` = #38 → 307; staging `latest` = #3 → 404 by badge, 307 by id; production `live` = #2 → 307. Content of dev #36/#37/#38, staging #2/#3 and production #2 is the same 0.1.2 content (no content change between them; archived tasks 3.8, 3.12).

## Goals / Non-Goals

**Goals:**
- No environment depends on `latest`; every environment's badge can be assigned and re-assigned by hand and by the tooling.
- A two-step release flow, dev → production, in which Build & Release and Promote keep dev `live` and production `live` on the right release with no manual badge step.
- Prove on the first dev → production promote (with Roman's OK) that dev `live`, the source, keeps resolving.

**Non-Goals:**
- Healing or redeploying staging; staging stays in code and CCD but out of the release flow.
- Diagnosing CCD internals; changing the Addressables profile mode; any production action without Roman's OK.
- An automatic client-API badge check in the Editor tooling (the manual curl check stays).

## Decisions

### Decision 1: one hand-assigned badge name, `live`, for every environment (Roman, 2026-12-05)

`AppEnvironment` keeps its per-environment `Badge` field (smallest diff) and sets it to `live` for dev, staging and production, so nothing in code uses `latest`. One name means one meaning ("the release this environment serves"), one curl URL pattern and one rollback rule (move `live` back). Staging keeps its entry (buckets and badge) so that it can be brought back into the flow later by code only.

Alternatives: environment names as badges (`dev`, `staging`), rejected by Roman; a single `const` replacing the field, a larger diff for no behavior change.

### Decision 2: Build & Release assigns dev `live` to the release it created

After `BuildAndReleasePlayerContent()` succeeds, `ContentRelease` reads the dev bucket's `latest` badge **through the management API** (which resolves it correctly) and assigns dev `live` to that release with `PUT .../badges`. To avoid badging a release of another session, it reads `latest` once before the build too and refuses (error, no badge move) if the release number after the upload is not greater than the one before. Exceptions from the build are caught; on any failure the badge is not moved. The console reports `ContentRelease: Build & Release WebGL done, release <id> (#<n>), badge live`, which also closes the gap of the archived task 2.1 ("the console does not print the CCD release number").

Alternatives: list releases sorted by number (another endpoint and model for the same result); switch the Addressables profile from Automatic to "Specify the Environment, Bucket, and Badge" so the package assigns the badge itself (loses the per-build-target bucket choice); assign by hand in the dashboard after every upload (the manual step this change removes).

Residual race: another session uploading to the dev bucket between our upload and our read. The guard catches "no new release" but not "another newer release"; the Release flow says to confirm in Unity Cloud that the dev `live` release is ours before promoting, and the console line gives the number to compare.

### Decision 3: one promote item, dev → production; the target badge is always assigned (Roman, 2026-12-05: staging out of the flow)

The menu items **Promote dev to staging** and **Promote staging to production (live)** are replaced by one item, **Chang/Content/Promote dev to production (live)**, that calls the existing generic `Promote(AppEnvironment.Dev, AppEnvironment.Production)`. `Promote(from, to)` stays generic (no staging-specific code to delete, and a staging step can come back as one menu line). The `if (toBadge != "latest")` special case is removed: the target badge is assigned after every promote. The badge assignment becomes a private helper in `ContentRelease`, shared with Build & Release (same `Send` / token code; the code that owns the behavior stays in one class). If a configuration ever named `latest`, the PUT would fail with the API's reserved-name error and the promote reports it; the EditMode test keeps `latest` out of the configuration, so no extra guard.

Kept: **Chang/Environment → Staging** (Editor Play mode against staging data) and **Chang/Build/Android APK (staging)**; they do no CCD release operation and are "staging in code". Removing them is a separate decision (Open Questions).

### Decision 4: operational order

1. Build & Release to dev with the new code (dev release #39 or later gets `live`). Needed anyway: a fresh worktree has no Addressables build in its Library, and a WebGL build without it does not start (archived task 3.9).
2. **Chang/Build/WebGL Release** (version `0.1.2`, new build date), local check, Roman deploys `dev`, dev check.
3. Only with Roman's explicit OK: **Promote dev to production (live)** (production gets a new release with the same 0.1.2 content as production #2, `live` moves to it), then the #152 check: dev `live` (source) and production `live` (target) answer 307 right after and about 10 minutes later, and both pages load. Without the OK this step is deferred to the next regular release and the PR says "Refs #152". As run on 2026-12-05/06, the promote went first and the production client deploy followed only after the incident below; Decision 5 now pairs them.

Staging gets nothing: no badge assignment, no promote, no deploy.

### Decision 5: a promote to production is always paired with a deploy of the same client build (revised 2026-12-06 after the production incident)

The client build and the CCD content it was built with are one unit. Some Addressables bundles are **local**: they ship in the client under `StreamingAssets/aa/WebGL/` (for example the monoscripts bundle `843b2512…_monoscripts_….bundle`), and the remote catalog references them by a name that can change with every build. A client from another build does not contain them; Cloudflare Pages then answers the missing path with the HTML fallback (200 `text/html`) and Unity fails with "Failed to decompress data for the AssetBundle" → "Failed to load the game". So production must serve the client build that was checked on dev together with the CCD release made from the same build: every **Promote dev to production (live)** is paired with `npx wrangler pages deploy Builds/WebGL/Chang --project-name kruchaang --branch main` of the same `Builds/WebGL/Chang` folder, even when the version and the game code did not change.

Order: **deploy first, then promote immediately.** Both orders have a broken window, because the new client also loads by `live` and each half works only with its own other half (old client + new catalog lacks the new local bundles; new client + old catalog lacks the old ones, and after a version bump the catalog name differs as well). The window lasts as long as the second step: a promote is one management API call that finishes in seconds, while a Pages deploy uploads files and takes up to minutes. So the deploy goes first and the promote is started right after Wrangler reports success; the badge checks and the page check follow. The release is agreed with Roman once for the pair (deploy + promote); Roman explicitly allowed the agent to run `npx wrangler` for this project in his own message on 2026-12-06; the production deploy still runs only after Roman agrees the release. Before deploying, make sure the Editor is signed in to the Unity account (a 401 on Promote needs a sign-in and an Editor restart). If the promote fails after the deploy, roll back the Pages deployment at once, fix the cause, then run the deploy and the promote again. Rollback is also paired: move production `live` back to the previous release **and** roll back the Pages deployment.

Alternative for a later change: make the monoscripts (and any other local) bundle remote, so content no longer depends on the client build (Open Questions).

The version stays `0.1.2` in this change: the content is unchanged and the catalog name follows `bundleVersion`.

### Transition for already deployed clients

- dev client (build 2026-12-05 20:30:03) asks for `latest` = #38 → 307: keeps working until the new dev client replaces it; after step 1 dev `latest` moves to the new release (an upload), still working. A promote would likely break dev `latest`, so the new dev client (asking for `live`) is deployed **before** the promote.
- staging client asks for `latest` → 404 now and stays broken: staging is out of the flow and left as is.
- production client (build 2026-12-05 20:30:03) asks for `live`, but it lacks the local bundles of the new build. **Incident, 2026-12-05 UTC:** after the promote dev #39 → production #3 (16:55:55 UTC) `kruchaang.win` showed "Failed to load the game" until the production deploy `450424cc` at about 17:07 UTC (Cloudflare deployments list), about 11 minutes (all times 2026-12-05 UTC), while both badge checks answered 307: the new catalog needed the local monoscripts bundle `843b2512…`, which the old production client did not contain, and Pages served its HTML fallback for it. Fixed by deploying the same `Builds/WebGL/Chang` (build date 2026-12-05 22:41:30) to production with Roman's OK (deployment `450424cc`); production verified (guest, lesson with remote content). This is why Decision 5 pairs deploy and promote.
- Installed dev/staging Android APKs (if any) ask for `latest`, and the Android buckets have no `live` yet: they keep the old behavior until rebuilt (out of scope).

## Risks / Trade-offs

- [A promote also breaks a hand-assigned badge in the source bucket] → Task 4.3 checks dev `live` right after the dev → production promote and 10 minutes later. If it answers 404: Roman re-assigns dev `live` to the same release in Unity Cloud, curl again, report; the plan goes back to planning (likely: re-assign the source badge inside `Promote`). Dev is the source, so production is not at risk from this.
- [The production promote is the first real use of the new code on production] → gated by Roman's explicit OK; same 0.1.2 content as the current production release; rollback = move production `live` back to #2 (`9452ae4a-1ed9-4f4d-b3cd-808854ca9c8a`) and roll back the Pages deployment.
- [A client and a catalog from different builds: local bundles missing, "Failed to load the game" although the badge checks pass] → happened on 2026-12-05 UTC (Transition → Incident). Decision 5: always deploy the matching client with a promote, deploy first and promote right after; troubleshooting entry in the docs (task 5.1). A short broken window remains on every release until local bundles become remote.
- [The badge assigned after Build & Release lands on another session's release] → release-number guard (Decision 2), console line with the number, Unity Cloud check before promoting, other Orca sessions checked before CCD actions.
- [`staging.kruchaang.win` stays broken] → accepted by Roman; documented in one line. Existing specs still list staging in scenarios (`google-sign-in`, `privacy-policy`); they are not changed here (Open Questions).
- [A broken `live` must be healed by hand] → documented in Release troubleshooting; unlike `latest` this is always possible.

## Migration Plan

Worktree and Editor setup (tasks group 1, done) → code, tests and docs (2) → dev release and dev deploy (3) → gated dev → production promote, the #152 check and the paired production deploy (4) → docs fix after the production incident (5) → review, archive, PR. Rollback: revert the code; production rollback = move production `live` back to #2 and roll back the Pages deployment.

Docs that change: `Docs/build-and-deploy.md` only (What exists today, Environments table with a one-line staging note, Unity Cloud terms → Badge, Release flow, Release troubleshooting, Content builds → Chang/Content bullet, the Android release line). `Docs/architecture.md` is not affected (no screens, services or installers change).

## Open Questions

- Remove **Chang/Environment → Staging** and **Chang/Build/Android APK (staging)** as well, or keep them while staging is out of the flow (kept by default)?
- `google-sign-in` and `privacy-policy` specs still have staging scenarios that cannot pass while staging is broken; update them in a later change, or when staging comes back?
- Open a Unity support ticket about `release_by_badge/latest` returning 404 after a promote (optional)?
- Installed Android APKs also carry local bundles, so a content promote needs APKs built from the same build; not covered by this change. How should the Android release handle it?
- Make the local Addressables bundles (monoscripts) remote in a later change, so that a promote no longer needs a matching client deploy and the broken window disappears?

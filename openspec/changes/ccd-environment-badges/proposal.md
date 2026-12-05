# Proposal

## Why

Issue [#152](https://github.com/DeMoZ/Chang/issues/152): after a CCD promote, the `latest` badge of the **source** bucket stops resolving through the CCD client API (`release_by_badge/latest/...` → 404 `release not found`), although the release itself answers 307 by release id and Unity Cloud still shows `latest` on it. Dev and staging load content by `latest`, so every release breaks dev (healed only by a new upload) and staging (cannot be healed: promotion-only bucket, and `latest` is a reserved badge name the management API refuses to assign). `staging.kruchaang.win` shows "Failed to load the game". Production loads by the hand-assigned `live` badge and was never affected.

## What Changes

- Every environment loads content by the hand-assigned badge `live`: `AppEnvironment` sets `live` for dev and staging (production already has it). Nothing in code uses `latest` any more.
- **Chang/Content/Build & Release to dev** assigns dev `live` to the release the upload just created (the Addressables CCD upload in Automatic mode only moves `latest`).
- **The release flow becomes dev → production.** Staging is taken out of the release process for now but stays in code and in CCD (its buckets and its `AppEnvironment` entry remain). In **Chang/Content**, the items **Promote dev to staging** and **Promote staging to production (live)** are replaced by one item, **Promote dev to production (live)**, which promotes the release dev `live` points to and assigns production `live` to the new release. The `toBadge != "latest"` special case is removed.
- Operational, with Roman's OK: a new dev release with the new Build & Release, a WebGL client rebuild, a dev deploy by Roman, and then, gated by Roman's explicit OK, a dev → production promote of the same 0.1.2 content. That promote is the #152 check: dev `live` (the source) must keep resolving.
- EditMode tests for the environment → badge configuration.
- `Docs/build-and-deploy.md`: the release flow and troubleshooting describe dev → production only; staging is mentioned in one line as present in code and CCD but not used in the release flow for now.

## Out of scope

- Healing staging: `staging.kruchaang.win` is neither redeployed nor healed and stays as it is (broken). No staging badge is assigned in CCD.
- A production client deploy: the deployed production client already asks for `live` and behaves the same as the new build on `kruchaang.win` (design.md → Decision 5). Roman deploys production only if he wants to.
- Any production action (promote, badge change) without Roman's explicit OK.
- Root-cause work inside CCD (a Unity service).
- Android, iOS and StandaloneOSX content: the code covers them, but nothing is released or promoted for them here. The **Chang/Environment → Staging** and **Chang/Build/Android APK (staging)** menu items stay (they do no CCD release operation).
- A version bump: content is unchanged, the client is rebuilt as `0.1.2`.

## Capabilities

### New Capabilities
- `content-release`: how each environment's game client finds its CCD content (the hand-assigned `live` badge) and how the content release tooling (Build & Release to dev, Promote dev to production) keeps that badge on the right release, so each environment keeps loading after a release.

### Modified Capabilities
- `build-info`: the requirement "Promoted build is unchanged" now covers dev → production only (staging is out of the release flow).

## Impact

- Code: `Assets/Project/Scripts/Game/Resources/AppEnvironment.cs` (badge values and their comment), `Assets/Project/Scripts/Editor/Build/ContentRelease.cs` (one promote menu item, badge assignment after Build & Release and after every promote, a shared badge-assign helper).
- Tests: new `Assets/Project/Tests/EditMode/AppEnvironmentTests.cs` in the existing `Chang.Tests.EditMode` assembly.
- Docs: `Docs/build-and-deploy.md`.
- External: Unity Cloud CCD `dev`/`WebGL` (one new release with `live`); with Roman's OK, `production`/`WebGL` (one promoted release, `live` moves to it; same 0.1.2 content as the current one). Cloudflare Pages branch `dev` (Roman's deploy). Staging and the production client deploy untouched.
- Transition: the deployed dev client asks for `latest` until the new dev client is deployed, which happens before any promote. The deployed staging client asks for `latest` and stays broken. The production client is unaffected.

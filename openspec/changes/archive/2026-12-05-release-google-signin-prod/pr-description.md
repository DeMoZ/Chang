## Release of Google sign-in and the privacy page: 0.1.2 on dev, staging and production

Version `0.1.2` (bumped from 0.1.1). The client was built twice:

| Build | Build date | Why |
|---|---|---|
| first | 2026-12-05 15:46:58 | released to dev and staging, checked there |
| rebuild | 2026-12-05 20:30:03 | after merging `origin/main` with the #136 fix; the build that runs on dev, staging and production |

### Merged from main
- PR #142: the Account card's X button works (#136).
- PR #141: ChangExternal bump removing the deprecated Google OAuth files.
- Known issue shipped: #135 (no error text on a failed account deletion), accepted by Roman.

### CCD content releases (WebGL bucket)
- dev: #36 (first build, 15:46:40), then #37 and #38 re-releases of the same content (see below).
- staging: #2 (promoted from dev #36), #3 (promoted from dev #37).
- production: #2 (promoted from staging #2), badge `live`.

### Checks
- dev (2.4, 3.11), staging (3.4, 3.14), production (4.4, 4.5, 4.6): version.json 0.1.2, privacy page and `/privacy/#delete`, Google button on the login screen and the guest card, Google sign-in completes, the Account card X button closes the card for a guest and a Google account, Log out returns to the login screen, X works in an iPhone emulation on dev and staging and at a real 375 x 667 viewport on production. Production was also checked on `www.kruchaang.win`, and a Google account outside the consent screen's test user list signed in on `kruchaang.win`.

### Problems found during the release
- A CCD promotion can leave the `latest` badge of the source bucket unresolvable through the client API ("release not found", 404) while Unity Cloud still shows it; the game then fails to load content. Healed on dev by running Build & Release to dev again (new release). Staging `latest` (#3) still returns 404 by badge (307 by release id); the `latest` badge name is reserved and staging is promotion-only, so it was not healed. Tracked in issue #152 (https://github.com/DeMoZ/Chang/issues/152). Staging does not load the game until #152 is fixed. Production `live` is unaffected.
- Promotions returned 401 until the Editor was restarted after signing in to Unity.
- Release flow documented in `Docs/build-and-deploy.md`.

### Rollback
- Content: Unity Cloud → CCD → `production` → `WebGL` → move the `live` badge back to the previous release.
- Client: Cloudflare → Workers & Pages → kruchaang → Deployments → Rollback on the previous production deployment. No rebuild.

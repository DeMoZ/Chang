# Build and Deploy

## Project settings

| Setting | Value |
|---|---|
| Unity | 6000.3.12f1 |
| Product / Company | Chang / roman.kolychev |
| Version | `bundleVersion` in `ProjectSettings/ProjectSettings.asset` (currently 0.1.2) |
| Bundle id | `com.roman.kolychev.Chang` (Android, Standalone). iOS still has the template id. |
| Scenes in build | Bootstrap, Reboot, Game |
| Unity Cloud | project "Chang", organization "demozbox" |

## Platforms

- **WebGL** is the main public platform: project template `ChangPWA`, hosted on Cloudflare Pages (see [Environments](#environments)). [Unity Play](https://play.unity.com/en/games/6ebf1b50-c0b6-46af-a373-44ac045074a6/kruchaang) (`com.unity.connect.share`) is kept only for quick one-off sharing; there the game uses the `dev` environment. Its auto publish is off (`autoPublish` in `ProjectSettings/Packages/com.unity.connect.share/Settings.json`), otherwise every WebGL build would be uploaded to Unity Play; publish manually from the WebGL Publisher window.
- **Android**: min SDK 25. The keystore is in the `ChangExternal/AndroidKeystore` submodule.
- `Builds/` and `WebGL Builds/` are in `.gitignore`.

## What exists today

- **Content:** Addressables are built with **Build & Release** into the `CCDBuildData` folder and uploaded to CCD (environment `dev`, badge `live`, assigned by the tooling); see [Content builds](#content-builds). The Addressables profile is in CCD **Automatic** mode: the bucket is the one named after the build target (`WebGL`, `Android`, `StandaloneOSX`), so content of different platforms does not overwrite each other.
- **Client:** **Chang/Build/WebGL Release** and **Chang/Build/WebGL Development** (`Assets/Project/Scripts/Editor/Build/WebGLBuild.cs`) build WebGL to `Builds/WebGL/Chang`. **Chang/Build/Android APK (dev / staging / production)** and **Chang/Build/Android AAB (production)** (`AndroidBuild.cs`) build Android APKs and the Google Play App Bundle to `Builds/Android`; **Chang/Build/Increment Android Version Code** bumps `AndroidBundleVersionCode`; see [Android and Editor](#android-and-editor). **DMZ/Build Data Window** shows the version and the last build date and can increment the version (`bundleVersion`).
- **Build info:** on every player build `OnBuildPreprocesses` (LoginScreen submodule, `BuildConfig/Editor/`) writes the version and the current date to `Assets/Resources/BuildInfo/BuildInfo.asset`, creating it if missing. The asset is generated and in `.gitignore`. `ShowBuildVersion` (prefab `BuildVersionData`: Profile view, Bootstrap, Reboot) loads it with `Resources.Load` and shows `build: <Application.version>` and `date: <build date>`, or `date: editor` when no build has been made yet.
- There is no CI and no command-line build script.

## Environments

Issue [#83](https://github.com/DeMoZ/Chang/issues/83). Three tiers; a build is **promoted**, not rebuilt, between them.

| Env | Purpose | Web address (Cloudflare Pages) | Unity Cloud environment / CCD badge | Access |
|---|---|---|---|---|
| dev | development, Editor, any commit, may be broken | `dev.kruchaang.win` | `dev` / `live` | private (Cloudflare Access) |
| prod | what players see | `kruchaang.win` | `production` / `live` | public |

Staging (`staging.kruchaang.win`, CCD `staging`, badge `live` in code) exists in code and CCD but is not used in the release flow for now: it is not deployed and is left as is.

The domain `kruchaang.win`, Pages and Access are in the Cloudflare account demozbox@gmail.com. Production hosts are listed in `ProductionHosts` in `AppEnvironment.cs`.

### Unity Cloud terms

- **Environment** (`dev`, `staging`, `production`): a separate copy of the project's Unity Gaming Services data: CCD content, Cloud Save data, Remote Config. Player accounts (Authentication) are shared by all environments of the project; the data saved for a player is per environment.
- **Bucket**: a folder of content files in CCD inside one environment, one per platform (`WebGL`, `Android`, `StandaloneOSX`, `iOS`; the name is the build target name, Addressables looks the bucket up by it). Buckets with the same name in different environments are different buckets with different ids.
- **Release**: an immutable snapshot of a bucket (catalog + bundles). Every upload or promotion creates a new release.
- **Badge**: a label on one release; the game asks for "the release with badge X". `live` is moved by hand (by the Chang/Content tooling) and is the badge every environment uses. `latest` is moved by CCD but is not used: after a promote its client-API lookup in the source bucket can break and it cannot be assigned by hand (#152).
- **Promotion**: copying a release into a bucket of another environment.
- **Promotion only** bucket: content can get there only by promotion, no direct uploads or deletes. `staging` and `production` buckets are promotion only, so production contains exactly what was checked in `dev`.

### How the client picks the environment

`Chang.Resources.AppEnvironment` (`Assets/Project/Scripts/Game/Resources/AppEnvironment.cs`) resolves the environment before the first scene loads:

- WebGL player: by the page hostname: `dev.*` → `dev`, `staging.*` → `staging`, a host from `ProductionHosts` → `production`;
- Editor: **Chang/Environment → Dev / Staging / Production** (saved per machine in EditorPrefs, applies on the next Play);
- other players (Android, iOS, Standalone): the environment written into the build (see [Android and Editor](#android-and-editor));
- anything else (WebGL on localhost, Unity Play, Cloudflare's own `*.pages.dev` addresses, a build without a written environment) → `dev`.

The environment is used for:

- **CCD content**: `Remote.LoadPath` is built from `{CcdManager.EnvironmentName}`, `{CcdManager.BucketId}` and `{CcdManager.Badge}`, evaluated at runtime. Addressables fills `CcdManager` from the content build only if it is not set yet, so `AppEnvironment` sets it first (bucket by platform, badge by environment). The bucket ids are in the same file;
- **Unity Gaming Services** (Cloud Save, Remote Config): `ProjectInstaller` passes `AppEnvironment.Current` to `LogInController`, which calls `InitializationOptions.SetEnvironmentName` before `UnityServices.InitializeAsync`.

The catalog and bundles are the same in every environment (the load path inside the catalog has the `{CcdManager.*}` placeholders), so a CCD release can be promoted from `dev` to `production` as is.

In the Editor, CCD content is loaded only with the Addressables Play Mode Script **Use Existing Build**; with **Use Asset Database** (the default) the content comes from the project and the environment only affects Unity Gaming Services.

### WebGL build

**Chang/Build/WebGL Release** (or **Development**) sets the player settings the deploy relies on and builds to `Builds/WebGL/Chang`:

- template `PROJECT:ChangPWA` (`Assets/WebGLTemplates/ChangPWA`, a copy of Unity's PWA template);
- Brotli compression, no decompression fallback;
- file names as content hashes, so `Build/*` can be cached forever.

Template changes compared to Unity's PWA template:

- Start screen with a **Play** button, see [Start screen: the build loads after Play](#start-screen-the-build-loads-after-play).
- `ServiceWorker.js`: the cache name is unique per build and old caches are deleted; the page (`index.html`, manifest) is network-first; requests to other hosts (CCD catalog and bundles) are not cached by the Service Worker. Unity's original cached every request cache-first and never deleted old caches, so players could keep getting the old page and the old content catalog after a deploy. On install it precaches only the page shell (`TemplateData/style.css`, the mascot), not the build: `Build/*` is cached cache-first the first time the game downloads it after **Play**.
- `_headers` (Cloudflare Pages): `Content-Encoding: br` for `Build/*.br`, long caching for `Build/*`, `no-cache` for the page, manifest, Service Worker and `version.json`.
- Build number check, see [Build number check](#build-number-check).
- `privacy/index.html`: the privacy policy page, see [Privacy policy page](#privacy-policy-page). The start screen has a **Privacy policy** link to it.
- Page texts and images: title, description, Open Graph / Twitter tags, favicon, PWA icons and the manifest name are KruChaang's, see [Game page texts and images](#game-page-texts-and-images). Unity 6's template has no "not supported on mobile" warning, so nothing to remove there.

#### Privacy policy page

`Assets/WebGLTemplates/ChangPWA/privacy/index.html` is a static, self-contained page (no JavaScript, no external requests). Unity copies it into every build and it is served at `https://<host>/privacy/`; Cloudflare Pages redirects `/privacy` and `/privacy/index.html` to `/privacy/`. `/privacy/#delete` is the account deletion section, used as the deletion URL in store listings.

- Keep template syntax out of the file (`{{{`, `}}}`, `<<<`, `>>>`, lines starting with `#if`/`#else`/`#endif`): Unity's template preprocessor runs over it, and the built file must be identical to the source.
- The Service Worker serves it network-first like any page, so a deployed update shows at once online.
- Update the effective date and the data and processors sections whenever the collected data or the services change.

#### Start screen: the build loads after Play

The page opens with the logo and a **Play** button; the Unity build (about 50 MB: loader, framework, `.wasm.br`, `.data.br`) is requested only after the button is pressed (`startGame()` in `index.html`). Crawlers, link-preview bots and scanners run JavaScript but almost never click, so they no longer download the build, and the first screen appears at once. After **Play** the button is replaced by the progress bar and the percent.

Both the start screen and Unity's loading screen are drawn like the in-game Addressables loading screen (`Assets/Project/UI/Screens/Loading.prefab`), so the page hands over to the game without a visual jump:

- colors from `DesignTheme.asset`: Rice paper background, the logo ช้าง and the bar fill in Temple gold, the bar track in Sand, the percent in Ink 2, the **Play** button in Royal indigo (the game's `Button/Primary`, radius 20, at least 48 px high);
- sizes and positions in game UI units, `--u` in `TemplateData/style.css` = the game's CanvasScaler (540×1080, Expand): `min(100vw / 540, 100dvh / 1080)`. The logo is placed from the top, the bar, the button and the percent from the bottom, like the anchors in the prefab. If the in-game loading screen moves, change these numbers too;
- fonts: `TemplateData/logo-charmonman.woff2` (Charmonman Bold, only ช้าง, 1 KB) and `TemplateData/prompt-semibold.woff2` (Prompt SemiBold, only `Play`, digits and `%`, 5 KB), made by `Tools/PageArt/fonts.sh` (needs `pip install fonttools brotli`). New text in these fonts needs its characters added there.

No click is needed when:

- the page runs as an installed app (`display-mode: standalone`, or `navigator.standalone` on iOS);
- the page is reloaded in a tab where the game was already started: the [build number check](#build-number-check) reload or F5 (`sessionStorage` key `chang-started`, per tab). A new tab shows the button again.

Analytics: a request to `Build/*.wasm.br` now means a person started this build in a browser for the first time. A returning player whose build is already cached (Service Worker, Unity data cache) does not send it again, so it counts first launches per build and browser, not every launch.

### Deploy to Cloudflare Pages

One Pages project `kruchaang` (Direct Upload), one branch per environment: `main` (production), `dev`, `staging`. The "branch" is only a label given on upload, not a git branch. Each branch gets its own address of the project's domain: `kruchaang.win` → `main`, `dev.kruchaang.win` → `dev`, `staging.kruchaang.win` → `staging`. Deploy with Wrangler (needs Node.js; `npx` downloads Wrangler on first use):

```bash
npx wrangler pages deploy Builds/WebGL/Chang --project-name kruchaang --branch dev
```

Use `--branch main` for production.

### Release flow

1. **Version**: increment the version in **DMZ/Build Data Window** first. The remote catalog is named after `bundleVersion` (`catalog_<bundleVersion>.json`), and the content build does not run with the player build (`m_BuildAddressablesWithPlayerBuild` is 0), so the version must be final before the content is built.
2. **Content**: with the WebGL build target, **Chang/Content/Build & Release to dev** (the same upload as Addressables Groups → Build → Build & Release; CCD `dev`). It also uploads `version.json` (`{"version":"<bundleVersion>"}`) into the platform's dev bucket, creates a new release containing both the content and `version.json`, puts the dev `live` badge on that release, and prints `ContentRelease: Build & Release WebGL done, release <id> (#<n>), badge live, version.json <version>`. Nothing to commit.
3. **Client**: run **Chang/Build/WebGL Release**, deploy with `--branch dev`. Check on `dev.kruchaang.win`.
4. **Promote to production** (always together with the client deploy): make sure the Editor is signed in to the Unity account (a 401 on Promote needs a sign-in and an Editor restart, see [Troubleshooting](#release-troubleshooting)), then confirm in Unity Cloud → CCD → `dev` → `WebGL` → Releases that dev's `live` release is the one just built (release number from the console line of step 2), because other sessions release to dev too. Then deploy **the same** `Builds/WebGL/Chang` folder checked on dev: `npx wrangler pages deploy Builds/WebGL/Chang --project-name kruchaang --branch main`. Right after Wrangler reports success run **Chang/Content/Promote dev to production (live)**: it promotes the CCD release from `dev` to `production` and puts the `live` badge on it. Then run the badge check from [Troubleshooting](#release-troubleshooting) for dev and production and open `kruchaang.win` (Play, guest, one lesson). The client holds local Addressables bundles (for example monoscripts) that the catalog of the same build references, so a new release needs its own client build; the deploy goes first because the promote takes seconds, so the window with a mismatch is the shortest. If the promote fails after the deploy, roll back the Pages deployment at once (step 5), fix the cause, then run the deploy and the promote again.
5. **Rollback**: move the production `live` badge back to the previous release in CCD **and** roll back the client in Cloudflare (Workers & Pages → kruchaang → Deployments → **Rollback** on the previous production deployment), together. No rebuild.

Keep the build folder (or a zip of it) until the release reaches production, because promotion means deploying the same files.

#### Release troubleshooting

- **Badge check after every promote.** A CCD promote can leave a badge of the source bucket, or of the promoted release, unresolvable through the client API although Unity Cloud still shows it. The game then stops at "Failed to load the game". Check the source and target environments of that promote with:
  `curl -s -o /dev/null -w '%{http_code}\n' "https://<project-id>.client-api.unity3dusercontent.com/client_api/v1/environments/<env>/buckets/<bucket-id>/release_by_badge/<badge>/entry_by_path/content/?path=catalog_<version>.hash"`
  - `<project-id>`: the host prefix of `Remote.LoadPath` in `Assets/AddressableAssetsData/AddressableAssetSettings.asset`;
  - `<env>`: `dev` or `production`; `<bucket-id>`: the `WebGL` id of that environment in `AppEnvironment.cs`; `<badge>`: `live`;
  - `<version>`: `bundleVersion`.
  `307` is good; `404` (`release not found`) is broken.
- **"Failed to load the game" after a promote while the badge checks answer `307`.** The deployed client lacks a local bundle that the new catalog needs: the console shows `Failed to decompress data for the AssetBundle '…/StreamingAssets/aa/WebGL/….bundle'` and `curl -sI` of that URL returns `text/html`. Deploy the matching client build (`--branch main`), or move `live` back to the release that matches the deployed client (see step 5).
- **Healing.** To heal a broken `live`, assign `live` again (to the same release, or to the previous one) in Unity Cloud → CCD → environment → bucket → Badges; to be confirmed by the #152 check. Tracked in issue #152 (https://github.com/DeMoZ/Chang/issues/152).
- **401 on a promote.** **Chang/Content/Promote …** use the Editor's Unity account. If the console shows `401 Unauthorized` on `genesis-token-exchange`, sign in (`unity auth login`) and restart the Editor (`unity close <project>`, then `unity open <project> --build-target WebGL`); an Editor that was open before the sign-in keeps failing.

### One-time manual setup

Unity Cloud (project "Chang", done on 2026-10-18):

- environments `dev`, `staging`, `production` (project → Environments);
- in each environment the public buckets `WebGL`, `Android`, `StandaloneOSX`, `iOS` (bucket name = build target name). In `staging` and `production` they are **Promotion only**: content gets there only by promotion from `dev`. Their ids are in `AppEnvironment.cs`;
- a new bucket or environment: create it in Content Delivery (the Create Bucket dialog can create it in several environments at once), add its id to `AppEnvironment.cs`, and refresh **Addressables Profiles → Cloud Content Delivery** in the Editor.

Cloudflare (account demozbox@gmail.com, domain `kruchaang.win`). Done on 2026-10-19:

- Wrangler: `npx wrangler login` once on the build machine (choose the demozbox account in the browser). `npx wrangler whoami` shows the account.
- Pages project `kruchaang` (Direct Upload, production branch `main`): `npx wrangler pages project create kruchaang --production-branch main`.
- Custom domain of a branch (done for `dev` and `staging`). It needs a successful deploy of that branch first:
  1. Workers & Pages → kruchaang → Custom domains → **Set up a domain** → `dev.kruchaang.win` → Continue → Activate domain;
  2. kruchaang.win → DNS → Records → CNAME `dev` → Edit: target `kruchaang.pages.dev` → `dev.kruchaang.pages.dev`, Proxied (orange cloud) must stay on, otherwise the address shows `main`. See [Custom branch aliases](https://developers.cloudflare.com/pages/how-to/custom-branch-aliases/).
  
  For production (branch `main`) only step 1: done for `kruchaang.win` and `www.kruchaang.win` (both serve the game; `www` is in `ProductionHosts` too).
- Cloudflare Access (Zero Trust Free plan, login page `kruchaang.cloudflareaccess.com`, the team domain set in Zero Trust → Settings):
  - reusable policy **Testers** (Access controls → Policies): Allow, Include → Emails. Add a tester by adding their email there; they sign in with a one-time code sent to that email;
  - self-hosted application **KruChaang dev & staging** (Access controls → Applications) with the Testers policy for `dev.kruchaang.win`, `staging.kruchaang.win`, `dev.kruchaang.pages.dev`, `staging.kruchaang.pages.dev`;
  - Pages → kruchaang → Settings → **Preview access: Restrict previews**, which closes the per-deploy `<hash>.kruchaang.pages.dev` addresses.
- `kruchaang.pages.dev` (production on Cloudflare's own address) redirects to `kruchaang.win`, so players only see the own domain. It is a **Bulk Redirect** (account level, Delivery & performance → Bulk redirects): list `kruchaang_pages_dev` with one entry `kruchaang.pages.dev/` → `https://kruchaang.win/`, 301, Preserve query string, Subpath matching, Preserve path suffix, **without** Include subdomains (so `dev.`/`staging.kruchaang.pages.dev` keep working behind Access), and the rule "kruchaang.pages.dev to kruchaang.win" that enables the list. To stop the redirect, disable the rule.
- kruchaang.win → Caching → Configuration → **Browser Cache TTL: Respect Existing Headers**. The default (4 hours) replaced `no-cache` from `_headers` on `ServiceWorker.js` with `max-age=14400`.
- A new production host (another domain, `www.`) goes into `ProductionHosts` in `AppEnvironment.cs`.

### Content builds

Issue [#103](https://github.com/DeMoZ/Chang/issues/103).

- Remote groups (`Remote_*`) use bundle naming **Append Hash**: `<name>_<hash>.bundle`. The hash changes with the content, so an updated bundle gets a new URL and a CDN or browser cache can never serve the old one. Every content build can rename bundles, so the catalog and the bundles always go to CCD together.
- `CCDBuildData` is the folder the Addressables CCD **Automatic** profile builds into (the path is fixed in the Addressables package). **Build & Release** deletes it, builds, uploads its contents to the bucket of the active build target and creates a release. The folder is in `.gitignore`.
- Build artifacts are stored only in CCD: every release is an immutable snapshot of a bucket (catalog + bundles), promotion copies it to `production`, rollback moves the badge back. Nothing is kept in git. `addressables_content_state.bin` is not needed: content is always built from scratch, "Update a Previous Build" is not used.
- The remote catalog is named after the player version (`catalog_<bundleVersion>.json`); the player build takes the catalog name from the last content build of its platform. Build the content before the player.
- **Chang/Content** (`Assets/Project/Scripts/Editor/Build/ContentRelease.cs`) works with the active build target: **Build & Release to dev** (uploads Addressables, writes `version.json` with `{"version":"<bundleVersion>"}` to the dev bucket, creates a release containing both, and assigns dev `live` to it — leaving dev `live` untouched if any step fails) and **Promote dev to production (live)** (copies the dev `live` release, including `version.json`, into production and assigns production `live`), through the CCD Management API with the Editor's Unity account. The `version.json` entry is served at `https://<project-id>.client-api.unity3dusercontent.com/client_api/v1/environments/<env>/buckets/<bucket-id>/release_by_badge/<badge>/entry_by_path/content/?path=version.json`, matching `Remote.LoadPath` in `AddressableAssetSettings.asset`. `AppEnvironmentTests` (EditMode) keeps the badge `live`, the bucket ids, and the CCD entry URL builder checked. Bucket ids and badges come from `AppEnvironment`. The menu items can be run from a terminal: `unity command menu --project-path . "Chang/Content/Build & Release to dev"` (the result is in the Editor console).
- Each platform has its own bucket, so after a change of the bundle settings run Build & Release once per platform (switch the build target first).

### Android and Editor

Issue [#105](https://github.com/DeMoZ/Chang/issues/105).

Content per platform and environment:

| Platform (bucket) | Built and released | Promoted | Loaded by |
|---|---|---|---|
| `WebGL` | Chang/Content/Build & Release to dev with the WebGL build target | Chang/Content/Promote … (WebGL target) | WebGL player: environment by hostname; Editor with the WebGL target |
| `Android` | the same with the Android build target | the same with the Android target | Android build (APK or AAB): environment written into the build; Editor with the Android target |
| `StandaloneOSX` | the same with the macOS build target | the same with the macOS target | Editor with the macOS target |

Each platform goes through `dev` → `production` on its own: Chang/Content and the bucket always follow the **active build target**, so switch the target before Build & Release or Promote. Android builds (APKs and AABs) also carry local bundles, so a content promote needs Android builds made from the same content build.

**Android builds.** An app has no page hostname, so the environment is fixed at build time. Android uses the **IL2CPP** scripting backend targeting both `armeabi-v7a` and `arm64-v8a` (`AndroidTargetArchitectures: 3`) for APKs and AABs:

- **Chang/Build/Android APK (dev)** (development build), **(staging)**, **(production)** build `Builds/Android/Chang-<version>-<environment>.apk` with native debug symbols disabled;
- **Chang/Build/Android AAB (production)** builds the Google Play release bundle `Builds/Android/Chang-<version>-production.aab` (`BuildOptions.None`, `AppEnvironment.Production`) with public native debug symbols (`SymbolTable` / `Zip`) for Play Console crash symbolication;
- **Chang/Build/Increment Android Version Code** increments `AndroidBundleVersionCode` in `ProjectSettings/ProjectSettings.asset` by 1 and saves it (normal builds never mutate the version code, and every build log prints both `bundleVersion` and `bundleVersionCode`);
- `PlayerBuildEnvironment` (a build preprocessor, `Assets/Project/Scripts/Editor/Build/`) writes the environment into `Assets/Resources/BuildInfo/AppEnvironment.txt` before every player build; `AppEnvironment` reads it at start. The file is generated and in `.gitignore` (the `BuildInfo` folder). A build started from the Build Profiles window gets `dev`;
- the catalog name comes from the last content build of the platform (see [Content builds](#content-builds)), so run Build & Release with the Android target before the first Android build of a new version;
- install an APK on a device: `adb install -r "Builds/Android/Chang-<version>-<environment>.apk"`. The Unity log shows `AppEnvironment: <environment>, bucket Android <id>, badge <badge>`.

Store release flow: bump `bundleVersion` (**DMZ/Build Data Window**) and run **Chang/Build/Increment Android Version Code** → Build & Release Android content to `dev` → test the `(dev)` APK on device → run **Chang/Build/Android AAB (production)** from the same content build (no Build & Release in between) → **Promote dev to production (live)** → upload the `.aab` (and symbols if not embedded) to Google Play Console. See [Android signing](#android-signing) for signing and local AAB checks. Play Console setup and the Play App Signing OAuth client are tracked in [#146](https://github.com/DeMoZ/Chang/issues/146).

#### Android signing

Every Android build (`dev`, `staging`, `production` APKs and the production AAB) is signed with the custom keystore `Assets/Project/Scripts/Utilities/ChangExternal/AndroidKeystore/developer.keystore` (private submodule), alias `dev`, PKCS12 (one password for both store and key). For Google Play App Signing this key acts as the **upload key**; Google Play manages the separate app signing key used for player installs.

- **Password storage:** kept in Apple Passwords (`Chang Android keystore`) and in the macOS login Keychain item `chang-android-keystore`.
- **Automatic read:** the **Chang/Build/Android APK** and **Chang/Build/Android AAB (production)** menu items (including from a terminal via `unity command menu --project-path . "Chang/Build/Android AAB (production)"`) read the Keychain item automatically (`AndroidKeystorePassword.cs`) when the Editor password fields are empty, keep it only in memory for the Editor session, and never write it to disk or log it.
- **Typed passwords:** passwords entered in **Project Settings → Player → Android → Publishing Settings** are used as they are; this is also the way to sign a Build Profiles build or on a non-macOS Editor.
- **New Mac setup:** add the Keychain item once (prompts for the password twice; add `-U` to update an existing item):
  ```bash
  security add-generic-password -a "$USER" -s chang-android-keystore -T /usr/bin/security -w
  ```
- **Lost password:** before any store release, remove the old file in `ChangExternal/AndroidKeystore/`, create a new keystore with `keytool -genkeypair -keystore developer.keystore -storetype PKCS12 -alias dev -keyalg RSA -keysize 2048 -validity 10000 -dname "CN=Roman Kolychev"`, and register its SHA-1 as a new Android OAuth client in Google Cloud; after a Google Play release, request an upload-key reset in Google Play Console (Play App Signing).
- **Read an APK's signing SHA-1** (no password needed, using `apksigner` from `build-tools` of Unity's Android SDK):
  ```bash
  "/Applications/Unity/Hub/Editor/6000.3.12f1/PlaybackEngines/AndroidPlayer/SDK/build-tools/36.0.0/apksigner" verify --print-certs "Builds/Android/Chang-<version>-<environment>.apk"
  ```
- **Verify a production AAB locally** (signature, upload-key certificate SHA-1, bundle structure, and native libs):
  ```bash
  jarsigner -verify -verbose -certs "Builds/Android/Chang-<version>-production.aab"
  keytool -printcert -jarfile "Builds/Android/Chang-<version>-production.aab"
  bundletool validate --bundle="Builds/Android/Chang-<version>-production.aab"
  unzip -l "Builds/Android/Chang-<version>-production.aab" | grep -E "libil2cpp\.so|debugsymbols"
  ```

**Testing an environment:**

- **Editor**: Chang/Environment → Dev / Staging / Production picks the environment for Play mode (accounts, Cloud Save, and CCD content). Remote content is loaded only with the Addressables Play Mode Script **Use Existing Build**, from the bucket of the active build target, so that platform's content must be released to that environment. With **Use Asset Database** the content comes from the project.
- **Android device**: install the APK of that environment; dev and production APKs have the same bundle id, so one replaces the other (the player data in the cloud stays per environment).
- **WebGL**: open `dev.` or `kruchaang.win`.

### Build number check

Issue [#104](https://github.com/DeMoZ/Chang/issues/104). A player can run an old client against newer content: a page from the Service Worker's offline cache, or a tab (an installed PWA) kept open across a deploy. The content catalog is named after the player version, so an old client would look for a catalog that the new CCD release does not have.

- Every WebGL build gets `version.json` next to `index.html`: `{"version":"<bundleVersion>"}`, written by `WebGLBuildVersion` (a build postprocessor, `Assets/Project/Scripts/Editor/Build/`). It is deployed with the build, so each environment (`dev.`, `kruchaang.win`) checks against its own deploy; nothing to set by hand.
- `index.html` has its own build version baked in (`PRODUCT_VERSION`, the same as `Application.version`). On load and whenever the tab becomes visible again it fetches `version.json` past all caches (`no-store`, `no-cache` in `_headers`, skipped by the Service Worker). If the versions differ, it deletes the Cache Storage (the Service Worker and Unity caches) and reloads the page. At most one reload per deployed version per tab (`sessionStorage`), so a stale CDN response cannot cause a reload loop. Offline or without `version.json` (e.g. Unity Play) nothing happens.
- A new deploy is picked up only when the version changes: increment it in **DMZ/Build Data Window** for every release.
- **Mobile (Android and iOS)**: `BuildVersionCheckService` (`Assets/Project/Scripts/Services/BuildVersionCheckService.cs`) runs in `Reboot.LoadingSequenceAsync` before `AddressablesDownloader.PreloadAtGameStartAsync` (no player auth needed because CCD buckets are public). It fetches `version.json` from the active environment and platform's CCD `live` release via `AppEnvironment.TryGetCcdEntryUrl` with `Cache-Control: no-cache` and a 10s timeout. On strict mismatch (`!=` after trimming whitespace) against `Application.version`, startup stops on a clean backdrop and shows a blocking update popup (`PopupManager.ShowUpdatePopup`, `Lobby.Popup.Update.*` keys with English fallbacks) with an **Update** button that opens the store URL while keeping the popup open. Network, timeout, HTTP (including `404`), or JSON errors log a warning and fail open to Addressables loading; the check is skipped in the Unity Editor, WebGL, and Standalone players.
- **Store URLs**: `StoreLinksConfig` (`Assets/Project/Resources/StoreLinksConfig.asset`). On Android, an empty `_androidStoreUrl` defaults to `https://play.google.com/store/apps/details?id=<Application.identifier>`. On iOS, `_iosStoreUrl` stays empty until the App Store release (when empty, the blocking update popup omits the store button).

### Game page texts and images

Issue [#107](https://github.com/DeMoZ/Chang/issues/107). The same texts and images are used on Unity Play and on `kruchaang.win`.

| | Text (limit on Unity Play) |
|---|---|
| Title (35) | KruChaang: Learn Thai |
| Description (200) | Learn Thai with Kru Chaang, a friendly elephant teacher. Short lessons with words, sentences, audio and pictures. Made for beginners and travelers. Plays in the browser. |

On the site they are in `index.html` (`<title>`, `meta description`, `og:*`, `twitter:*`) and in `manifest.webmanifest` (`description`); change them in both places.

Images are drawn from the mascot (`Assets/Project/UI/Vectors/Mascot`) and the colors of `DesignTheme.asset`. The sources are HTML pages in `Tools/PageArt` (`card.html`: wide picture with the logo, `icon.html`: app icon). `Tools/PageArt/render.sh` renders them with headless Chrome (macOS) and writes:

| File | Size | Used for |
|---|---|---|
| `Tools/PageArt/unity-play-thumbnail.png` | 1280×720 | Unity Play thumbnail (max 1 MB) |
| `TemplateData/og-image.png` | 1200×630 | `og:image` / `twitter:image` (absolute URL on `kruchaang.win`, also for `dev.`) |
| `TemplateData/icons/icon-192.png`, `icon-512.png` | 192, 512 | PWA icons, `purpose: any` |
| `TemplateData/icons/icon-maskable-512.png` | 512 | PWA icon, `purpose: maskable` (mascot inside the safe zone) |
| `TemplateData/icons/apple-touch-icon.png` | 180 | iOS home screen |
| `TemplateData/favicon.ico` | 16, 32, 48 | browser tab |
| `ChangPWA/thumbnail.png` | 128 | template picture in Player Settings |

The start/loading screen fonts are made by `Tools/PageArt/fonts.sh`, see [Start screen](#start-screen-the-build-loads-after-play).


**Unity Play page** (done by hand on play.unity.com → the game → Edit):

1. Title and description from the table above.
2. Thumbnail: upload `Tools/PageArt/unity-play-thumbnail.png`.
3. Turn on **I have added mobile controls to my game** (the game is played with taps, no keyboard needed).
4. Optional: a short gameplay video (MP4/MOV/AVI, max 10 MB) and store links once there are store pages.

### Not done yet

- Google Play Console setup, first AAB upload, Play App Signing enrollment, and registering the Play App Signing Android OAuth client: [#146](https://github.com/DeMoZ/Chang/issues/146).

## Main dependencies

| Package | Purpose |
|---|---|
| Zenject 9.2.0 | DI |
| UniTask | Async |
| Addressables 2.9.1, CCD Management 3.0.3 | Remote content |
| Authentication 3.6.0, Cloud Save 3.4.0 | Accounts and saves |
| DOTween / DOTweenPro | UI animation |
| Odin Inspector | Editor tools |
| SimpleLocalization | Localization |
| ProceduralUIImage | Rounded UI elements |
| Google.Apis.Sheets.v4, Google.Cloud.TextToSpeech.V1 (NuGet) | Editor content import and sound generation |

Installed but unused in code: Mobile Notifications 2.4.3 and Android Logcat 1.4.7 (the packages of the former `com.unity.feature.mobile`), OpenAI/Azure.AI.OpenAI. Analytics is disabled.

Adaptive Performance is removed from the project (no `com.unity.modules.adaptiveperformance`, no `com.unity.feature.mobile`, no `Assets/Adaptive Performance/`). Do not click **Enable Adaptive Performance** in Project Settings > Adaptive Performance: it re-adds the module and creates settings assets under `Assets/Adaptive Performance/`.

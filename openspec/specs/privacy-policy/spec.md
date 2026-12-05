# privacy-policy Specification

## Purpose

Defines the public privacy policy page of the KruChaang site: where it is served, what it must say so that it matches the data the game really collects, how it reads on phone and desktop, and that the game page and the Service Worker never take its place.

## Requirements

### Requirement: Policy page served at /privacy/
Every site deploy (production `kruchaang.win` and `www.kruchaang.win`, `staging.kruchaang.win`, `dev.kruchaang.win`) SHALL serve the privacy policy page at `/privacy/` with status 200 and an HTML content type. The response SHALL be the policy, not the game page.

#### Scenario: Open the policy URL
- **WHEN** a person or a crawler requests `https://kruchaang.win/privacy/`
- **THEN** the response is 200 with the privacy policy HTML
- **AND** the page has no Unity canvas, no **Play** button and loads no `Build/*` file

#### Scenario: Staging and dev deploys
- **WHEN** a tester signed in through Cloudflare Access opens `https://staging.kruchaang.win/privacy/` or `https://dev.kruchaang.win/privacy/`
- **THEN** the same policy page is shown

### Requirement: Path without the trailing slash
A request to `/privacy` (no trailing slash) SHALL end on the policy page: it SHALL be redirected to `/privacy/` or answered with the policy directly, and SHALL NOT return the game page. `/privacy/index.html` SHALL also end on the policy.

#### Scenario: Short URL
- **WHEN** someone opens `https://kruchaang.win/privacy`
- **THEN** the browser ends on `https://kruchaang.win/privacy/` showing the policy

#### Scenario: Explicit file name
- **WHEN** someone opens `https://kruchaang.win/privacy/index.html`
- **THEN** the policy is shown

### Requirement: Page is public and indexable
The production policy page SHALL be reachable without signing in and SHALL NOT tell search engines not to index it, so that Google, Apple and the app stores can check the URL.

#### Scenario: Google checks the Branding link
- **WHEN** Google fetches `https://kruchaang.win/privacy/` without cookies
- **THEN** it gets the policy page with no `noindex` robots meta tag or header

### Requirement: Self-contained page
The page's own markup SHALL load nothing from other hosts (no scripts, fonts, styles, images or trackers from third parties) and SHALL work with JavaScript turned off. The only exception is the Cloudflare Web Analytics beacon that Cloudflare injects where Web Analytics is enabled, which the policy names.

#### Scenario: Network log of the policy page
- **WHEN** the policy page is opened with the browser's network log on
- **THEN** every request goes to the same host, except the Cloudflare Web Analytics beacon and its report request, and the text is readable with JavaScript disabled

### Requirement: Readable on phone and desktop
The page SHALL be readable without horizontal scrolling or zooming at a 375 px wide viewport, and SHALL keep a comfortable line length on a wide desktop window. Links SHALL be easy to tap on a touch screen.

#### Scenario: Phone width
- **WHEN** the page is opened in a 375 × 667 viewport
- **THEN** there is no horizontal scroll, body text is at least 16 px, and headings and links fit the width

#### Scenario: Desktop width
- **WHEN** the page is opened in a 1440 px wide window
- **THEN** the text column is centered and no wider than about 45 em

### Requirement: Link back to the game
The policy page SHALL have a link to the game's home page (`/`) of the same host.

#### Scenario: Back to the game
- **WHEN** a person on `https://staging.kruchaang.win/privacy/` taps the link to the game
- **THEN** `https://staging.kruchaang.win/` opens

### Requirement: Policy sections
The policy SHALL be in English and SHALL contain, each under its own heading: who runs the game and how to contact them about privacy; what data is collected; what it is used for; who processes it; storage on the device; how long data is kept; how to delete the account and data; guest accounts; children; changes to the policy; and the effective date.

#### Scenario: Sections present
- **WHEN** a reviewer reads the published page
- **THEN** each listed section is present with its heading
- **AND** the page names the operator (Roman Kolychev, a private individual in Thailand), the contact email `demozbox@gmail.com`, says it is not directed at children under 13, and shows an effective date
- **AND** no `<…>` placeholder is left in the page on any deploy

### Requirement: Policy matches the collected data
The "data collected" and "processors" sections SHALL list everything the game and the site send or store about a player, as found in the code at the time of the change, and SHALL NOT claim data the game does not collect. Statements of no ads, no selling of data and no analytics SHALL be made only while they are true.

#### Scenario: Data that the code collects is listed
- **WHEN** the policy is compared with the data inventory of this change
- **THEN** it names the Unity player id, the optional username and password, the Google account identity (through the Google ID token with the `openid email profile` scopes), the profile (name, gender, mascot, languages), the learning progress, local device storage, content downloads from Unity, and Cloudflare hosting logs
- **AND** it names Unity Technologies, Google and Cloudflare as processors

#### Scenario: A new data flow is added later
- **WHEN** a later change adds a sign-in provider, analytics, ads or another service that collects player data
- **THEN** that change updates the policy and its effective date in the same release

### Requirement: Account deletion section
The policy SHALL say that **Delete account** in the game removes the account and its saved progress, and how to ask by email for anything else (e.g. a guest account that can no longer be opened). This section SHALL be reachable directly at `/privacy/#delete`.

#### Scenario: Deletion link for a store
- **WHEN** someone opens `https://kruchaang.win/privacy/#delete`
- **THEN** the page scrolls to the deletion section, which names the in-game path (Profile → Log out → Delete account), says that it removes the account and its progress, and gives the contact email for other requests

### Requirement: Page in every WebGL build
Every WebGL build made from the project template SHALL contain `privacy/index.html` next to the game's `index.html`, with the same content as the template file, so deploying a build always deploys the policy.

#### Scenario: Fresh WebGL build
- **WHEN** a WebGL build is made with **Chang/Build/WebGL Release** or **Development**
- **THEN** `Builds/WebGL/Chang/privacy/index.html` exists and is identical to `Assets/WebGLTemplates/ChangPWA/privacy/index.html`

### Requirement: Service Worker does not replace the page
When the game's Service Worker controls the site, opening `/privacy/` SHALL show the policy from the network when online. When offline it SHALL show a cached copy of the policy if one exists, and SHALL NOT show the game page in its place.

#### Scenario: After playing the game
- **WHEN** a person played the game (the Service Worker is installed) and then opens `/privacy/` online
- **THEN** the current policy from the network is shown

#### Scenario: Offline
- **WHEN** the person is offline and opens `/privacy/`
- **THEN** either the cached policy or the browser's offline error is shown, never the game

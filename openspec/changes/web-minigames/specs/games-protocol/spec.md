# Spec Delta

## Purpose

Defines the contract between a host (Chang) and a minigame: the games catalog, the message protocol, its versions, and how a game behaves with and without a host, so that games in any engine can be opened from Chang and played standalone.

## ADDED Requirements

### Requirement: Games catalog schema
The catalog SHALL be a JSON document with a schema version and a list of games. Each game SHALL have an id, an icon URL, a title and description per language (English required), a game URL, the protocol version it speaks, the minimum host protocol version, the platforms it is offered on, and a web launch mode (`iframe` or `navigate`).

#### Scenario: Invalid entry
- **WHEN** a catalog entry lacks an English title or a URL
- **THEN** the catalog schema check in CI fails and the catalog is not deployed

### Requirement: Message envelope and versions
Every message between host and game SHALL be a JSON object with the protocol version, a type, an optional request id and a payload. A side SHALL ignore message types it does not know and SHALL answer a request it cannot serve with an error naming the request id.

#### Scenario: Unknown type
- **WHEN** a game receives a message type it does not know
- **THEN** it ignores it and keeps running

### Requirement: Message types of protocol 1
Protocol 1 SHALL define: game → host `ready`, `auth.refresh`, `exit`, `purchase.request`, `signin.request`, `error`; host → game `launch`, `auth.token`, `pause`, `resume`, `purchase.result`, `back`. A host and a game speaking protocol 1 SHALL work together on every transport (window messages, WebView bridge, navigation fragment).

#### Scenario: Pause from the host
- **WHEN** the host sends `pause` (app in background, tab hidden)
- **THEN** the game stops its time and sound until `resume`

#### Scenario: Back from the host
- **WHEN** the host sends `back` (the player pressed the system Back while the game is open)
- **THEN** the game sends `exit` (or shows its own exit control), and the host closes the game itself when no `exit` comes within 2 seconds or Back is pressed again

### Requirement: Login is skipped with a host token
A game opened with a host marker in its URL fragment SHALL show no login screen while it waits for the host's launch message (up to 5 seconds), and SHALL use the host's token when it comes. Only when no launch message comes, or the token is rejected, SHALL it show its own login.

#### Scenario: Opened from Chang
- **WHEN** Chang opens Myth Army and sends the launch message within 5 seconds
- **THEN** the player never sees Myth Army's login screen and plays as the same player as in Chang

#### Scenario: Opened by URL
- **WHEN** a player opens `mytharmy.kruchaang.win` directly
- **THEN** the game shows its login (Google or guest) and the player who signs in with the same Google account gets the same progress as in Chang

### Requirement: Hosted game has its own exit
A game opened with the host marker SHALL always show a visible exit control that sends `exit`, because not every host platform has a system back control.

#### Scenario: Exit inside Telegram
- **WHEN** Myth Army runs inside Chang in Telegram and the player taps the game's exit control
- **THEN** the game sends `exit` and Chang comes back

### Requirement: Tokens stay out of URLs and storage
A game SHALL keep a host token only in memory, SHALL remove a token fragment from the address at once, and SHALL accept host messages only from the hosts' origins listed in its build. Game pages SHALL send `Referrer-Policy: no-referrer`.

#### Scenario: Fragment cleared
- **WHEN** a game is opened in navigate mode with a token in the fragment
- **THEN** the address bar and the history entry no longer contain the token after the first frame

### Requirement: Purchase result values
`purchase.result` SHALL carry one of `success`, `cancelled`, `failed`, `not-available`, `signin-needed`, and the game SHALL show the product as owned only after reading the entitlement from the backend.

#### Scenario: Success then check
- **WHEN** a game receives `success` for `mytharmy.full`
- **THEN** it reads the player's entitlements from the backend and unlocks only if `mytharmy.full` is listed

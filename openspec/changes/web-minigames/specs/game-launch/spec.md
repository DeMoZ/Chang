# Spec Delta

## Purpose

Defines how Chang opens a minigame full screen on each platform, what it passes to the game, how it stays paused while the game runs, and how it returns when the game exits.

## ADDED Requirements

### Requirement: Full-screen game surface per platform
Chang SHALL open a game over its whole screen: on WebGL and in Telegram in an iframe over the Unity canvas, or by a full-page navigation when the catalog entry asks for it; on Android and iOS in an in-app WebView. Only one game SHALL run at a time.

#### Scenario: WebGL iframe
- **WHEN** a player opens Myth Army on `kruchaang.win` and its web launch mode is `iframe`
- **THEN** the game page fills the browser viewport over Chang and receives touches and keys

#### Scenario: WebGL navigation
- **WHEN** the web launch mode of a game is `navigate`
- **THEN** Chang saves the player's data, the same tab goes to the game page, and the game's exit brings the tab back to Chang, which starts without the Play button and shows the Games tab

#### Scenario: Android WebView
- **WHEN** a player opens Myth Army in the Android app
- **THEN** the game opens in a full-screen WebView inside the app, and the Android Back button asks the game to exit

### Requirement: Chang is paused while a game runs
While a game is open in an iframe or WebView, Chang SHALL stop its game time, its sounds and its rendering work beyond a minimal frame rate, and SHALL restore them when the game closes.

#### Scenario: Sound does not overlap
- **WHEN** a game is open over Chang
- **THEN** no Chang sound plays until the game closes

### Requirement: Token handoff without URLs or logs
When the player is signed in (a guest included), Chang SHALL give the game the player's current Unity Authentication access token and environment only by a message to the game's exact origin (iframe, WebView), or in navigate mode by a URL fragment. It SHALL never put the token in a query string, a log or the catalog request.

#### Scenario: Launch message
- **WHEN** the game page reports it is ready
- **THEN** Chang sends it the launch message with the token, the environment, the UI and learn languages, the platform and the safe area, addressed to the game's origin only

#### Scenario: Message from another origin
- **WHEN** a message reaches Chang from an origin that is not the open game's origin
- **THEN** Chang ignores it

#### Scenario: Token refresh
- **WHEN** the game asks for a new token
- **THEN** Chang answers with a token valid for at least five more minutes

### Requirement: Leaving a game
Chang SHALL close the game and return to the Games tab when the game sends exit, when the player uses Android's Back button (the WebView first offers it to the game as an exit request), or when the game does not report ready within 20 seconds. After a game closes, Chang SHALL reload the player's progress from the backend before showing it.

#### Scenario: Game exits
- **WHEN** the game sends exit
- **THEN** the surface closes, Chang resumes on the Games tab, and words the player answered in the game show their new marks in Chang

#### Scenario: Game does not load
- **WHEN** the game page does not report ready within 20 seconds
- **THEN** the surface closes and an error popup says the game could not be opened

### Requirement: Purchase and sign-in requests from a game
Chang SHALL answer a game's purchase request: in the dev environment by granting the product through the backend's dev grant; elsewhere with "not available" until a store change adds a provider. A guest's purchase request SHALL be answered with "sign-in needed". A game's sign-in request SHALL close the game and open the guest card on the Profile tab.

#### Scenario: Dev purchase
- **WHEN** a signed-in tester on `dev.kruchaang.win` buys `mytharmy.full` from inside Myth Army
- **THEN** the backend records the entitlement, and the game receives a success result

#### Scenario: Production purchase before stores exist
- **WHEN** a player on `kruchaang.win` asks to buy inside a game
- **THEN** the game receives "not available"

#### Scenario: Guest asks to sign in
- **WHEN** a guest's game sends a sign-in request
- **THEN** the game closes and the Profile tab opens with the guest card (Continue with Google / Save my progress)

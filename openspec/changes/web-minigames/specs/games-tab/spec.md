# Spec Delta

## Purpose

Defines the Games tab of Chang and the games catalog it shows, so that games can be added, changed or removed without a new Chang build.

## ADDED Requirements

### Requirement: Games tab in the lobby
The lobby tab bar SHALL have five tabs in this order: Words, Sentences, Repeat, Games, Profile. The Games tab SHALL show one card per game of the games catalog, in catalog order, each with the game's icon, title and description in the current UI language.

#### Scenario: Opening the Games tab
- **WHEN** a player taps the Games tab and the catalog lists Myth Army
- **THEN** a Myth Army card shows its icon, its title and its description in the UI language

#### Scenario: Missing translation
- **WHEN** the catalog has no title for the current UI language
- **THEN** the card shows the English title

### Requirement: Catalog comes from the backend
Chang SHALL download the games catalog of its environment from the backend each time the Games tab is opened (at most once a minute) and SHALL NOT contain any game list, game file or game code in its build. A game added to or removed from the catalog SHALL appear or disappear without a Chang build.

#### Scenario: A new game is published
- **WHEN** a game is added to the dev catalog and a tester reopens the Games tab on `dev.kruchaang.win` after a minute
- **THEN** the new card is shown without a new Chang deploy

#### Scenario: Catalog cannot be loaded
- **WHEN** the catalog request fails (offline, server error)
- **THEN** the tab shows the last catalog Chang loaded in this session, or an error text with a Retry button when there is none

### Requirement: Cards only for games this Chang can run
Chang SHALL show only games whose catalog entry lists the current platform (`webgl`, `telegram`, `android`, `ios`) and whose minimum host protocol version is not higher than Chang's protocol version.

#### Scenario: Game needs a newer Chang
- **WHEN** a catalog entry needs host protocol 2 and Chang supports protocol 1
- **THEN** the card is not shown

#### Scenario: Game not offered on a platform
- **WHEN** a catalog entry lists only `webgl` and `telegram` and Chang runs on Android
- **THEN** the card is not shown on Android

### Requirement: Card opens the game
Tapping a card SHALL open that game full screen as defined by `game-launch`.

#### Scenario: Tap a card
- **WHEN** the player taps the Myth Army card
- **THEN** Myth Army opens full screen and Chang is paused under it

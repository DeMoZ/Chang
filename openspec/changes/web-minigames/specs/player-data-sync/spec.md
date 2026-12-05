# Spec Delta

## Purpose

Defines how Chang keeps the player's profile and learning progress in the backend, shared with every game, with a local copy for offline use and the existing guest-to-account merge.

## ADDED Requirements

### Requirement: Backend is the cloud store
Chang SHALL load and save the profile and the vocabulary and sentence progress of every language through the backend of its environment, authenticated with the player's Unity Authentication token. Chang SHALL NOT read or write Unity Cloud Save.

#### Scenario: Progress follows the player
- **WHEN** a player answers words on WebGL and then signs in with the same Google account on Android (same environment)
- **THEN** Android shows the same marks

#### Scenario: Progress from a game
- **WHEN** a game records an answer for a word through the backend and the player returns to Chang
- **THEN** Chang shows the word's new mark

### Requirement: Saving changed entries only
After every answer Chang SHALL send only the word and sentence logs that changed, and the backend SHALL merge them per key, so that two writers (Chang and a game) never erase each other's answers.

#### Scenario: Two writers
- **WHEN** a game saved word A and Chang then saves word B for the same player
- **THEN** the backend keeps the game's log of A and Chang's log of B

### Requirement: Offline copy
Chang SHALL keep the local copy (PlayerPrefs) of the profile and progress. When the backend cannot be reached, Chang SHALL keep working from the local copy and SHALL send the entries changed while offline on the next successful save or load.

#### Scenario: Answers offline
- **WHEN** a player answers words while offline and the connection comes back
- **THEN** the answers reach the backend and are shown on another device

### Requirement: Guest to account merge
When a guest switches to an existing account, Chang SHALL merge the guest data into the account with the existing merge rules (`Docs/save-and-auth.md`) and save the result to the backend.

#### Scenario: Guest logs in to an existing account
- **WHEN** a guest with progress logs in to an account that has progress
- **THEN** the account keeps its logs, gains the guest-only words, and the backend holds the merged result

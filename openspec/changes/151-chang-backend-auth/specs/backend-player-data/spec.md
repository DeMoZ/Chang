# Spec Delta

## Purpose

Defines how Chang synchronizes player profile data and learning progress with the KruChaang backend alongside local device caching, replacing Unity Cloud Save.

## ADDED Requirements

### Requirement: Backend profile and progress synchronization
The game SHALL load and save the signed-in player's profile and per-language word and sentence progress through the KruChaang backend (`/v1/me/profile` and `/v1/me/progress/{lang}`), keeping a local device copy for fast startup and offline resilience. Timestamps written to and compared with the backend SHALL be UTC truncated to millisecond precision.

#### Scenario: Fresh device loads player data from the backend
- **WHEN** a signed-in player opens the game on a device with no local player data
- **THEN** the game loads the profile and language progress from the KruChaang backend, saves a local copy, and displays the player's profile and progress

#### Scenario: Newer local offline progress syncs to the backend
- **WHEN** a player answered questions while offline and later reconnects with the same player id
- **THEN** the game submits the updated logs to the backend progress merge endpoint and stores the merged result locally

#### Scenario: Local data belonging to a different player is discarded
- **WHEN** a different player signs in on a device that holds cached local data from a previous player
- **THEN** the game clears the previous player's local profile and progress before loading the signed-in player's data from the backend

#### Scenario: Millisecond timestamp normalization
- **WHEN** the game saves a profile or progress log entry
- **THEN** its UTC timestamp is truncated to whole milliseconds before saving and comparing so repeated loads do not treat identical timestamps as newer

### Requirement: Changed-only progress writes with transient retry
After answers in a lesson, the game SHALL send changed word and sentence progress logs to the backend merge endpoint without deleting untouched keys, retrying transient rate-limit (`429`, honoring `Retry-After`) and server (`5xx`) failures before surfacing an error.

#### Scenario: Answering updates only modified progress
- **WHEN** a player completes a question during a lesson
- **THEN** the game writes the updated log locally and posts the changed log entries to the backend progress merge endpoint
- **AND** progress for words and sentences not included in the request remains intact on the backend

#### Scenario: Transient backend rate limit or server error
- **WHEN** a backend save or load request receives HTTP `429` or `5xx`
- **THEN** the game retries up to three times using `Retry-After` (capped) or backoff before reporting a failure to the player

### Requirement: Unity Cloud Save is not used
The game SHALL NOT depend on Unity Authentication or Unity Cloud Save to load, save, merge, or erase player data.

#### Scenario: Full play loop without Unity Cloud Save
- **WHEN** a player signs in, completes a lesson, edits their profile, and reloads the game
- **THEN** all profile and progress reads and writes succeed through the KruChaang backend and local storage with no calls to Unity Authentication or Unity Cloud Save

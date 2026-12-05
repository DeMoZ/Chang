# Spec Delta

## Purpose

Defines the backend API that holds a player's profile, learning progress and game saves for Chang and every game, the merge rules that let several writers share it, and the deletion of all of it.

## ADDED Requirements

### Requirement: Profile
The backend SHALL store one profile document per player and environment, return it on read (empty when none exists), and replace it on write.

#### Scenario: First read
- **WHEN** a new player reads the profile
- **THEN** the backend answers with an empty profile, not an error

### Requirement: Progress logs per key
The backend SHALL store one vocabulary log per word key and one sentence log per sentence key, per player, environment and learn language, with the fields of Chang's logs (mark, success sequence, time of the last answer, recent answers). A read SHALL return all logs of a language.

#### Scenario: Read a language
- **WHEN** Chang reads the Thai vocabulary progress
- **THEN** it gets every Thai word log the player has, from Chang and from games

### Requirement: Merge on write
A write SHALL carry only changed logs. For a key that already exists the backend SHALL apply the merge rule of the `learning-rules` vectors: the later answer's mark, success sequence and time win; the recent answers of both are merged by time and cut to the log limit. A write SHALL never delete a key.

#### Scenario: Older write
- **WHEN** a log arrives whose last answer is older than the stored one
- **THEN** the stored mark stays and only the missing recent answers are added

#### Scenario: Same answer twice
- **WHEN** the same log is sent twice (a retry)
- **THEN** the stored log is the same as after the first write

### Requirement: Game saves
The backend SHALL keep one save per player, environment and game id: an opaque JSON value up to 256 KB with a revision number. A write SHALL name the revision it replaces; a write naming an older revision SHALL be refused with a conflict and the current save.

#### Scenario: Stale save
- **WHEN** a game on two devices saves, and the second device writes with the revision it read before the first write
- **THEN** the second write is refused with 409 and the current save, and the game decides what to keep

### Requirement: Delete the player's data
`DELETE /v1/me` SHALL remove the profile, progress, game saves and entitlements of the calling player in the token's environment, and answer success also when there was nothing to delete.

#### Scenario: Delete then read
- **WHEN** a player deletes their data and then reads the profile and progress with the same token
- **THEN** the profile is empty and no logs are returned

### Requirement: Limits and errors
The backend SHALL refuse requests over its size limits with 413 and more than 120 requests a minute from one player with 429, and SHALL answer errors as JSON with a code and a message, never with stack traces or other players' data.

#### Scenario: Too many requests
- **WHEN** one player sends 200 writes in a minute
- **THEN** the requests over the limit get 429 with a retry time

# Spec Delta

## Purpose

Tracks a player's consecutive-day lesson streak and daily completed-lessons goal using local calendar dates, persists and merges them with the player profile, and displays them in the lobby views.

## ADDED Requirements

### Requirement: Consecutive-day lesson streak tracking
The system SHALL track the player's consecutive local calendar days with at least one completed lesson (Learn or Repetition) and persist the streak count and last completed local calendar date (`yyyy-MM-dd`) with the player profile.

#### Scenario: First completed lesson starts a 1-day streak
- **WHEN** a player with no prior completed lesson finishes a lesson on a local calendar date
- **THEN** the persisted streak becomes `1` and the last completed local date is recorded as that date

#### Scenario: Second lesson on the same local day keeps the streak unchanged
- **WHEN** a player who already completed a lesson on the current local calendar date finishes another lesson on the same date
- **THEN** the streak count remains unchanged

#### Scenario: Lesson completed on the next local calendar day increments the streak
- **WHEN** a player whose last completed lesson date is yesterday finishes a lesson today
- **THEN** the streak count increments by `1` and the last completed local date updates to today

#### Scenario: Lesson completed after missing at least one local calendar day resets the streak
- **WHEN** a player whose last completed lesson date is earlier than yesterday finishes a lesson today
- **THEN** the streak resets to `1` and the last completed local date updates to today

#### Scenario: Abandoned lesson does not update streak or daily goal
- **WHEN** a player exits a lesson before reaching the lesson result screen
- **THEN** neither the streak count, the last completed date, nor today's completed lesson count changes

#### Scenario: Device clock earlier than last recorded date does not inflate or break streak
- **WHEN** the current local calendar date is earlier than the persisted last completed date
- **THEN** the active streak stays intact without resetting to `0`, and completing a lesson keeps the last completed date without inflating the streak count

### Requirement: Active streak expiration check on display
The system SHALL evaluate the displayed streak against the current local calendar date so an expired streak displays as `0` without waiting for a new lesson.

#### Scenario: Streak remains visible on the day after the last lesson
- **WHEN** the player's last completed lesson date is today or yesterday
- **THEN** the displayed streak equals the stored streak count

#### Scenario: Expired streak displays as zero
- **WHEN** the player's last completed lesson date is two or more local calendar days before today, or no lesson has ever been completed
- **THEN** the displayed streak is `0`

### Requirement: Fixed daily lesson goal tracking
The system SHALL track the number of lessons completed on the current local calendar date against a fixed daily goal target of `3` lessons and reset the displayed count to `0` on a new local calendar day.

#### Scenario: Completing lessons increments today's daily goal count
- **WHEN** a player finishes their first and second lessons on the current local calendar date
- **THEN** today's completed lessons count becomes `1` and then `2` out of `3`

#### Scenario: Daily goal count resets on the next local calendar day
- **WHEN** the local calendar date advances past the last completed lesson date
- **THEN** today's displayed completed lessons count is `0` out of `3`

#### Scenario: Exceeding the daily goal preserves actual count and clamps progress bar
- **WHEN** a player completes `4` lessons on the current local calendar date
- **THEN** the daily goal text displays `4 / 3` (localized) and the progress bar fill is clamped at `100%`

### Requirement: Persistence, account deletion, and guest upgrade merge
The system SHALL store streak and daily goal activity in the player profile across local and cloud saves, clear it on account deletion, and merge it without losing progress when a guest switches to an existing account.

#### Scenario: Activity persists across sessions
- **WHEN** a player completes a lesson and restarts the app
- **THEN** the stored streak and today's completed lesson count are restored from the player profile

#### Scenario: Guest upgrade merges same-day and consecutive-day activity
- **WHEN** a guest with recorded lesson activity signs in to an existing account
- **THEN** same-day completed lessons are summed with the larger streak preserved, consecutive-day dates preserve a continuous streak where applicable, and an empty side adopts the other side's activity

#### Scenario: Account deletion clears streak and daily goal
- **WHEN** a player deletes their account
- **THEN** the profile resets with streak `0`, daily goal `0`, and no last completed date

### Requirement: Lobby streak chip and profile activity cards
The system SHALL display the active streak on the Words and Sentences book headers as a non-interactive chip (including when `0`), and display both the streak card and the daily goal card with its progress bar on the Profile tab using localized labels with English fallbacks.

#### Scenario: Streak chip shows current streak on Words and Sentences tabs
- **WHEN** the player opens the Words tab or the Sentences tab
- **THEN** the header streak chip is visible, non-interactive, and displays the current streak number (including `0`)

#### Scenario: Profile tab displays streak card and daily goal card
- **WHEN** the player opens the Profile tab
- **THEN** the streak card displays the current streak number and localized `day streak` label, and the daily goal card displays the localized `Daily goal` label, localized `{completed} / 3 lessons` counter, and a progress bar reflecting `completed / 3` clamped to `[0, 1]`

#### Scenario: Changing interface language updates profile activity labels
- **WHEN** the player changes the interface language on the Profile tab
- **THEN** the streak card label, daily goal title, and daily goal progress text immediately reflect the newly selected language (falling back to English for keys not yet downloaded from Google Sheets)

# Spec Delta

## Purpose

Defines what the in-game **Delete account** removes — the player's account, the progress saved in the cloud and the copy kept on the device — and what happens when the deletion fails, so that the privacy policy's promise about deletion is true.

## ADDED Requirements

### Requirement: Delete account removes the cloud progress
After a successful **Delete account**, the player's data saved in Unity Cloud Save in the game's current environment (the profile and the progress of every language, and any other key the game wrote for that player) SHALL no longer exist.

#### Scenario: Full account deletes itself
- **WHEN** a signed-in player with a username or Google account and saved progress confirms **Delete account**
- **THEN** the account is deleted, the player is signed out
- **AND** Cloud Save of that environment has no keys for that player id

#### Scenario: Guest deletes itself
- **WHEN** a signed-in guest who can reach **Delete account** confirms it
- **THEN** the anonymous account and its Cloud Save keys in that environment are deleted the same way

### Requirement: Delete account removes the local copy
After a successful **Delete account**, the device SHALL no longer keep that player's profile, progress or pending guest data in the game's local storage.

#### Scenario: Local data after deletion
- **WHEN** the deletion succeeds and the game returns to the sign-in screen
- **THEN** the local storage has no profile, progress or pending guest data of the deleted player
- **AND** a new guest started on this device begins with empty progress

### Requirement: Failed deletion keeps the account usable
If deleting the cloud data fails (no network, a service error), the game SHALL NOT delete the account and SHALL show the existing error message. The player SHALL stay signed in and can try again.

#### Scenario: Offline deletion
- **WHEN** the device is offline and the player confirms **Delete account**
- **THEN** an error is shown, the account still exists, and the cloud and local progress are unchanged

#### Scenario: Account deletion fails after the cloud data is gone
- **WHEN** the game deletes the cloud data itself before the account (Unity does not do it with the account), the cloud data was deleted, but deleting the account fails
- **THEN** an error is shown and the player stays signed in
- **AND** confirming **Delete account** again deletes the account and its data (the local copy stays and may be re-uploaded until the retry)

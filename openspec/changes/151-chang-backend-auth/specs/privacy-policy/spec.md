# Spec Delta

## MODIFIED Requirements

### Requirement: Policy matches the collected data
The "data collected" and "processors" sections SHALL list everything the game and the site send or store about a player, as found in the code at the time of the change, and SHALL NOT claim data the game does not collect. Statements of no ads, no selling of data and no analytics SHALL be made only while they are true.

#### Scenario: Data that the code collects is listed
- **WHEN** the policy is compared with the data inventory of this change
- **THEN** it names the KruChaang backend player id, linked sign-in methods (optional username and Argon2id-hashed password, Google account id and masked email display hint from the `openid email profile` ID token), active session refresh token hash, the profile (name, gender, mascot, languages), the learning progress, local device storage, content downloads from Unity CCD, and Cloudflare hosting/analytics
- **AND** it states that account, linked methods, and progress are stored on KruChaang's own backend server (with encrypted backups in Cloudflare R2) rather than Unity Authentication or Unity Cloud Save
- **AND** it updates the guest accounts section to state that when a guest switches to an existing account, the guest account is merged and deleted automatically rather than left behind on Unity's side
- **AND** it updates the effective date to match this release

#### Scenario: A new data flow is added later
- **WHEN** a later change adds a sign-in provider, analytics, ads or another service that collects player data
- **THEN** that change updates the policy and its effective date in the same release

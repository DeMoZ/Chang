# Spec Delta

## Purpose

Defines where the backend and the game sites run, how a change reaches dev and production, and that the whole platform can be set up and deployed from its repo, independent of any one development computer.

## ADDED Requirements

### Requirement: Two backend environments
The backend SHALL run as two stacks: dev at `dev-api.kruchaang.win` and production at `api.kruchaang.win`, each with its own database and secrets. The dev stack SHALL hold no production secret, and its player endpoints SHALL accept only `dev` tokens (it is not behind Cloudflare Access, so the dev apps and games can call it).

#### Scenario: Isolation
- **WHEN** the dev stack's settings are listed by name
- **THEN** none of them is a production database password or production key

### Requirement: Deploy dev automatically, production by promotion
Every merge to the platform repo's `main` that passes CI SHALL deploy the backend to dev. Production SHALL change only by a manual promotion of a build that already runs on dev, without rebuilding it, and a promotion SHALL be revertible to the previous build.

#### Scenario: Promotion
- **WHEN** the owner runs the promotion
- **THEN** production runs the exact image dev runs, and the previous production image can be redeployed by the same workflow

### Requirement: Game sites
Each game SHALL be hosted at `<game>.kruchaang.win` (production) and `dev-<game>.kruchaang.win` (dev, behind Cloudflare Access), with production deployed only from a build checked on dev.

#### Scenario: Dev game
- **WHEN** a tester opens `dev-mytharmy.kruchaang.win`
- **THEN** Cloudflare Access asks for the tester's email code first

### Requirement: Reproducible from the repo
Builds and deploys of the backend SHALL run in CI, not on a developer computer. The repo SHALL document every account, DNS record, secret name and VM setup step (no secret values), and a setup script SHALL turn a fresh Ubuntu VM into a working stack.

#### Scenario: New development computer
- **WHEN** the owner moves to a new computer with only git, the documented tools and the password manager
- **THEN** following the repo's setup document lets them build, test and deploy the backend, with nothing copied from the old computer

### Requirement: Backups
The production database SHALL be backed up daily off the VM, and a restore SHALL be documented and tested once.

#### Scenario: Restore test
- **WHEN** the latest backup is restored into the dev stack by the documented steps
- **THEN** the dev backend serves the restored players' data

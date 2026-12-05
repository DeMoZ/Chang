# Proposal

## Why

GitHub issue #136: the close button (X, top right) of the Account card (Profile → Log out) does nothing. It highlights on hover, but `OnCloseClick` is never logged; Back, Delete and Log out work. A player can leave the card only by logging out, and the `player-account-deletion` path "account deletion failed after the cloud data was erased → closing the account view reloads the game to the empty profile" cannot run on a device.

The cause is in the generated view, not in input handling: `LogInView._closeBtn` is wired to a disabled, stale copy of the Close button that the Penpot import left under `Header`, while the X the player sees is a second copy at the card root with no listener (see `design.md`). It is not WebGL-specific; the Editor has the same wiring.

## What Changes

- `DesignViewsBuilder.BuildLogin` wires `_closeBtn` to the Close button where the design has it now (a direct child of the Account card), not to `Header|Close`.
- `LoginView.prefab` is regenerated with **Chang → Design System → Build Views** (batch `DesignViewsBuilder.BuildAll`); the only intended prefab change is the `_closeBtn` reference.
- A first EditMode test assembly (`Assets/Project/Tests/EditMode`) with a test that loads the generated `LoginView.prefab` and checks that each account-view button `LogInView` uses is enabled, not under a hidden node of its card, and that `_closeBtn` is the card's visible Close.
- `Docs/ui-design-system.md` notes that the import disables (not deletes) nested component copies the design moved or removed, so builder paths must follow the design's current hierarchy; it also says where the EditMode tests live and how to run them.

Out of scope:

- The Penpot importer's handling of stale nested instances (disabling instead of deleting) and the stale `Header/Close` copy in `Components/AccountCard/Default.prefab`; no re-import of the design.
- Any change to `LogInView`, `LogInController` (the `DMZ.Legacy.LoginScreen` submodule) or `AuthorizationService`: the click handling there is correct.
- Other views and buttons, other design changes, the deletion flow itself (#131 behaviour stays as specified).
- An Addressables/content release: `LoginView.prefab` is built into the player (see `design.md`).

## Capabilities

### New Capabilities

- `account-view`: the signed-in player's account view (Profile → Log out): the Account card's buttons, in particular that the close button closes the view and returns the player to the game, and what closing it triggers.

### Modified Capabilities

None. `player-account-deletion` already requires that closing the account view after a failed deletion reloads the game; this change makes that requirement reachable without changing it.

## Impact

- Code: `Assets/Project/Scripts/Editor/DesignSystem/DesignViewsBuilder.Login.cs` (one query).
- Generated asset: `Assets/Project/UI/Views/LoginView.prefab` (the `_closeBtn` reference).
- New tests: `Assets/Project/Tests/EditMode/Chang.Tests.EditMode.asmdef`, `LoginViewPrefabTests.cs` (+ `.meta`).
- Docs: `Docs/ui-design-system.md`.
- Release: a new client (player) build is needed for WebGL and Android; no content (CCD) release.

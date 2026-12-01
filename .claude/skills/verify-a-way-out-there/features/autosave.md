# Autosave

The game saves slot 0 by itself on dock, undock, purchase, upgrade, app pause and quit, and loads slot 0 when Play starts (or starts a new game there if there is no file). Players never see a save screen; their credits, cargo and parts are simply there next time.

## Sub-features

- `save-on-event` docking, undocking, buying or upgrading writes slot 0.
- `save-load-start` Play loads slot 0, and the ship starts with the saved credits and cargo.
- `save-new-game` with no slot 0, Play starts a new game and writes one.
- `save-blocked` an unreadable slot 0 turns autosave off rather than overwriting it.

## How to get to it (user POV)

- Dock and undock at the port, or buy something there.
- Stop and start Play.

## Driving it with Unity MCP

Preconditions:

- Doctor reports no empty wiring on `GameSession` or `Ship`.
- Saves backed up (launch step 1). The restore after the run copies what the game wrote to `$run/saves-after-run/`.

- **Save on dock.** Run the dock journey (`dock-port.md`). The console shows `[Save] Autosave (dock).` and `[Save] Slot 0 saved: ...`. After cleanup, `saves-after-run/slot_0.json` differs from `saves-backup/slot_0.json`. Compare with `Get-FileHash`.
- **Load on start.** Note `before.credits` from the first hold-keys step. Stop, then Play again without restoring. The new first `before.credits` matches the last state of the previous Play. The console shows `[Save] Slot 0 loaded`.
- **New game.** Only with the user's OK, in a run that has a backup: move `slot_0.json` aside, then Play. The console shows `[Save] New game in slot 0.`

## Gotchas

- Not yet proven: on 2026-11-30 `GameSession.ships` was empty, so `GameSession` turned off. Nothing loaded or saved, and the 2026-11-30 prototype's saves-after-run was byte-identical to its backup.
- Always restore through `saves.ps1`, never by hand. It checks hashes.
- Never edit `slot_0.json` to set up a test. Save data refers to content by ID, and a hand-edit can corrupt the user's game.

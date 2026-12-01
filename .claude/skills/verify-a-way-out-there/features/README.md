# A Way Out There verification map

This folder is the maintained list of what a player can do in A Way Out There and how to prove each thing in the open Editor. Read `../SKILL.md` first (launch, doctor, cleanup), then use the matching feature file as the recipe.

## Baseline preconditions

- Unity 6000.6.10f1 is open on `Assets/Scenes/GameScene.unity`, not playing, scene not dirty.
- The saves folder is backed up to `$run/saves-backup/` (`scripts/saves.ps1 -Action Backup`).
- Doctor reports `wiring empty-required-fields=0`. If it doesn't, every journey that needs a turned-off component fails. Report the doctor lines, don't patch around them.
- After Play, `ready.cs` reports `focused=GameView` and `levelTime` above 1.0.
- The game starts from slot 0, so start state depends on the user's save. Read the first hold-keys `before` block instead of assuming credits, cargo or position.

## Driving conventions

- Keys go through `snippets/hold-keys.cs` only. Port menu buttons go through `snippets/ui-press.cs`, by visible label.
- Steer with `snippets/nearby.cs`: short holds, then look again.
- One player ship only (`PlayerShip`, `ship_1`). Split-screen isn't in the scene yet.
- Never call game methods to cause a result. Reading state is fine.

## Proof and skip reporting

- Each step keeps its `<label>.json` (action plus state before and after). Add a screenshot at the moment the result shows on screen.
- A mutation (credits, cargo, upgrade) needs the JSON change and, when it autosaves, the save file in `saves-after-run/`.
- Report a journey you couldn't reach with the step that failed and the unmet precondition, such as a doctor wiring line. Never report it as verified through a different path.

## Feature entry contract

Each feature file has an H1, one paragraph of player-visible behaviour, then exactly these H2s: `Sub-features`, `How to get to it (user POV)`, `Driving it with Unity MCP`, `Gotchas`.

## Features

- [Fly the ship](./fly.md): thrust in four directions, drift, map boundary. **Proven 2026-11-30.**
- [Dock at the space port](./dock-port.md): landing, port menu tabs, launch.
- [Collect with the tractor beam](./tractor-collect.md): deploy, catch, reel in, cargo full.
- [Mine asteroids with the laser](./laser-mining.md): fire, break a rock, "need a better laser".
- [Autosave](./autosave.md): saves on dock, undock and purchase, and loads on start.

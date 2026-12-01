# Mine asteroids with the laser

Holding Space fires the mining laser forward. A beam hitting an asteroid the laser can handle mines it until it breaks into collectible items. If the asteroid is too big for the installed laser, the ship's AI says it needs a better laser.

## Sub-features

- `laser-fire` the beam shows while Space is held and stops on release.
- `laser-mine` an asteroid within range and size breaks apart and drops items.
- `laser-too-big` a too-large asteroid triggers the AI line `GetBetterLaser`.

## How to get to it (user POV)

- Fly so the ship's nose points at an asteroid (`nearby.cs` lists `NEAR asteroid`).
- Hold Space (gamepad X / west button).

## Driving it with Unity MCP

Preconditions:

- Doctor reports no empty wiring on `LaserController`, `Ship` or `AsteroidSpawner`.

- **Fire.** `fill.ps1 -Snippet hold-keys -RunDir $run -Set "LABEL=laser-fire,KEYS=Space,SECONDS=1"`. While it is held, take screenshot `NAME=laser-beam` in the same turn: the beam is visible.
- **Mine.** Line up below an asteroid (W points the nose up from the start). Hold Space for 3–5 s. Afterwards `nearby.cs` no longer lists that asteroid and lists new items near its old position.
- **Too big.** Fire at a large asteroid. The AI speech panel shows the "better laser" line. Take a screenshot.

## Gotchas

- Not yet proven: on 2026-11-30 `LaserController.ship` and `AsteroidSpawner.pool` were empty.
- Space is also bound to Jump, which nothing in the game uses. Harmless.
- The beam wobbles, so aim at the asteroid's centre and keep holds short while lining up.

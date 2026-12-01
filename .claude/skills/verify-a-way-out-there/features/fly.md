# Fly the ship

The player steers the ship around the system with WASD or the arrow keys (gamepad: left stick). The ship accelerates while a key is held, keeps drifting after release, and plays its thruster effects while moving.

## Sub-features

- `fly-thrust` holding a direction key moves the ship that way.
- `fly-drift` the ship keeps some speed after the key is released.
- `fly-diagonal` two keys at once move it diagonally.
- `fly-boundary` the ship can't leave the map (`MapBoundary` Top/Bottom/Left/Right).

## How to get to it (user POV)

- Start Play: the ship waits just above the space port at about (0, -29.4).
- Press W/A/S/D or the arrow keys.
- Gamepad left stick or d-pad. Not driven by this skill: there's no virtual gamepad.

## Driving it with Unity MCP

Preconditions:

- Launch steps 1–6 done, `ready.cs` shows `PlayerMovement.enabled=True` and `map=Player`.

- **Thrust up.** Hold W for 1.5 s: `fill.ps1 -Snippet hold-keys -RunDir $run -Set "LABEL=fly-up,KEYS=W,SECONDS=1.5"`. In `fly-up.json`, `after.pos` y is several units above `before.pos` y. Proven run `Logs/verify/fly-20261130-173312`: -29.40 → -23.45, `vel` (0.00, 2.84).
- **Drift.** Right after, `fill.ps1 -Snippet screenshot -RunDir $run -Set "NAME=fly-after"`. The `SHOT` line's ship position is past `fly-up.json`'s `after.pos`, because the ship kept drifting. Proven run: -22.00. The PNG shows the ship with its thruster flame.
- **Sideways and diagonal.** `KEYS=D`, then `KEYS=W;A`. x (and y) change in the pressed directions.
- **Don't go down first.** S from the start position flies into the port and starts docking; see `dock-port.md`.

## Gotchas

- Keys do nothing unless the Game view has focus. Rerun `ready.cs` after touching other Editor windows.
- The camera follows the ship, so screenshots look alike. Movement proof is `pos` in the JSON.
- Compare positions, not `vel`, for movement proof. Velocity is a single moment; position is the result.
- Only up (W) and drift are proven so far. Sideways, diagonal and the boundary are still recipes.
- A `SHIP _ TEXT` placeholder label shows under the ship in the 2026-11-30 run. It's in the scene as-is, not a verification artifact.

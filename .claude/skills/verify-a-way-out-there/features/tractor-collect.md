# Collect with the tractor beam

The player deploys the tractor beam, catches a floating item that fits the beam, and reels it in. The item goes into the hold, a cargo icon appears in the cargo HUD and the capacity text goes up. When the hold is full the item is refused with a "cargo full" banner and nothing is lost.

## Sub-features

- `tractor-deploy` Shift toggles the beam on and off. It overheats if held too long.
- `tractor-catch` an item smaller than the beam snaps to it and the ship stops.
- `tractor-reel` R pulls the caught item in, and it is added to cargo.
- `tractor-full` a full hold refuses the item and shows the full banner.

## How to get to it (user POV)

- Fly near a floating item (`nearby.cs` lists `NEAR item`).
- Press Shift (or Right Shift; gamepad left shoulder) to deploy, then R (gamepad right shoulder) to reel in.

## Driving it with Unity MCP

Preconditions:

- Doctor reports no empty wiring on `TractorBeam`, `Ship`, `CargoManager` or `CollectibleItemSpawner`.
- `nearby.cs` lists at least one item. If none, wait a few seconds for the spawner and look again.

- **Approach.** Steer toward the nearest item in short holds until `nearby.cs` shows it within about 3 units.
- **Deploy.** `fill.ps1 -Snippet hold-keys -RunDir $run -Set "LABEL=tractor-deploy,KEYS=LeftShift,SECONDS=0.2"`. Screenshot `NAME=tractor-beam`: the beam is visible.
- **Reel in.** `-Set "LABEL=tractor-reel,KEYS=R,SECONDS=2"`. In the JSON, `after.cargoUsed` is above `before.cargoUsed` and `after.cargo` has the new item id. Screenshot `NAME=cargo-hud`: a new cargo icon and the higher capacity text.

## Gotchas

- Not yet proven: on 2026-11-30 `TractorBeam.ship`, `CargoManager.ship` and `CollectibleItemSpawner.pool` were empty, so these components were turned off.
- Shift is a toggle: pressing it again releases the beam.
- Only one item at a time. An item wider than the beam isn't caught.
- Catching an item freezes the ship, which is expected.

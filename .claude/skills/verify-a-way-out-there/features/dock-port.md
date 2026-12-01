# Dock at the space port

Flying into the space port lands the ship: the doors open, the ship sinks into the bay, the doors close, and the port menu opens with Sell, Buy and Upgrades tabs. Leaving the menu launches the ship back out above the port. Docking and undocking each autosave.

## Sub-features

- `dock-land` touching the port hull lands the ship and switches input to the UI map.
- `dock-menu` the port menu opens about 7 s after touching the port.
- `dock-tabs` the Sell, Buy and Upgrades tabs each show their page. Empty cargo shows the empty-cargo message on Sell.
- `dock-sell` Sell lists cargo and selling adds credits (needs cargo; see tractor-collect).
- `dock-upgrade` Upgrades lists parts sold here with price and trade-in; buying one installs it.
- `dock-launch` closing the menu opens the doors and flies the ship back to (0, -29.4) on the Player map.

## How to get to it (user POV)

- From the start position, fly down (S) into the port below the ship.
- From anywhere: fly to the port (`nearby.cs` prints `NEAR port` and its keys).

## Driving it with Unity MCP

Preconditions:

- Doctor reports no empty wiring on `SpacePortManager`, `SpacePortUI`, `GameSession` or `Ship`.
- `ready.cs` shows `levelTime` above 1.0. Triggers are ignored for the first second after load.

- **Land.** Hold S for 1 s: `fill.ps1 -Snippet hold-keys -RunDir $run -Set "LABEL=dock-approach,KEYS=S,SECONDS=1"`. In the JSON, `after.map` is `UI`.
- **Menu opens.** Wait 8 s, then `fill.ps1 -Snippet ui-press -Set "BUTTON="`. The list includes the tab buttons and the Sell All button. Screenshot `NAME=dock-menu`.
- **Tabs.** Press each tab by its label from the list. Screenshot each page.
- **Upgrade.** On Upgrades, press a row's buy button. Credits drop by the listed price (`hold-keys` with `KEYS=` isn't valid; take a fresh state with a 0.1 s hold of an unbound key such as `KEYS=F12`). The console shows `[Upgrades] ship_1 bought ...`.
- **Launch.** Press the close or launch button. After about 6 s, a hold-keys step shows `map=Player` and `pos` y near -29.4.

## Gotchas

- Not yet proven: on 2026-11-30 the scene had empty `[Required]` fields on `SpacePortManager.session`, `SpacePortUI.port`, `GameSession.ships` and `Ship.*`, so docking couldn't run. Prove it once doctor is clean.
- Landing moves the ship with a coroutine, not physics. Don't hold keys during the landing.
- The menu waits 5 s of real time after the doors close. Don't screenshot too early.
- Docking autosaves slot 0. The run's backup and restore covers that.

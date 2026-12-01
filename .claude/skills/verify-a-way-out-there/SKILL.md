---
name: verify-a-way-out-there
description: Drive A Way Out There (Unity 6 2D space salvage game) in the user's open Unity Editor through the Unity MCP tools, pressing real keyboard keys in Play mode and capturing screenshots and ship-state JSON as proof. Use to prove a gameplay change works (flying, tractor beam, laser mining, docking and the port menu, saving) instead of stopping at "it compiles".
---

# Verify A Way Out There

The game runs only inside the user's open Unity Editor (`C:/Program Files/Unity/Hub/Editor/6000.6.10f1`), scene `Assets/Scenes/GameScene.unity`. There is no player build and no second instance. You drive it with the `mcp__unity-mcp__*` tools (load them with ToolSearch: `select:mcp__unity-mcp__Unity_ManageEditor,mcp__unity-mcp__Unity_RunCommand,mcp__unity-mcp__Unity_ReadConsole,mcp__unity-mcp__Unity_ManageScene`).

Helpers live next to this file:

- `scripts/saves.ps1` backs up and restores the real save folder around a run.
- `scripts/fill.ps1` prints a snippet with its `__TOKENS__` filled. Pass its stdout, unchanged, as `Code` to `Unity_RunCommand`.
- `snippets/*.cs` are the drive and observe steps: `doctor`, `ready`, `hold-keys`, `screenshot`, `nearby`, `ui-press`. Each file's header says what it does and which tokens it takes.

Run every PowerShell line below from the repo root (`c:\Users\mandy\Documents\A Way Out There`).

## Isolation: one shared Editor

- This is the user's own Editor. Never drive it while they are in Play mode or have the scene open with unsaved changes; doctor reports both. Ask first.
- Play mode **loads and autosaves the real slot 0** at `C:/Users/mandy/AppData/LocalLow/DefaultCompany/A Way Out There/saves/slot_0.json`. Always back the folder up before Play and restore it after Stop. Autosave fires on dock, undock, purchase and upgrade.
- Changes made in Play mode are discarded at Stop. Never save the scene during a verification run, and never edit scenes or prefabs to make a journey pass.
- Never start a second Unity process.

## Launch

1. Make a run folder and back up the saves. Name it `<feature>-<timestamp>`:
   ```powershell
   $run = "Logs/verify/fly-" + (Get-Date -Format 'yyyyMMdd-HHmmss')
   powershell -NoProfile -ExecutionPolicy Bypass -File .claude/skills/verify-a-way-out-there/scripts/saves.ps1 -Action Backup -RunDir $run
   ```
2. Run **Doctor** (below) in Edit mode and read the result.
3. `Unity_ReadConsole` with `Action: Clear`, then `Unity_ManageEditor` with `Action: Play`, `WaitForCompletion: true`.
4. Entering Play reloads scripts, so the MCP bridge drops for about 10–15 s ("Unity not detected"). Wait about 15 s (`Start-Sleep -Seconds 15`), then call `Unity_ManageEditor` `GetState` until it answers with `IsPlaying: true`.
5. Run `snippets/ready.cs` (no tokens). It focuses the Game view and un-pauses. **Ready** means its output shows `focused=GameView`, `levelTime` above 1.0 (docking ignores triggers for the first second) and the components your journey needs show `enabled=True`.
6. Read the console: `Unity_ReadConsole` `Action: Get`, `Types: ["Error","Warning"]`, `Format: Plain`, `IncludeStacktrace: false`, `Count: 50`. The MCP bridge logs many `Log` lines, so filter to errors and warnings. A `[Wiring]` error means that component turned itself off.

## Doctor

Run in Edit mode before Play, and again whenever something looks off:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .claude/skills/verify-a-way-out-there/scripts/fill.ps1 -Snippet doctor
```

Pass the output as `Code` to `Unity_RunCommand`. Worth driving only when it reports:

- `playing=False`, `compiling=False`, `scene=Assets/Scenes/GameScene.unity`, `dirty=False`.
- `wiring empty-required-fields=0`. Any `DOCTOR wiring:` line with `active=True` is a component that will turn itself off in Awake. Journeys that need it will fail: report it, don't work around it. Lines with `active=False` (such as `OLD_SpacePortMenu`) are unused objects and don't block anything.

The snippets only use `result.Log`, so `success: false` from `Unity_RunCommand` means the snippet threw or didn't compile. Read its log.
- `DOCTOR event` lines resolve every ship action. Expected keys: Move = WASD/arrows → `PlayerMovement.Move`; Attack = Space → `ShipSystemsManager.OnSelectLaser`; DeployTractorBeam = Shift / Right Shift → `ShipSystemsManager.OnSelectTractor`; PullBeam = R → `TractorBeam.PullBeam`. The Inspector may show stale names such as "New action"; trust the doctor line.

## Drive

Keyboard only reaches the game while the Game view has focus (`PointersAndKeyboardsRespectGameViewFocus`), so run `ready.cs` again whenever you have touched other Editor windows.

- **Hold keys** (the user path: Input System → PlayerInput → the game's handler):
  ```powershell
  powershell -NoProfile -ExecutionPolicy Bypass -File .claude/skills/verify-a-way-out-there/scripts/fill.ps1 -Snippet hold-keys -RunDir $run -Set "LABEL=fly-up,KEYS=W,SECONDS=1.5"
  ```
  Several keys at once: `KEYS=W;D`. Key names are `UnityEngine.InputSystem.Key` values (`W`, `A`, `S`, `D`, `Space`, `LeftShift`, `R`). The call returns at once. Wait `SECONDS + 1` s, then read `$run/<LABEL>.json`, which holds the ship state before and after: position, velocity, action map, and credits and cargo when `Ship` is enabled.
- **Where to fly:** `fill.ps1 -Snippet nearby` lists the closest items, asteroids and the port, with the keys that point toward each. Steer in short holds (0.3–1 s), then run nearby again. The ship drifts after release, so stop with a short opposite-key hold.
- **Port menu (UI map):** `fill.ps1 -Snippet ui-press -Set "BUTTON="` lists visible buttons. `-Set "BUTTON=<label>"` presses one with a pointer click. It refuses hidden or disabled buttons, because a player can't press them either.

Never call game methods directly (`Ship.AddCargo`, `SpacePortUI.OpenMenu`, `BuyUpgrade`, setting fields) to make a journey happen. Those are internal setters, not proof. Reading state is fine.

## Evidence

Everything goes in `$run` (`Logs/verify/<feature>-<timestamp>/`, gitignored, kept after cleanup):

- `<label>.json` from each hold-keys step: the action and the state before and after.
- `<name>.png` from `fill.ps1 -Snippet screenshot -RunDir $run -Set "NAME=<name>"`: the Game view as the player sees it, HUD included. It is written at the end of the frame, so wait 1 s. It is about 2 MB at 4K; view it with Read.
- `console.txt`: paste the errors and warnings from `Unity_ReadConsole` into it with the Write tool.
- `saves-after-run/` (written by the restore) is what the game autosaved during the run. Use it to prove saving happened.

Proof standards:

- Drive the real input path and show the action plus the resulting state. A screenshot alone is not proof; the camera follows the ship, so movement shows up in `pos`, not in the picture.
- Check side effects as well as what's on screen: credits or cargo in the JSON, a `[Save] Slot 0 saved` console line, and the autosave file in `saves-after-run/`.
- If the game paused itself on entry (`wasPaused=True` from ready), quote the console errors in the report.

## Cleanup

1. `Unity_ManageEditor` `Action: Stop`, `WaitForCompletion: true`. The bridge drops again; wait about 10 s.
2. Restore the saves. This also copies what the run wrote to `$run/saves-after-run/` first:
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File .claude/skills/verify-a-way-out-there/scripts/saves.ps1 -Action Restore -RunDir $run
   ```
   It must print `hashes match`. If it fails, the backup is still in `$run/saves-backup/`. Tell the user and stop.
3. Confirm the evidence is still in `$run` (`Get-ChildItem $run`).
4. Run doctor again: `playing=False`, `dirty=False`. Never save the scene.

Run cleanup after every failed attempt too.

## Feature map

`features/README.md` indexes the user-facing journeys. Use the matching file as the recipe, and drive every entry point it lists before calling a feature verified.

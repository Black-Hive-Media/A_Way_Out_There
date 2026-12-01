# A Way Out There

A casual, family-friendly space salvage and trading game with no combat. You fly a small ship, pull floating salvage aboard with a tractor beam, mine asteroids with a laser, and trade at space ports in an economy that keeps moving while you play. Nothing is ever destroyed and deliveries never fail.

It's built for 1–4 players in local split-screen, up to two per ship (a Pilot and a Co-pilot), on PC, Nintendo Switch and Xbox. Split-screen hasn't been built yet: today the game is single-player on PC.

## What works today

- **Flying**: thrust and turn with drifting, top-down physics. The ship AI warns you near the edge of the map.
- **Salvage and mining**: a tractor beam pulls floating items aboard; it heats up as you use it. A mining laser cuts asteroids into items, and better lasers cut bigger rocks.
- **Cargo**: a hold measured in cargo units, with HUD icons and a ship AI that comments on what you pick up.
- **Space ports**: dock to sell cargo, buy goods and upgrade the ship. Prices follow supply and demand, with a floor and a ceiling. An item sold back to the port it was bought from pays a little less than you paid.
- **A living economy**: every 10 seconds of play, ports produce and use goods, NPC traders fly between ports buying low and selling high, and market events (such as a festival) change demand for a while. Some goods, such as medical supplies, go off if kept too long.
- **NPC ships**: traders in your system appear as ships flying their routes, with their names shown.
- **Upgrades**: mining laser, tractor beam, thrusters and cargo hold, each in tiers. Buying a part trades in the old one for a refund.
- **Saving**: the game saves when you dock, undock, buy something and quit, and loads where you left off.

The full design, and the order it's being built in, is in [Docs/DataDesign.md](Docs/DataDesign.md).

## Running it

1. Install **Unity 6000.6.10f1** (Unity 6.6) through Unity Hub.
2. In Unity Hub, choose **Add > Add project from disk** and select this folder.
3. Open `Assets/Scenes/GameScene.unity` and press **Play**.

Controls use the Input System (keyboard or gamepad): move to thrust and turn, one button for the mining laser and one for the tractor beam.

To run the tests, open **Window > General > Test Runner** and run the **Edit Mode** tests.

## How the project is organised

| Folder | What's in it |
|---|---|
| `Assets/Scripts/` | Game code (MonoBehaviours and plain C#). `Editor` folders hold Editor-only tools and tests. |
| `Assets/ScriptableObjects/` | Content types and some older content assets. |
| `Assets/Data/Source/` | Content spreadsheets (CSV): items, ports, upgrades, NPC traders, market events, AI lines... |
| `Assets/Data/Content/` | Content assets generated from those CSVs by **Tools > Content > Import All CSVs**. |
| `Docs/` | The design ([DataDesign.md](Docs/DataDesign.md)) and decision records ([Docs/adr](Docs/adr)). |

Content is edited in the CSVs, not in the generated assets. Every piece of content has a stable id (such as `itm_gold` or `upg_laser_t1`), and saves refer to content only by id.

## Working on it

- [CLAUDE.md](CLAUDE.md) holds the project rules: branches and commits, how content and saves work, and what not to change.
- [GLOSSARY.md](GLOSSARY.md) defines the game's words (Crew, Part, Tier, Condition, Wear...). Use them in code, data and in-game text.
- Objects are connected in the Inspector, never found at runtime by searching the scene. Tests enforce this; see [Docs/adr/0001](Docs/adr/0001-inspector-wiring-no-scene-lookups.md).

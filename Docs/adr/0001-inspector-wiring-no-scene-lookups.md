# Wire objects in the Inspector, never by scene lookup

Game code finds the objects it works with only through Inspector references, or through references its spawner passes in when it creates it. It never uses scene searches (`FindAnyObjectByType`, `FindObjectsByType`, `GameObject.Find`, `FindWithTag`), global `Instance` shortcuts, `GameSession.Current`, `GetComponentInChildren`/`GetComponentInParent` for wiring, or tags matched by text. The game is heading for 1–4 player split-screen, where "the" ship, "the" port and "the" AI no longer exist, so every hidden assumption of one would become a bug that's hard to find. A missing required reference (marked `[Required]`) logs an error naming the field and disables the component instead of guessing. Edit Mode tests enforce the rule: one scans game scripts for banned calls, and one checks GameScene's required fields are filled. A rare exception needs a `// rule-exception: <reason>` comment on that line.

## Considered Options

- **Singletons and scene searches** (the usual Unity pattern, and what the project did before step 8a): quick to write, but each one assumes a single ship, port or AI, and a misnamed tag or missing object fails silently.
- **A shared services object passed to everything**: fewer Inspector fields, but it brings the hidden connections back under another name, so each object gets only the specific references it needs.

## Consequences

- Runtime-spawned objects (asteroids, items, NPC ships) take their references through an `Init(...)` call from their spawner.
- Ship AI lines go through the crew's own ship, so a split-screen view only hears its own ship.
- Editor tools and tests may still search the scene.

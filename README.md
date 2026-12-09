# HEARTLOOM — Code Showcase

Selected source files from **HEARTLOOM — The Fractured Kingdom**, a top-down dark-fantasy action roguelite with a
story campaign that I am building solo in **Unity 2022.3 LTS (URP) with C#**. The full project (about 180 scripts,
31,000 lines) is in a private repository; these files show how I approach gameplay systems, tools and architecture.

**▶ Play the Windows build free on itch.io: [solospecter.itch.io/heartloom](https://solospecter.itch.io/heartloom)**

The files are shown as-is from the project. They reference other game types, so they will not compile on their own.

## The files

| File | What it shows |
|---|---|
| [`Player/SwordCombat.cs`](Player/SwordCombat.cs) | Melee combo system. Each swing runs Windup → Active → Recover; hits are checked only in Active and each enemy is hit at most once per swing. Swings lunge toward the aim and cut enemy projectiles inside the arc. Attack-speed and reach upgrades scale the phases and arc. |
| [`Combat/ClockworkMarshal.cs`](Combat/ClockworkMarshal.cs) | Boss AI with telegraphed attacks: a cannon volley whose aim locks in the last 0.3 s, and rotating blade lanes the player must circle. Phase 2 below 50% HP shortens windups, adds a blade and summons minions. Death handling is idempotent. |
| [`Levels/NavGrid.cs`](Levels/NavGrid.cs) | A walkability grid sampled from the level's real colliders, using the same wall rule as combat, with A* pathfinding so the navigation guide routes around walls. The search core is a pure static function, kept separate from Unity for testing. |
| [`Roguelite/RunPlan.cs`](Roguelite/RunPlan.cs) | Seeded roguelite map as pure data with no Unity objects. Four acts of layered rooms with door choices, rests and bosses. Room types depend only on the seed and act, so a seed always produces the same map. |
| [`Save/SaveService.cs`](Save/SaveService.cs), [`Core/AtomicFile.cs`](Core/AtomicFile.cs) | Versioned, checksummed save slots written atomically, with `.bak` recovery. New games never overwrite an occupied or corrupt slot without confirmation, and saves from a newer game version are refused rather than overwritten. |
| [`Controls/InputService.cs`](Controls/InputService.cs) | One input layer for keyboard and mouse, gamepad and touch. Key rebinding is stored in settings; binding a key that is already in use swaps the two, so no action is left unbound and no key does two things. |
| [`Core/DifficultyDirector.cs`](Core/DifficultyDirector.cs) | Retry difficulty in one place: each death on a level trims non-elite spawns on the next attempt, with a floor. It changes encounter composition, not enemy stats, and the player can switch it in Settings. |
| [`UI/UiKit.cs`](UI/UiKit.cs) | Code-only uGUI builders. The game has no UI prefabs, UXML or USS; screens build their widgets once and toggle visibility, so click handlers are never registered twice. |
| [`tools/build_levels.py`](tools/build_levels.py) | Python level pipeline: the single source of truth for campaign areas. It validates every layout (bounds, nothing inside walls, every entry, exit, NPC and checkpoint reachable at the player's radius, unique lore flags) and then generates the C# level catalog, so the generated file is never edited by hand. |

## About the project

- Four regions, five bosses, side quests, survival trials, a lore archive and three endings
- Roguelite mode with seeded runs, a Workshop for meta-progression, Ascension and Endless
- Keyboard and mouse, gamepad and touch input; Windows first, with Android and iOS builds prepared
- Status: in development (v0.9.0)

---

**Dikshant Bhingardive** · Technical Artist & Pipeline Developer · Pune, India
GitHub: [solospecter-dev](https://github.com/solospecter-dev)

© Dikshant Bhingardive. All rights reserved. This code is published for viewing only and is not licensed for reuse.

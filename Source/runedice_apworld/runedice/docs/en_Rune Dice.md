# Rune Dice

[Rune Dice](https://store.steampowered.com/app/2611530/Rune_Dice/) is a roguelike dice-builder by
Smart Raven Studio (published by KWALEE).
You throw and merge dice on a board, cast runes, collect relics and fight enemies and bosses
across three acts of three locations: **Nearby Forest**, **Desolate Sands** and **Void Circus**.

## Where is the randomizer?

The Archipelago integration for Rune Dice is a **world package** plus a **game-side client**.
The world package (this folder) handles all randomization, item and location logic.
The game client is the MelonLoader mod in `client/RuneDiceAP-Melon` (a BepInEx 6 variant is also
included); see [setup_en.md](setup_en.md) and `client/README.md`.

## What is randomized?

The multiworld replaces the game's meta progression. Instead of unlocking content by playing,
you receive it from other players in your multiworld:

- **Classes** - one class starts unlocked, the other seven are items.
- **Runes** and **Relics** - content that has an in-game unlock (a locker condition in the
  game's meta save).
- **Meta upgrades** - rune slots and shop slots.
- **Game modes** - Boss Rush and Skirmish are items; Classic is always available.
- **Filler** - coin pouches, healing potions, max HP, dice upgrades and reroll tokens.

The game only stores unlocks for content that has a locker config, so the item pool is
limited to that content: 8 classes, 14 runes, 8 meta upgrades, 2 game modes and 39 relics.
Dice and hero skins have no persisted unlock state and are not randomized.

## Checks

- **Acts** - clearing Act 1, 2 and 3 of each location (Act 3 counts as clearing the location).
- **Enemies** - one check for defeating each of the 43 enemies and bosses in the Almanac.
- **Class victories** - winning a run with each class.
- **Mode victories** - winning a Boss Rush and a Skirmish run.
- **Meta milestones** - the 11 progression feats backed by the game's meta save counters
  (enemies defeated, unique bosses, dice merged, gold collected, damage dealt, altar uses,
  runes used, dice upgraded, coins spent, dice combo, highest merged die).

All check categories can be toggled in the YAML. The nine other meta milestones in
`Locations.META_CHECKS` are not persisted by the game and are therefore not generated as
locations; their ids stay reserved so existing ids never shift.

## Goal

By default, clear **Act 3 of Void Circus**. The `goal_location` option can move the goal
to any of the three locations.

## Options

| Option | Default | Description |
| --- | --- | --- |
| `goal_location` | `void_circus` | Location whose Act 3 ends the game. |
| `starting_class` | `rogue` | Class you start with. |
| `relic_pool` | `30` | Number of unlockable relics added to the item pool (0-39). |
| `include_enemy_checks` | `true` | Add a check for each Almanac enemy. |
| `include_meta_checks` | `true` | Add meta milestone checks (the 11 reportable ones). |
| `include_class_wins` | `true` | Add a check for winning with each class. |
| `death_link` | `false` | Enable DeathLink. Losing a run sends a death; receiving one removes your HP during a run. |

## Item and location names

Item and location names are taken from the game's own English localization, so they match what
you see in-game. Where the game uses the same display name for two different objects
(for example two different Life Rune variants), the second one gets an ` II` suffix.

## Known limitations

- The game is closed-source and IL2CPP-compiled; the supported client is the
  MelonLoader mod in `client/RuneDiceAP-Melon` (see `client/README.md`).
- Checks are read from the game's meta save and run results:
  - **locker-backed**: completing Nearby Forest, completing Desolate Sands, defeating
    Arachna Webweaver, defeating Banshee Queen;
  - **counter-backed** (see `CheckData.py`): defeating any of the 43 Almanac enemies, and
    the 11 meta milestones that map to the game's own counters (enemies defeated, unique
    bosses, dice merged, gold collected, damage dealt, altar uses, runes used, dice upgraded,
    coins spent, dice combo, highest merged die);
  - **run-result**: class victories, Boss Rush and Skirmish victories, and act clears
    (clearing Act 3 also reports Acts 1 and 2 of that location).
- Nine additional meta milestones are not stored in the game's meta save, so they are not
  generated as locations. Their ids stay reserved in `Locations.META_CHECKS`.
- Meta milestone thresholds (e.g. "Defeat 100 Enemies") are sensible defaults; the game's
  own values are internal and can be tuned in `Locations.py`.
- Boss/miniboss classification is not exposed by the game data, so enemy checks are
  per named Almanac entry rather than per rank.
- In-game hint/scout display is not part of the client; use the Archipelago tracker or chat.
- Filler effects: Coin Pouch adds coins; Healing Potion heals 25% max HP (min 1); Max HP Up
  adds +5 max/current HP; Dice Upgrade raises one carried die by +1; Reroll Token adds one
  reroll to the next reward, dice/rune picker or shop window. Filler is queued until the
  relevant run/window is active.

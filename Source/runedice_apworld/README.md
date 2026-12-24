# Rune Dice for Archipelago

An [Archipelago](https://archipelago.gg) world for **Rune Dice** (Smart Raven Studio, published by KWALEE),
the roguelike dice-builder. Content names (classes, runes, relics, dice, enemies, locations) were
extracted from the shipped game's own localization data, so everything matches what you see in-game.

## Layout

```
runedice_apworld/
├── runedice/                 # the APWorld itself
│   ├── __init__.py           # World definition
│   ├── Items.py              # items + ids
│   ├── Locations.py          # locations + ids
│   ├── Options.py            # YAML options
│   ├── Rules.py              # access rules
│   ├── Content.py            # game content tables (generated)
│   ├── LockerMap.py          # runtime locker configs, id -> name (generated)
│   ├── Matching.py           # item/location -> locker id mapping
│   ├── archipelago.json
│   ├── docs/                 # game info + setup guide
│   └── test/                 # world tests for the Archipelago test suite
├── client/                   # game-side client mod (C#, MelonLoader + BepInEx variants)
├── runedice.apworld          # packaged world, ready to install
└── tools/
    ├── extract_game_data.py  # regenerates Content.py from the game install
    ├── gen_locker_map.py     # regenerates LockerMap.py from a locker config dump
    └── package_apworld.py    # builds runedice.apworld
```

## Installing

Package the world as an `.apworld` and drop it into your Archipelago `custom_worlds`
folder (a prebuilt `runedice.apworld` is included):

```powershell
python tools/package_apworld.py
```

Or just copy the `runedice` folder into `Archipelago/worlds/` for a source install.
See `runedice/docs/setup_en.md` for the full setup guide.

## How it works

- The multiworld replaces the game's meta progression: classes, runes, relics,
  meta upgrades and game modes are items.
- Rune Dice stores unlocks as a set of locker ids in its meta save (`LockersMetaStorage`),
  so only content that has a locker config can be granted. The world's item pool is drawn
  from those; the client receives the exact locker ids per item in its slot data
  (`item_lockers`) and the ids per check in `location_lockers`.
- Checks are act clears (3 locations x 3 acts), Almanac enemy defeats (43),
  class victories (8), mode victories (2) and the 11 meta milestones backed by the
  game's save counters.
- Goal: clear Act 3 of the goal location (Void Circus by default).
- Options let you move the goal, choose the starting class, size the relic pool, toggle
  check categories and enable DeathLink. See `runedice/docs/en_Rune Dice.md`.
- The client is built for MelonLoader 0.7.x (BepInEx 6 variant also included); build it
  with `dotnet build -c Release` and copy `RuneDiceAP.Melon.dll` into `Mods/`.

## Testing

The world is developed against Archipelago 0.6.9. With the world in `worlds/runedice`:

```powershell
$env:AP_TEST_WORLDS = "runedice"
python -m pytest test/general -q
python -m pytest worlds/runedice/test/__init__.py -q
```

## Regenerating content data

```powershell
pip install UnityPy
python tools/extract_game_data.py "C:\path\to\Rune Dice" --out runedice/Content.py
```

## Status and limitations

- The world package is complete and passes the Archipelago general test suite and the
  Archipelago fuzzer (random option combinations).
- The MelonLoader client connects to an Archipelago server (and automatically reconnects
  with backoff), grants items by unlocking the mapped locker ids in the game's meta save,
  applies all filler items, supports DeathLink, and reports checks from the save's
  lockers/counters and from run results (class victories, mode victories and act clears).
  Received items are shown in an in-game notification overlay and logged (see
  `client/README.md`).
- In-game connection menu: the game's main menu gets a native **Archipelago** button that
  opens a window styled with the game's own frame/buttons/font (F8 toggles it, Esc closes).
  It configures the server address, port, slot name and password and connects, disconnects
  or saves without editing config files.
- Rune Dice only persists unlock state for locker-backed content: 8 classes, 14 runes,
  8 meta upgrades, 2 game modes and 39 relics. Dice, hero skins and the remaining
  relics/runes have no in-game unlock and are therefore not in the item pool.
- Nine meta milestones are not stored by the game and are not generated as locations; their
  location ids remain reserved in `Locations.META_CHECKS`. In-game hint/scout display is not
  part of the client (use the Archipelago tracker or chat).
- Requires Python 3.12.10+ (or 3.13) to run Archipelago 0.6.9.

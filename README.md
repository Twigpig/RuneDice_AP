# Rune Dice Archipelago Mod - Installation Package

Everything needed to install and use the Rune Dice Archipelago client and world.

## Requirements

- **Rune Dice** (Tested on: Steam/Windows x64 build v1.4.1)
- **MelonLoader 0.7.x (IL2CPP)** installed into the Rune Dice folder
- **Archipelago 0.6.x** (built/tested against 0.6.9)
- Optional: **.NET SDK 6 or newer** only if you want to rebuild the client from `Source/`

## Package contents

```
RuneDiceAP_Distribution/
├── README_INSTALL.md
├── SHA256SUMS.txt
├── Game/
│   ├── Mods/
│   │   └── RuneDiceAP.Melon.dll
│   └── UserLibs/
│       └── Archipelago.MultiClient.Net.dll
├── Archipelago/
│   ├── custom_worlds/
│   │   └── runedice.apworld
│   └── Players/
│       └── runedice.yaml          # ready-to-edit player configuration template
└── Source/
    └── runedice_apworld/          # world + client source, tools, tests and docs
```

## Installation

### 1. Install MelonLoader into Rune Dice

1. Install MelonLoader 0.7.x (IL2CPP) into the folder containing `Rune Dice.exe`.
2. Launch Rune Dice once and close it. MelonLoader creates its `MelonLoader/Il2CppAssemblies/` files and `UserData/`.

### 2. Copy the client DLLs

From this package:

| Copy this file | To this folder in your Rune Dice install |
| --- | --- |
| `Game/Mods/RuneDiceAP.Melon.dll` | `<Rune Dice>\Mods\` |
| `Game/UserLibs/Archipelago.MultiClient.Net.dll` | `<Rune Dice>\UserLibs\` |

Create the `Mods` or `UserLibs` folders if they do not exist yet.

### 3. Install the Archipelago world

Copy:

```
Archipelago/custom_worlds/runedice.apworld
```

to one of these locations:

- `<Archipelago>\custom_worlds\` (recommended; used by the Archipelago launcher)
- or `lib/worlds/` next to the Archipelago executables
- or, for a source install, extract the `runedice` folder into `<Archipelago>\worlds\`

### 4. Start and connect

1. Launch Rune Dice with MelonLoader installed.
2. On the main menu, press the new **Archipelago** button (it appears between **Almanac** and **Exit**).
   - You can also press **F8** to open the same window.
3. Enter:
   - **Server**: Archipelago server address (default `archipelago.gg`)
   - **Port**: server port (default `38281`)
   - **Slot Name**: your slot name in the multiworld
   - **Password**: server password, if the room has one
4. Click **Connect** (or press **Enter** while editing a field).

The window shows the live connection status. Successful settings are saved to:

```
<Rune Dice>\UserData\MelonPreferences.cfg
```

under the `[RuneDiceAP]` section, so they are reused on the next launch.

## Using the connection window

- **Click a field** to focus it, or press **Tab** to move to the next field.
- **Enter** connects using the current values.
- **Connect** saves the values, disconnects any old session and connects to the entered server/slot.
- **Disconnect** stops the current connection and disables automatic reconnecting until you press **Connect** again.
- **Save** writes the values to the config file without changing the current connection.
- **Close** hides the window; **F8** toggles it and **Esc** closes it.

The client also:
- automatically retries/reconnects if the server is unavailable or disconnects
- adds **Archipelago** items by unlocking the mapped game content
- applies filler items (coins, healing, max HP, dice upgrade, reroll token)
- reports locker, Almanac, meta-counter and run-result checks as you play
- supports the world's optional `death_link` YAML option

## Player YAML

A ready-to-edit player file is included at:

```
Archipelago/Players/runedice.yaml
```

Copy it into your Archipelago `Players/` folder, change `name: Player1` to your slot name, and adjust any options:

```yaml
name: Player1
game: Rune Dice

Rune Dice:
  goal_location: void_circus
  starting_class: rogue
  relic_pool: 30
  include_enemy_checks: true
  include_meta_checks: true
  include_class_wins: true
  death_link: false
```

Option values:

- `goal_location`: `nearby_forest`, `desolate_sands`, `void_circus`
- `starting_class`: `archer`, `bard`, `druid`, `mage`, `necromancer`, `paladin`, `rogue`, `warrior`
- `relic_pool`: `0` to `39`
- `include_enemy_checks`, `include_meta_checks`, `include_class_wins`, `death_link`: `true` or `false`

Then generate/host the game with the Archipelago launcher or `Generate.py`.

## Troubleshooting

- **No Archipelago button / mod not loaded**: make sure MelonLoader is installed and `RuneDiceAP.Melon.dll` is directly in `Mods/`. Check the MelonLoader console and `MelonLoader/Logs/` for `[RuneDiceAP]` lines.
- **Connection fails**: press **F8** / **Archipelago** and verify server, port, slot name and password. Also check `UserData/MelonPreferences.cfg` under `[RuneDiceAP]`.
- **Item/location issues**: make sure `runedice.apworld` is in Archipelago's `custom_worlds/` (or `worlds/` for a source install) and that the seed was generated with the Rune Dice world.
- **Game update broke the mod**: the game is IL2CPP; rebuild from `Source/` after MelonLoader regenerates its `Il2CppAssemblies`.

## Rebuilding from source (optional)

The complete source is in `Source/runedice_apworld/`.

MelonLoader client:

```powershell
cd Source\runedice_apworld\client\RuneDiceAP-Melon
dotnet build -c Release -p:GameDir="C:\path\to\Rune Dice"
```

Copy the resulting `bin\Release\net6.0\RuneDiceAP.Melon.dll` into `<Rune Dice>\Mods\`.

Compile checks without the game installed:

```powershell
cd Source\runedice_apworld\client\CompileCheck
dotnet build

cd ..\CompileCheck-Melon
dotnet build
```

World tests (with the world in Archipelago `worlds/runedice`):

```powershell
$env:AP_TEST_WORLDS = "runedice"
python -m pytest worlds/runedice/test/__init__.py -q
python -m pytest test/general -q
```

A BepInEx 6 variant of the client is also included in the source under `client/RuneDiceAP/`; it uses the F8 IMGUI connection menu fallback, while the MelonLoader variant is the primary tested client with the native main-menu integration.

## Checksums

See `SHA256SUMS.txt` for SHA-256 checksums of the packaged files.

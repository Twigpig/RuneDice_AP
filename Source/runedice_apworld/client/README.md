# Rune Dice Archipelago Client

Game-side clients that connect Rune Dice to an Archipelago server. Two loader variants
share the Archipelago logic and the game hooks:

| Folder | Loader | Entry point |
| --- | --- | --- |
| `RuneDiceAP/` | BepInEx 6 (IL2CPP) | `Plugin.cs` (`BasePlugin`) |
| `RuneDiceAP-Melon/` | MelonLoader 0.7.x (IL2CPP) | `Mod.cs` (`MelonMod`) |

The MelonLoader variant is the primary one (the game installation in this repo uses
MelonLoader 0.7.5 and it is the variant exercised in-game). Both variants use the same
`GameHooks.cs` (`RuneDiceGameHooks`) against the game's real `Il2CppRogue2048` interop
assemblies. The native main-menu **Archipelago** button and styled window are implemented
in the MelonLoader variant; the BepInEx variant uses the shared `ConnectionMenu` through
the **F8** IMGUI fallback.

## Features

- **Connection** - connects with `Archipelago.MultiClient.Net` (`ItemsHandlingFlags.AllItems`),
  applies slot data on the game's main thread, and automatically reconnects with a 5 s to
  60 s backoff if the server is unreachable or the connection drops.
- **Item delivery** - every item is granted by adding the exact locker ids from the slot
  data (`item_lockers`) to `MetaGameStorage.Lockers` and saving through `SaveStorage`.
  The client waits until the game has loaded its meta save before modifying it, so an item
  received at startup can never overwrite the save before it is loaded.
- **Reconnect replay** - the Archipelago server replays its item list on every reconnect.
  `ItemLedger` remembers the applied item sequence and skips already-granted items, while
  still delivering genuinely new items (including when the server was restarted from an
  older state).
- **Filler** - filler items are queued until a run is active. Coin pouches add coins via
  `WalletStorage.Add`, Healing Potion heals 25% of max HP (minimum 1) through `Health`,
  Max HP Up adds +5 max HP and heals 5, and Dice Upgrade removes one carried die and adds
  it back at +1 value (up to value 10) through `DiceStorage`. Reroll Token stays queued
  until a reward screen, dice/rune picker or shop is open, then adds one reroll (or
  refreshes the shop for free).
- **Checks** - completed checks are read from the game and sent to the server:
  - locker-backed checks (mapped from the meta save's locker ids),
  - Almanac enemy defeats and the 11 reportable meta counter milestones (see
    `runedice/CheckData.py`),
  - run results from `RunStatisticsTracker.Stop` (plus an `IsVictory` polling fallback):
    class victories, Boss Rush / Skirmish victories, and act clears (clearing Act 3 also
    reports Acts 1 and 2 of that location).
- **DeathLink** - enabled with the world's `death_link` option. Losing a run sends a
  DeathLink; receiving one removes the player's remaining HP during an active run.
- **In-game connection menu** - an **Archipelago** button is added to the game's own main
  menu (a cloned native `MenuButton`, so it uses the same sprite, font, hover animation and
  navigation as New Game/Settings/etc.). It opens a native-styled window built from the
  game's Settings background/title and the same button/font assets; **F8** toggles the
  window and **Esc** closes it. Edit the server address, port, slot name and password and
  press **Connect**; **Disconnect** stops automatic reconnects, **Save** writes the values
  without changing the current session and **Close** hides the window. Click a field to
  focus it, **Tab** moves to the next field and **Enter** connects. Settings are persisted
  to the loader's config file. If the native UI cannot be created, the mod falls back to
  an IMGUI overlay with the same fields and buttons.
- **Notifications** - received items and check messages are written to the log and shown
  as a small IMGUI overlay in the top-left corner for 8 seconds (at most 8 messages at once).

## Layout

| File | Purpose |
| --- | --- |
| `RuneDiceAP/Plugin.cs` | BepInEx entry point, config file, Unity behaviour that pumps the client. |
| `RuneDiceAP-Melon/Mod.cs` | MelonLoader entry point, preferences, reconnect loop, notification overlay. |
| `RuneDiceAP-Melon/GameHooks.cs` | Real game hooks: meta unlocks, filler, check polling, victory mapping. |
| `RuneDiceAP-Melon/NullablePolyfill.cs` | Compiler attributes missing from Il2Cppmscorlib. |
| `RuneDiceAP/ApClient.cs` | Archipelago session: connect/reconnect, item ledger, check sending. |
| `RuneDiceAP/ConnectionMenu.cs` | Shared connection menu state, validation, keyboard handling and IMGUI fallback. |
| `RuneDiceAP/GameInterface.cs` | Item category mapping, slot data parsing, `IGameHooks` game hook interface. |
| `RuneDiceAP-Melon/MainMenuIntegration.cs` | Adds the native Archipelago button to the game's main menu. |
| `RuneDiceAP-Melon/NativeConnectionPanel.cs` | Native-styled connection window cloned from the game's own UI templates. |

## Building

### MelonLoader variant (`RuneDiceAP-Melon/`)

1. Install [MelonLoader 0.7.x](https://melonloader.co) (IL2CPP) into the Rune Dice folder and
   launch the game once so it generates `MelonLoader/Il2CppAssemblies/Assembly-CSharp.dll`.
2. Build:
   ```
   cd RuneDiceAP-Melon
   dotnet build -c Release -p:GameDir="C:\path\to\Rune Dice"
   ```
   (`GameDir` defaults to the game folder next to this repository.)
3. Copy `bin/Release/net6.0/RuneDiceAP.Melon.dll` to `Rune Dice/Mods/`.
4. Dependencies (`Archipelago.MultiClient.Net.dll`, `Newtonsoft.Json.dll`) are already in the
   game's `UserLibs/`; copy the build output's DLLs there if they are missing.

### BepInEx 6 variant (`RuneDiceAP/`)

1. Install [BepInEx 6 (IL2CPP, x64)](https://builds.bepinex.dev/projects/bepinex_be) into the
   Rune Dice folder and launch the game once so BepInEx generates
   `BepInEx/interop/Assembly-CSharp.dll` and friends.
2. Build:
   ```
   cd RuneDiceAP
   dotnet build -c Release -p:GameDir="C:\path\to\Rune Dice"
   ```
3. Copy `bin/Release/netstandard2.1/RuneDiceAP.dll` to `Rune Dice/BepInEx/plugins/`.

## Compile check without the game

`CompileCheck/` (BepInEx) and `CompileCheck-Melon/` (MelonLoader) build the client
sources against the real `Archipelago.MultiClient.Net` NuGet package with stubbed
loader/Unity/game types, so changes can be verified without owning the generated interop
assemblies:

```
cd CompileCheck-Melon
dotnet build
```

## Configuration

The simplest way to configure and connect is the in-game **Archipelago** entry in the main
menu (or press **F8**). It edits the same entries listed below (Server, Port, Slot Name,
Password), updates the connection immediately when **Connect** is pressed, and saves the
values to disk. The config files can still be edited manually as well.

### MelonLoader

Preferences are stored in `UserData/MelonPreferences.cfg` under `[RuneDiceAP]`:

```toml
[RuneDiceAP]
Server = "archipelago.gg"
Port = 38281
SlotName = "Player1"
Password = ""
```

### BepInEx

On first launch the plugin writes `BepInEx/config/com.runedice.ap.cfg`:

```ini
[Connection]
Server = archipelago.gg
Port = 38281
SlotName = Player1
Password =
```

## Known limitations

- Rune Dice only persists unlock state for locker-backed content. The world's item pool is
  restricted to that content, so every pooled item is grantable.
- Nine meta milestones cannot be read from the game's meta save, so the world does not
  generate them as locations; their ids stay reserved. The world documents which categories
  are counter-backed in `runedice/CheckData.py`.
- In-game hint/scout display is not part of this client; use the Archipelago tracker or
  chat.
- Reroll Token has no effect until a reward screen, picker or shop window is open; the mod
  keeps the token queued until one is available.

# Rune Dice Setup Guide

## Required Software

- [Archipelago](https://github.com/ArchipelagoMW/Archipelago/releases) 0.6.9 or newer
- A legally owned copy of Rune Dice (Steam)
- [MelonLoader](https://melonloader.co) 0.7.x (IL2CPP) for the game-side client
- The Rune Dice Archipelago client mod (`client/RuneDiceAP-Melon` in this world package)
- [.NET SDK](https://dotnet.microsoft.com/download) to build the client mod (6 or newer)

## Optional Software

- [Hubcap](https://github.com/ArchipelagoMW/hubcap) or another Archipelago launcher for a nicer UI

## Installing the World Package

1. Download or build `runedice.apworld`.
2. Place `runedice.apworld` into the `custom_worlds` folder of your Archipelago install.
   - Source install: `worlds/` in your Archipelago directory.
   - Packaged install: `lib/worlds/` next to the Archipelago executables.
3. Start the Archipelago launcher. "Rune Dice" should appear in the game list.

To build the `.apworld` yourself from this folder:

```
python tools/package_apworld.py
```

or use the "Build APWorlds" component of the Archipelago launcher.

## Installing the Game Client

1. Install MelonLoader (IL2CPP build) into the Rune Dice folder
   (the folder containing `Rune Dice.exe`) and launch the game once so MelonLoader generates
   `MelonLoader/Il2CppAssemblies/`.
2. Build the client mod:
   ```
   cd client/RuneDiceAP-Melon
   dotnet build -c Release -p:GameDir="C:\path\to\Rune Dice"
   ```
3. Copy `bin/Release/net6.0/RuneDiceAP.Melon.dll` into `Rune Dice/Mods/`.
4. Start the game once. Open the **Archipelago** entry in the main menu (or press **F8**)
   to open the native-styled connection window and enter your Archipelago server address,
   port, slot name and password, then press **Connect**. The same values are stored in
   `UserData/MelonPreferences.cfg` under `[RuneDiceAP]` and can also be edited there manually.
   (The BepInEx variant opens the shared IMGUI menu with **F8**.)

> **Status:** the client connects to the server (with automatic reconnect and DeathLink
> support), waits for the game to load its meta save, grants items by unlocking the mapped
> locker ids, applies filler, shows received items in an in-game overlay, and reports checks
> from the meta save and from run results (see `client/README.md`).

## Generating a Game

1. Create a YAML file for your slot:
   ```
   python Archipelago/GenerateTemplate.py "Rune Dice"
   ```
   or copy the template from `Players/Templates/Rune Dice.yaml`.
2. Edit the YAML (player name, options).
3. Put the YAML into `Players/` and generate:
   ```
   python Generate.py
   ```
4. Host the generated zip on your server, or use the Archipelago launcher's "Host" component.

## Joining a MultiWorld Game

1. Start Rune Dice with the client mod installed.
2. Start your Archipelago server.
3. Launch the game. Use the **Archipelago** entry in the main menu (or press **F8**) to
   open the connection window, check the server address, port, slot name and password and
   press **Connect** (the client also auto-connects on startup using the saved settings in
   `UserData/MelonPreferences.cfg`, or `BepInEx/config/com.runedice.ap.cfg` for the BepInEx
   variant).
4. Unlocks arrive as you receive items, and checks are sent as you complete them in-game.
   If the server is unavailable, the client retries automatically every 5-60 seconds.

## Troubleshooting

- **"Rune Dice" is missing from the game list** - the `.apworld` is not in the right folder.
- **The client cannot connect** - open the Archipelago menu in the main menu (or press F8)
  and check the server address (default `archipelago.gg:38281`), port, slot name and
  password, or edit `UserData/MelonPreferences.cfg` under `[RuneDiceAP]`.
- **Items do not unlock anything** - make sure the game has finished loading the meta save
  (the client waits for it before modifying the save) and check the MelonLoader log for
  `[RuneDiceAP]` lines.

## Known Limitations

- The game is IL2CPP; MelonLoader's generated interop assemblies change with every game
  update, so the client may need to be recompiled after a Rune Dice patch.
- Nine meta milestones are not persisted by the game and are therefore not generated as
  locations; see `client/README.md` and `runedice/CheckData.py`.
- In-game hint/scout display is not part of the client; use the Archipelago tracker or chat.

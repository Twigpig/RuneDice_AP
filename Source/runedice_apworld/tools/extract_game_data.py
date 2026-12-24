"""Regenerate Content.py from a Rune Dice installation.

The game is an IL2CPP Unity build. Its content names live in Unity Localization
string tables inside Addressables bundles. This tool reads those tables directly
from the serialized bytes (no typetree needed) and joins the English values with
the shared key tables.

Usage:
    python tools/extract_game_data.py "C:/path/to/Rune Dice" [--out runedice/Content.py]

Requires: pip install UnityPy
"""

import argparse
import collections
import json
import os
import struct


def read_str(raw: bytes, i: int):
    """Read a Unity serialized string (int32 length + UTF-8 bytes, 4-byte aligned)."""
    if i + 4 > len(raw):
        return None, i
    length = struct.unpack_from("<I", raw, i)[0]
    if length > len(raw) - i - 4:
        return None, i
    try:
        value = raw[i + 4:i + 4 + length].decode("utf-8")
    except UnicodeDecodeError:
        return None, i
    i += 4 + length
    i = (i + 3) & ~3
    return value, i


def object_name(raw: bytes):
    # MonoBehaviour header: PPtr (12) + enabled (4) + script PPtr (12), then m_Name.
    name, _ = read_str(raw, 28)
    return name


def id_string_pairs(raw: bytes):
    """Scan an asset for (int64 id, string) pairs."""
    pairs = []
    i = 0
    while i < len(raw) - 12:
        value, end = read_str(raw, i + 8)
        if value is not None and end > i + 8:
            ident = struct.unpack_from("<q", raw, i)[0]
            if ident != 0:
                pairs.append((ident, value))
                i = end
                continue
        i += 1
    return pairs


def load_bundle(path: str):
    import UnityPy

    env = UnityPy.load(path)
    for obj in env.objects:
        if obj.type.name == "MonoBehaviour":
            yield obj.get_raw_data()


def collect_shared_keys(data_dir: str) -> dict[str, dict[int, str]]:
    path = os.path.join(data_dir, "StreamingAssets", "aa", "StandaloneWindows64",
                        "localization-assets-shared_assets_all.bundle")
    tables = {}
    for raw in load_bundle(path):
        name = object_name(raw)
        if name and name.endswith("Shared Data"):
            table = {}
            for ident, value in id_string_pairs(raw):
                table.setdefault(ident, value)
            tables[name] = table
    return tables


def collect_english_values(data_dir: str) -> dict[int, str]:
    path = os.path.join(data_dir, "StreamingAssets", "aa", "StandaloneWindows64",
                        "localization-string-tables-english(en)_assets_all.bundle")
    values = {}
    for raw in load_bundle(path):
        name = object_name(raw)
        if not name or not name.endswith("_en"):
            continue
        for ident, value in id_string_pairs(raw):
            values.setdefault(ident, value)
    return values


def values_with_keys(localization: dict[str, str], prefix: str, suffix: str = ""):
    result = {}
    for key, value in localization.items():
        if key.startswith(prefix) and (not suffix or key.endswith(suffix)):
            inner = key[len(prefix):len(key) - len(suffix)] if suffix else key[len(prefix):]
            result[inner] = value
    return result


def dedupe_pairs(mapping: dict[str, str]) -> dict[str, str]:
    """display name -> game key, disambiguating duplicate display names."""
    seen = collections.Counter()
    result = {}
    for key, value in sorted(mapping.items(), key=lambda kv: (kv[1], kv[0])):
        seen[value] += 1
        name = value if seen[value] == 1 else f"{value} II" if seen[value] == 2 else f"{value} {seen[value]}"
        result[name] = key
    return result


def emit(variable: str, mapping: dict[str, str], comment: str) -> str:
    lines = [f"# {comment}", f"{variable} = {{"]
    lines += [f"    {json.dumps(name)}: {json.dumps(key)}," for name, key in mapping.items()]
    lines.append("}")
    return "\n".join(lines)


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("game_dir", help="Rune Dice installation folder")
    parser.add_argument("--out", default="runedice/Content.py")
    args = parser.parse_args()

    data_dir = os.path.join(args.game_dir, "Rune Dice_Data")
    if not os.path.isdir(data_dir):
        raise SystemExit(f"Could not find 'Rune Dice_Data' in {args.game_dir}")

    shared = collect_shared_keys(data_dir)
    values = collect_english_values(data_dir)

    localization = {}
    for table_name, keys in shared.items():
        category = table_name.replace(" Shared Data", "")
        for ident, key in keys.items():
            if ident in values:
                localization[key] = values[ident]

    # Recover entries whose value join failed, using the key itself.
    for table_name, keys in shared.items():
        for key in keys.values():
            localization.setdefault(key, key.rsplit(":", 1)[-1])

    classes = values_with_keys(localization, "Heroes:Class:")
    # The default class (Rogue) is not listed in the Heroes shared table; recover it from its unlock key.
    for key, value in localization.items():
        if key.startswith("Meta:Unlock:Class") and key.endswith("Name") and value.endswith(" Class"):
            classes.setdefault(value[:-len(" Class")], value[:-len(" Class")])
    classes = {name: f"Heroes:Class:{inner}" for name, inner in classes.items()}
    heroes = {name: f"Heroes:Name:{inner}" for name, inner in
              dedupe_pairs(values_with_keys(localization, "Heroes:Name:")).items()}
    runes = {name: f"Rune:{inner}" for name, inner in
             dedupe_pairs(values_with_keys(localization, "Rune:", ":Name")).items()}
    runes.setdefault("Double Shuffle Rune", "Rune:2Shuffle")  # reuses the Shuffle Rune display name in game
    relics = {}
    for key, value in localization.items():
        if key.startswith("Relic:") and key.endswith(":Name"):
            parts = key.split(":")
            relics[f"{parts[1]}/{parts[2]}"] = value
    relics = {name: f"Relic:{inner.replace('/', ':')}" for name, inner in dedupe_pairs(relics).items()}
    dice = {name: f"Dice:{inner}" for name, inner in
            dedupe_pairs(values_with_keys(localization, "Dice:", ":Name")).items()}
    enemies = {name: f"Almanac:EnemyName:{inner}" for name, inner in
               dedupe_pairs(values_with_keys(localization, "Almanac:EnemyName:")).items()}
    locations = values_with_keys(localization, "LocationSelection:Location", ":Name")

    header = '''"""
Rune Dice content tables (display name -> internal game key).

Extracted from the shipped game's Unity Localization tables
(localization-string-tables-english(en) and localization-assets-shared bundles).
Internal keys are the keys used by the game's own localization database; they are
the most stable identifiers available for the content and are what the
game-side client matches against.

This file is generated by tools/extract_game_data.py - do not edit by hand.
"""

'''
    parts = [
        header,
        emit("CLASSES", {k: f"Heroes:Class:{k}" for k in classes}, "Playable hero classes"),
        emit("HEROES", heroes, "Hero skins (one or more per class)"),
        emit("RUNES", runes, "Consumable runes"),
        emit("RELICS", relics, "Relics (key format: Class/RelicName)"),
        emit("DICE", dice, "Dice"),
        emit("ENEMIES", enemies, "Enemies and bosses from the Almanac"),
        emit("LOCATIONS", {v: f"LocationSelection:Location{k}" for k, v in locations.items()}, "Run locations"),
        "ACT_COUNT = 3\n",
    ]

    os.makedirs(os.path.dirname(os.path.abspath(args.out)), exist_ok=True)
    with open(args.out, "w", encoding="utf-8") as f:
        f.write("\n\n".join(parts))
    print(f"Wrote {args.out}: "
          f"{len(classes)} classes, {len(heroes)} heroes, {len(runes)} runes, {len(relics)} relics, "
          f"{len(dice)} dice, {len(enemies)} enemies, {len(locations)} locations")


if __name__ == "__main__":
    main()

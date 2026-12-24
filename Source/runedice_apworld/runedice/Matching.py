"""Maps Rune Dice items and locations to locker ids (GUIDs) from the game's meta save.

Only the locker configs the game actually loads at runtime (see LockerMap.py) are used.
The game has no other persisted unlock state, so an item without a locker cannot be
granted by the client and must not be put into the item pool.
"""

from .Items import ItemCategory, item_table
from .LockerMap import LOCKERS


def normalize(value: str) -> str:
    return "".join(c for c in value.lower() if c.isalnum())


_PREFIXES = ("GAME - ", "New Mode - ", "New Location - ", "Relic New - ", "Relic - ",
              "Rune - ", "Class ", "Locker - ")


def content_name(locker_name: str) -> str:
    """Strips the game's category prefixes and condition suffixes from a locker config name."""
    result = locker_name.strip()
    changed = True
    while changed:
        changed = False
        if result.startswith("Locker - "):
            result = result[len("Locker - "):]
            changed = True
            continue
        dash = result.find(" - ")
        if dash > 0 and (result[:dash].endswith("_STEAM") or result[:dash].startswith("ACH_")):
            result = result[dash + 3:]
            changed = True
            continue
        for prefix in _PREFIXES:
            if result.startswith(prefix):
                result = result[len(prefix):]
                changed = True
                break
    for marker in (" - Locker", " - Locked"):
        index = result.find(marker)
        if index >= 0:
            result = result[:index]
    return result.strip().rstrip(".")


# Locker id -> normalized content name, e.g.
# "GAME - Relic New - Chain Detonator - Locker - Play Bomb Die 50 times" -> "chaindetonator".
CONTENT_NORM = {guid: normalize(content_name(name)) for guid, name in LOCKERS.items()}


def _lockers_by_content(wanted: str) -> list[str]:
    return sorted(guid for guid, content in CONTENT_NORM.items() if content == wanted)


# The game only stores unlocks as locker ids. Most item names match the locker config name
# directly; the meta upgrades are unlocked by the "Slot 3" / "Slot 4" locker entries.
UPGRADE_LOCKERS = {
    "Rune Slot": ("Rune Slot 3",),
    "Rune Slot II": ("Rune Slot 4",),
    "Shop Dice Slot": ("Shop Dice Slot 3",),
    "Shop Dice Slot II": ("Shop Dice Slot 4",),
    "Shop Relic Slot": ("Shop Relic Slot 3",),
    "Shop Relic Slot II": ("Shop Relic Slot 4",),
    "Shop Rune Slot": ("Shop Rune Slot 3",),
    "Shop Rune Slot II": ("Shop Rune Slot 4",),
}

# Locations whose locker content name differs from the location name. Note that the mode
# lockers ("Boss Rush Mode", "Skirmish Mode") unlock the mode (they are the mode items), they
# do not mean the mode was won, so the mode victory locations are not mapped to them.
LOCATION_ALIASES = {
    "Nearby Forest: Act 3": "Complete Nearby Forest Location",
    "Desolate Sands: Act 3": "Complete Desolate Sands Location",
    "Void Circus: Act 3": "Complete Void Circus Location",
}


def _lockers_for_item(item: str, category: ItemCategory) -> list[str]:
    if category == ItemCategory.class_:
        # A class owns every preset locker named after it: "Archer 1", "Archer 2", ...
        # (the leftover "GAME - Relic - <Class> - Locker - Dice Used" entries are not presets).
        base = normalize(item.removesuffix(" Class"))
        return sorted(guid for guid, name in LOCKERS.items()
                      if "Relic - " not in name
                      and (CONTENT_NORM[guid] == base or
                           (CONTENT_NORM[guid].startswith(base) and CONTENT_NORM[guid][len(base):].isdigit())))
    if category == ItemCategory.rune:
        # Locker configs call a rune "Bomb" while the item is "Bomb Rune".
        return _lockers_by_content(normalize(item.removesuffix(" Rune")))
    if category == ItemCategory.upgrade:
        return sorted(guid for name in UPGRADE_LOCKERS.get(item, ())
                      for guid in _lockers_by_content(normalize(name)))
    if category in (ItemCategory.dice, ItemCategory.hero, ItemCategory.filler):
        # The game has no locker (no persisted unlock) for dice, hero skins or filler.
        return []
    return _lockers_by_content(normalize(item))


def item_lockers() -> dict[str, list[str]]:
    """Item name -> locker ids that unlock it. Items missing here cannot be granted."""
    result = {}
    for item, data in item_table.items():
        guids = _lockers_for_item(item, data.category)
        if guids:
            result[item] = guids
    return result


def location_lockers(location_names: list[str]) -> dict[str, list[str]]:
    """Location name -> locker ids whose unlock completes it (only what the save can tell)."""
    result = {}
    for location in location_names:
        guids = _lockers_by_content(normalize(LOCATION_ALIASES.get(location, location)))
        if guids:
            result[location] = guids
    return result

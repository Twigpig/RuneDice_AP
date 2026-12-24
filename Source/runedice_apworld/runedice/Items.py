"""Item definitions for the Rune Dice Archipelago world."""

from enum import IntEnum
from typing import NamedTuple

from BaseClasses import Item, ItemClassification

from .Content import CLASSES, DICE, HEROES, RELICS, RUNES


class ItemCategory(IntEnum):
    """Broad category of an item, used by the game client to decide what to unlock."""

    class_ = 0
    rune = 1
    relic = 2
    dice = 3
    hero = 4
    upgrade = 5
    mode = 6
    filler = 7


class RuneDiceItemData(NamedTuple):
    code: int
    classification: ItemClassification
    category: ItemCategory
    game_key: str
    """The game's localization key for this content, used by the game client to match the item."""


class RuneDiceItem(Item):
    game = "Rune Dice"


# A block of ids reserved for this world. Item ids are assigned in a fixed order, so
# existing ids must never be reordered or removed, only appended to.
ITEM_BASE = 762_345_000

_UPGRADES = (
    ("Rune Slot", "RuneSlot", 3),
    ("Shop Dice Slot", "ShopDiceSlot", 2),
    ("Shop Relic Slot", "ShopRelicSlot", 2),
    ("Shop Rune Slot", "ShopRuneSlot", 2),
    ("New Board", "NewBoard", 1),
)
MODES = ("Boss Rush Mode", "Skirmish Mode")
FILLER = (
    "Coin Pouch (25)",
    "Coin Pouch (50)",
    "Coin Pouch (100)",
    "Healing Potion",
    "Max HP Up",
    "Dice Upgrade",
    "Reroll Token",
)
FILLER_WEIGHTS = {
    "Coin Pouch (25)": 30,
    "Coin Pouch (50)": 20,
    "Coin Pouch (100)": 10,
    "Healing Potion": 15,
    "Max HP Up": 10,
    "Dice Upgrade": 10,
    "Reroll Token": 5,
}
_ROMAN = ("", " II", " III", " IV", " V", " VI")


def _build_item_table() -> dict[str, RuneDiceItemData]:
    table: dict[str, RuneDiceItemData] = {}
    next_code = [ITEM_BASE]

    def add(name: str, classification: ItemClassification, category: ItemCategory, game_key: str) -> None:
        table[name] = RuneDiceItemData(next_code[0], classification, category, game_key)
        next_code[0] += 1

    # Classes: the hero archetypes a run can be started with.
    for class_name in sorted(CLASSES):
        add(f"{class_name} Class", ItemClassification.progression, ItemCategory.class_, CLASSES[class_name])

    # Consumable runes: useful one-shot abilities carried into battle.
    for rune_name in sorted(RUNES):
        add(rune_name, ItemClassification.useful, ItemCategory.rune, RUNES[rune_name])

    # Game modes beyond the always-available Classic mode.
    for mode_name in MODES:
        add(mode_name, ItemClassification.progression, ItemCategory.mode, f"Mode:{mode_name.split(' ')[0]}")

    # Permanent meta upgrades.
    for upgrade_name, upgrade_id, count in _UPGRADES:
        for i in range(count):
            add(f"{upgrade_name}{_ROMAN[i]}", ItemClassification.progression, ItemCategory.upgrade,
                f"Upgrade:{upgrade_id}")

    # Relics: only the ones with an in-game locker unlock are put into the item pool
    # (see Matching.item_lockers). Dice and hero skins are kept in the table for id
    # stability, but the game persists no unlock state for them, so they are never pooled.
    for relic_name in sorted(RELICS):
        add(relic_name, ItemClassification.useful, ItemCategory.relic, RELICS[relic_name])
    for dice_name in sorted(DICE):
        add(dice_name, ItemClassification.useful, ItemCategory.dice, DICE[dice_name])
    for hero_name in sorted(HEROES):
        add(hero_name, ItemClassification.filler, ItemCategory.hero, HEROES[hero_name])

    # Filler.
    for filler_name in FILLER:
        add(filler_name, ItemClassification.filler, ItemCategory.filler, f"Filler:{filler_name}")

    return table


item_table = _build_item_table()

item_name_groups = {
    "Classes": {f"{name} Class" for name in CLASSES},
    "Runes": set(RUNES),
    "Relics": set(RELICS),
    "Dice": set(DICE),
    "Heroes": set(HEROES),
    "Upgrades": {name for name, data in item_table.items() if data.category == ItemCategory.upgrade},
    "Modes": set(MODES),
    "Filler": set(FILLER),
}


def get_item_data(name: str) -> RuneDiceItemData:
    return item_table[name]

"""Location definitions for the Rune Dice Archipelago world."""

from enum import IntEnum
from typing import NamedTuple

from BaseClasses import Location

from .CheckData import STAT_CHECKS
from .Content import ACT_COUNT, CLASSES, ENEMIES, LOCATIONS
from .Options import RuneDiceOptions


class LocCategory(IntEnum):
    act = 0
    enemy = 1
    class_win = 2
    mode_win = 3
    meta = 4


class RuneDiceLocationData(NamedTuple):
    id: int
    category: LocCategory
    game_key: str = ""


class RuneDiceLocation(Location):
    game = "Rune Dice"

    def __init__(self, player: int, name: str, address: int | None, parent):
        super().__init__(player, name, address, parent)


# A block of ids reserved for this world, separate from the item ids.
LOCATION_BASE = 762_346_000

META_CHECKS: dict[str, str] = {
    "Meta: Defeat 100 Enemies": "Meta:Lock:DefeatEnemies",
    "Meta: Defeat 10 Minibosses": "Meta:Lock:DefeatMinibosses",
    "Meta: Defeat 5 Unique Bosses": "Meta:Lock:DefeatBosses",
    "Meta: Merge 100 Dice": "Meta:Lock:MergeDice",
    "Meta: Collect 1,000 Gold": "Meta:Lock:CollectGold",
    "Meta: Deal 1,000 Damage": "Meta:Lock:DealDamage",
    "Meta: Use the Altar 5 Times": "Meta:Lock:UseAltar",
    "Meta: Visit 3 Jesters": "Meta:Lock:VisitJester",
    "Meta: Open 10 Event Chests": "Meta:Lock:OpenEventChests",
    "Meta: Use 20 Runes": "Meta:Lock:UseRunes",
    "Meta: Upgrade 20 Dice": "Meta:Lock:UpgradeDice",
    "Meta: Spend 500 Coins": "Meta:Lock:SpendCoins",
    "Meta: Catch a Mimic": "Meta:LockUnique:FirstMimic",
    "Meta: Win with Full HP": "Meta:LockUnique:PerfectHP",
    "Meta: Win with 1 HP": "Meta:LockUnique:OneToughHP",
    "Meta: Win without Shopping": "Meta:LockUnique:NoShop",
    "Meta: Win Skipping All Rewards": "Meta:LockUnique:NoRewards",
    "Meta: Create a 10 Dice Combo": "Meta:LockUnique:2MaxCombo",
    "Meta: Merge a Die to 10": "Meta:LockUnique:MaxMerge",
    "Meta: Defeat a Boss with 5 Dice": "Meta:LockUnique:MinimalDice",
}

MODE_CHECKS: dict[str, str] = {
    "Win a Boss Rush Run": "Boss Rush Mode",
    "Win a Skirmish Run": "Skirmish Mode",
}

# Only the meta milestones whose counters exist in the game's meta save are generated.
# The other META_CHECKS stay in the table above so location ids never shift, but they are
# not created for a slot because the client could never report them.
REPORTABLE_META_CHECKS: frozenset[str] = frozenset(STAT_CHECKS)


def act_location_name(location: str, act: int) -> str:
    return f"{location}: Act {act}"


def location_region_name(location: str, act: int) -> str:
    return f"{location} - Act {act}"


def ordered_locations() -> list[str]:
    return sorted(LOCATIONS, key=LOCATIONS.get)


def _build_all_locations() -> dict[str, RuneDiceLocationData]:
    """Every possible location, in id order. Ids stay stable regardless of options."""
    table: dict[str, RuneDiceLocationData] = {}
    next_id = LOCATION_BASE

    def add(name: str, category: LocCategory, game_key: str = "") -> None:
        nonlocal next_id
        table[name] = RuneDiceLocationData(next_id, category, game_key)
        next_id += 1

    for location in ordered_locations():
        for act in range(1, ACT_COUNT + 1):
            add(act_location_name(location, act), LocCategory.act, f"Location:{LOCATIONS[location]}:Act{act}")
    for enemy in ENEMIES:
        add(f"Defeat {enemy}", LocCategory.enemy, ENEMIES[enemy])
    for class_name in CLASSES:
        add(f"Win a Run as {class_name}", LocCategory.class_win, CLASSES[class_name])
    for name, mode_item in MODE_CHECKS.items():
        add(name, LocCategory.mode_win, f"Mode:{mode_item.split(' ')[0]}")
    for name, key in META_CHECKS.items():
        add(name, LocCategory.meta, key)

    return table


ALL_LOCATIONS = _build_all_locations()


def build_location_table(options: RuneDiceOptions) -> dict[str, RuneDiceLocationData]:
    """The locations that exist for this slot."""
    table = {}
    for name, data in ALL_LOCATIONS.items():
        if data.category == LocCategory.act:
            table[name] = data
        elif data.category == LocCategory.enemy and options.include_enemy_checks:
            table[name] = data
        elif data.category == LocCategory.class_win and options.include_class_wins:
            table[name] = data
        elif data.category == LocCategory.mode_win:
            table[name] = data
        elif (
            data.category == LocCategory.meta
            and options.include_meta_checks
            and name in REPORTABLE_META_CHECKS
        ):
            table[name] = data
    return table


def goal_location_name(options: RuneDiceOptions) -> str:
    """Name of the location holding the victory event."""
    return act_location_name(ordered_locations()[options.goal_location.value], ACT_COUNT)

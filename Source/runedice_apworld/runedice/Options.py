"""Options for the Rune Dice Archipelago world."""

from dataclasses import dataclass

from Options import Choice, OptionGroup, PerGameCommonOptions, Range, Toggle

from .Content import CLASSES, RELICS
from .Matching import item_lockers

GRANTABLE_RELIC_COUNT = sum(1 for name in RELICS if name in item_lockers())


class GoalLocation(Choice):
    """
    Which location's final act must be completed to win.
    The order is the order the locations appear in the game's location select.
    """

    display_name = "Goal Location"
    option_nearby_forest = 0
    option_desolate_sands = 1
    option_void_circus = 2
    default = 2


# Index -> class name. Must stay in sync with sorted(CLASSES).
STARTING_CLASS_NAMES = {
    0: "Archer",
    1: "Bard",
    2: "Druid",
    3: "Mage",
    4: "Necromancer",
    5: "Paladin",
    6: "Rogue",
    7: "Warrior",
}
assert set(STARTING_CLASS_NAMES.values()) == set(CLASSES), "starting class options are out of date"


class StartingClass(Choice):
    """
    The class you start with. All other classes are items.
    """

    display_name = "Starting Class"
    option_archer = 0
    option_bard = 1
    option_druid = 2
    option_mage = 3
    option_necromancer = 4
    option_paladin = 5
    option_rogue = 6
    option_warrior = 7
    default = 6


class RelicPool(Range):
    """
    How many of the unlockable relics to put into the item pool.
    Only relics that have an in-game unlock (a locker config) can be granted,
    so the upper bound is the number of those.
    """

    display_name = "Relic Pool Size"
    range_start = 0
    range_end = GRANTABLE_RELIC_COUNT
    default = 30


class IncludeEnemyChecks(Toggle):
    """
    Add one check per enemy in the Almanac (43 checks).
    """

    display_name = "Include Enemy Defeat Checks"
    default = 1


class IncludeMetaChecks(Toggle):
    """
    Add checks for meta-progression milestones (defeat counts, merges, gold, ...).
    """

    display_name = "Include Meta Milestone Checks"
    default = 1


class IncludeClassWins(Toggle):
    """
    Add one check per class for winning a run with that class.
    """

    display_name = "Include Class Victory Checks"
    default = 1


class DeathLink(Toggle):
    """
    Enable DeathLink: losing a run sends a death to other linked players,
    and receiving one removes your remaining HP during a run.
    """

    display_name = "Death Link"
    default = 0


rd_option_groups = [
    OptionGroup("Goal", [GoalLocation]),
    OptionGroup("Item Pool", [StartingClass, RelicPool]),
    OptionGroup("Checks", [IncludeEnemyChecks, IncludeMetaChecks, IncludeClassWins]),
    OptionGroup("Other", [DeathLink]),
]


@dataclass
class RuneDiceOptions(PerGameCommonOptions):
    goal_location: GoalLocation
    starting_class: StartingClass
    relic_pool: RelicPool
    include_enemy_checks: IncludeEnemyChecks
    include_meta_checks: IncludeMetaChecks
    include_class_wins: IncludeClassWins
    death_link: DeathLink

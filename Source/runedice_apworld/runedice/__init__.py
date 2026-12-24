"""Archipelago world for Rune Dice."""

from __future__ import annotations

from BaseClasses import Item, ItemClassification, Region, Tutorial
from Options import OptionError
from worlds.AutoWorld import WebWorld, World

from .CheckData import enemy_locations, stat_checks
from .Content import ACT_COUNT, CLASSES, RELICS, RUNES
from .Items import (
    FILLER_WEIGHTS,
    ItemCategory,
    RuneDiceItem,
    get_item_data,
    item_name_groups,
    item_table,
)
from .Locations import (
    ALL_LOCATIONS,
    MODE_CHECKS,
    LocCategory,
    RuneDiceLocation,
    act_location_name,
    build_location_table,
    goal_location_name,
    location_region_name,
    ordered_locations,
)
from .Matching import item_lockers, location_lockers
from .Options import STARTING_CLASS_NAMES, RuneDiceOptions, rd_option_groups
from .Rules import set_rules


class RuneDiceWeb(WebWorld):
    theme = "dirt"

    tutorials = [
        Tutorial(
            "Multiworld Setup Guide",
            "A guide to setting up Rune Dice with Archipelago.",
            "English",
            "setup_en.md",
            "setup/en",
            [],
        )
    ]

    option_groups = rd_option_groups


class RuneDiceWorld(World):
    """
    Rune Dice is a roguelike dice-builder. Merge dice on the board, cast runes,
    collect relics and fight your way through three acts of enemies and bosses
    across the Nearby Forest, Desolate Sands and the Void Circus.
    """

    game = "Rune Dice"
    options_dataclass = RuneDiceOptions
    web = RuneDiceWeb()

    item_name_to_id = {name: data.code for name, data in item_table.items()}
    location_name_to_id = {name: data.id for name, data in ALL_LOCATIONS.items()}
    item_name_groups = item_name_groups

    def generate_early(self) -> None:
        self.starting_class = STARTING_CLASS_NAMES[self.options.starting_class.value]
        self.goal_location = goal_location_name(self.options)
        self.location_table = build_location_table(self.options)
        self.grantable = item_lockers()

        # -1 because the goal location holds the victory event instead of an item.
        self.real_location_count = len(self.location_table) - 1
        mandatory = self._mandatory_item_names()
        if self.real_location_count < len(mandatory):
            raise OptionError(
                f"Rune Dice: only {self.real_location_count} checks enabled, but the item pool needs at least "
                f"{len(mandatory)}. Enable more check categories."
            )

        # One class is always available; the player starts with it.
        self.multiworld.push_precollected(self.create_item(f"{self.starting_class} Class"))

    def _mandatory_item_names(self) -> list[str]:
        # Only items the game can actually unlock through a locker config are put in the pool;
        # the client grants items by unlocking locker ids (see Matching.py).
        items = [
            f"{class_name} Class" for class_name in sorted(CLASSES)
            if class_name != self.starting_class and f"{class_name} Class" in self.grantable
        ]
        items += [name for name in sorted(RUNES) if name in self.grantable]
        items += [name for name in MODE_CHECKS.values() if name in self.grantable]
        items += [
            name for name, data in item_table.items()
            if data.category == ItemCategory.upgrade and name in self.grantable
        ]
        return items

    def create_items(self) -> None:
        pool = self._mandatory_item_names()

        optional: list[str] = []
        relics = [name for name in sorted(RELICS) if name in self.grantable]
        self.random.shuffle(relics)
        optional += relics[: self.options.relic_pool.value]

        pool += optional[: max(0, self.real_location_count - len(pool))]
        while len(pool) < self.real_location_count:
            pool.append(self.get_filler_item_name())

        self.pool_item_names = pool
        self.multiworld.itempool += [self.create_item(name) for name in pool]

    def create_regions(self) -> None:
        multiworld = self.multiworld
        player = self.player

        menu = Region("Menu", player, multiworld)
        run = Region("Run", player, multiworld)
        menu.connect(run)
        regions = [menu, run]

        for location in ordered_locations():
            previous = run
            for act in range(1, ACT_COUNT + 1):
                region = Region(location_region_name(location, act), player, multiworld)
                previous.connect(region)
                regions.append(region)
                previous = region

                location_name = act_location_name(location, act)
                data = self.location_table[location_name]
                ap_location = RuneDiceLocation(player, location_name, data.id, region)
                region.locations.append(ap_location)
                if location_name == self.goal_location:
                    ap_location.address = None
                    ap_location.place_locked_item(self.create_event("Victory"))

        for name, data in self.location_table.items():
            if data.category == LocCategory.act:
                continue
            run.locations.append(RuneDiceLocation(player, name, data.id, run))

        multiworld.regions += regions
        multiworld.completion_condition[player] = lambda state: state.has("Victory", player)

    def set_rules(self) -> None:
        set_rules(self)

    def create_item(self, name: str) -> RuneDiceItem:
        data = get_item_data(name)
        return RuneDiceItem(name, data.classification, data.code, self.player)

    def create_event(self, name: str) -> Item:
        return Item(name, ItemClassification.progression, None, self.player)

    def get_filler_item_name(self) -> str:
        names = list(FILLER_WEIGHTS)
        weights = [FILLER_WEIGHTS[name] for name in names]
        return self.random.choices(names, weights=weights)[0]

    def fill_slot_data(self) -> dict:
        slot_data = self.options.as_dict(
            "goal_location",
            "starting_class",
            "relic_pool",
            "include_enemy_checks",
            "include_meta_checks",
            "include_class_wins",
        )
        slot_data.update({
            "ap_world_version": "1.0.0",
            "death_link": bool(self.options.death_link.value),
            "goal_location_name": self.goal_location,
            "starting_class_name": self.starting_class,
            "item_game_keys": {
                name: item_table[name].game_key
                for name in sorted(set(self.pool_item_names) | {f"{self.starting_class} Class"})
            },
            "item_categories": {
                name: int(item_table[name].category)
                for name in sorted(set(self.pool_item_names) | {f"{self.starting_class} Class"})
            },
            "location_game_keys": {name: data.game_key for name, data in self.location_table.items()},
            "location_categories": {name: int(data.category) for name, data in self.location_table.items()},
            "item_lockers": self.grantable,
            "location_lockers": location_lockers(list(self.location_table)),
            "enemy_locations": enemy_locations(self.location_table),
            "stat_checks": stat_checks(self.location_table),
        })
        return slot_data

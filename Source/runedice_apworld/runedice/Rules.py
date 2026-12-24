"""Access rules for the Rune Dice Archipelago world."""

from typing import TYPE_CHECKING

from .Content import CLASSES
from .Locations import MODE_CHECKS

if TYPE_CHECKING:
    from . import RuneDiceWorld


def _has(item_name: str, player: int):
    return lambda state: state.has(item_name, player)


def set_rules(world: "RuneDiceWorld") -> None:
    player = world.player
    multiworld = world.multiworld

    if world.options.include_class_wins:
        for class_name in CLASSES:
            location = multiworld.get_location(f"Win a Run as {class_name}", player)
            location.access_rule = _has(f"{class_name} Class", player)

    for location_name, mode_item in MODE_CHECKS.items():
        location = multiworld.get_location(location_name, player)
        location.access_rule = _has(mode_item, player)

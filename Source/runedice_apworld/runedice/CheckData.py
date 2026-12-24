"""How the game-side client reads Rune Dice checks from the meta save.

Rune Dice's meta save (`MetaSaveDataDTO`, stored in ``gen.sav``) holds:
- ``Lockers.E``: unlocked locker ids - the only persisted unlock state (see Matching.py);
- ``Units.U[]``: per ``EnemyID`` kill counters (``Killed`` / ``KilledHM``);
- ``Misc.E[]``: per ``MiscMetaParameter`` totals (``V``), ``Misc.S[]``: ``MiscMetaSingleParameter``;
- ``Nodes.B[]``: the bosses (``EnemyID``) of the game.

Locker-backed checks are matched by ``Matching.location_lockers``. Everything that can be
read from the counters is described here and sent to the client in the slot data.
"""

# Almanac enemy display name -> the game's EnemyID enum name (MetaUnitSaveDataDTO.ID).
ENEMY_IDS: dict[str, str] = {
    "Ancient Lich": "AncientLich",
    "Antler Healer": "LuminousMoose",
    "Arachna Webweaver": "GiantSpider",
    "Arrow Annoyer": "GoblinArcher",
    "Banshee Queen": "BansheeQueen",
    "Blight Druid": "CorruptedDruid",
    "Bolt Launcher": "DarkArbalist",
    "Bone Clown": "SkeletonClown",
    "Chest Mimic": "ChestMimic",
    "Chief Warmonger": "GoblinWarchief",
    "Chitin Chomper": "Bug",
    "Circus Bomber": "CircusBomber",
    "Cleaver Juggler": "Butcher",
    "Corrupted Unicorn": "Unicorn",
    "Desert Worm": "DesertWorm",
    "Dice Devourer": "DiceDevourer",
    "Dino Charger": "DwarfRider",
    "Dusty Brawler": "MummyWarrior",
    "Fallen Healer": "FallenPaladin",
    "Grunt Smasher": "GoblinWarrior",
    "Guardian Grizzly": "Bear",
    "Hollow Warden": "HollowWarden",
    "Iron Blocker": "DarkTank",
    "King Greedgut": "GoblinKing",
    "Music Box Jester": "BoxJestern",
    "Phase Stalker": "PhaseStalker",
    "Potion Chucker": "GoblinAlchemist",
    "Rage Tusker": "Boar",
    "Scarab Swarm": "ScarabSwarm",
    "Sporecaller": "Sporecaller",
    "Stone Gargoyle": "Gargoyle",
    "Sun Cultist": "SunCultist",
    "Tentacle Terror": "VoidOctopus",
    "The Illusionist": "Illusionist",
    "The Ringmaster": "Ringmaster",
    "Thorn Spitter": "Vine",
    "Toxic Scorpion": "DesertScorpion",
    "Twisted Unicorn": "UnicornBroken",
    "Void Crawler": "VoidCrawler",
    "Void Parasite": "VoidDrainer",
    "Wailing Shade": "WailingShade",
    "Warp Moth": "VoidMoth",
    "Wrapped Shooter": "MummyArcher",
}

# Locations that are not locker-backed: read from the save's meta counters instead.
#   kind "misc"        -> Misc.E[index].V  (MiscMetaParameter: 0 GoldCollected, 1 GoldSpentInShop,
#                          2 DamageDeal, 3 DamageReceive, 4 DiceMerged, 5 AltarUsed, 6 DiceUpgraded,
#                          7 RunesUsed)
#   kind "misc_single" -> Misc.S[index]    (MiscMetaSingleParameter: 0 MergeChain, 1 HighestMergedDiceValue)
#   kind "kills_total" -> sum of Units.U[].Killed + KilledHM
#   kind "boss_kills"  -> bosses in Nodes.B with at least one kill
STAT_CHECKS: dict[str, dict] = {
    "Meta: Defeat 100 Enemies": {"kind": "kills_total", "index": 0, "threshold": 100},
    "Meta: Defeat 5 Unique Bosses": {"kind": "boss_kills", "index": 0, "threshold": 5},
    "Meta: Merge 100 Dice": {"kind": "misc", "index": 4, "threshold": 100},
    "Meta: Collect 1,000 Gold": {"kind": "misc", "index": 0, "threshold": 1000},
    "Meta: Deal 1,000 Damage": {"kind": "misc", "index": 2, "threshold": 1000},
    "Meta: Use the Altar 5 Times": {"kind": "misc", "index": 5, "threshold": 5},
    "Meta: Use 20 Runes": {"kind": "misc", "index": 7, "threshold": 20},
    "Meta: Upgrade 20 Dice": {"kind": "misc", "index": 6, "threshold": 20},
    "Meta: Spend 500 Coins": {"kind": "misc", "index": 1, "threshold": 500},
    "Meta: Create a 10 Dice Combo": {"kind": "misc_single", "index": 0, "threshold": 10},
    "Meta: Merge a Die to 10": {"kind": "misc_single", "index": 1, "threshold": 10},
}


def enemy_locations(active_location_names) -> dict[str, str]:
    """EnemyID enum name -> AP location name, for the active 'Defeat <enemy>' locations."""
    active = set(active_location_names)
    result = {}
    for enemy, enemy_id in ENEMY_IDS.items():
        location = f"Defeat {enemy}"
        if location in active:
            result[enemy_id] = location
    return result


def stat_checks(active_location_names) -> dict[str, dict]:
    """Location name -> stat rule, for the active locations that are read from counters."""
    active = set(active_location_names)
    return {name: rule for name, rule in STAT_CHECKS.items() if name in active}
